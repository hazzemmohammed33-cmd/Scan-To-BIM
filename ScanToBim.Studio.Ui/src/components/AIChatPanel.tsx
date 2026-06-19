import { Bot, ChevronDown, MessageSquareX, Send } from 'lucide-react'
import { useCallback, useEffect, useState } from 'react'
import type { ProcessingDirectives, ReactChatMessage } from '../domain/models.ts'
import { configuredPipelineApiBaseUrl, configuredPipelineApiKey } from '../api/pipelineApi.ts'

interface AIChatPanelProps {
  roomId: string
  onProcess?: (directives?: ProcessingDirectives) => void
}

const MODEL_OPTIONS = [
  { id: 'gemma4:26b-a4b-it-qat', label: 'Gemma 4 (26B)', vramRequired: 17000 },
  { id: 'gemma4:12b-it-qat', label: 'Gemma 4 (12B)', vramRequired: 11000 },
  { id: 'qwen3:8b', label: 'Qwen 3 (8B)', vramRequired: 10000 },
  { id: 'qwen3:1.7b', label: 'Qwen 3 (1.7B)', vramRequired: 0 },
]

const SUGGESTIONS = [
  { text: 'Process entire scene', action: 'process' as const },
  { text: 'Disregard structural elements', action: 'disregard' as const },
]

interface VRAMHealth {
  availableMib: number | null
  totalMib: number | null
  selectedModel: string
  status: 'ok' | 'insufficient'
  fallbackTo?: string
}

const STORAGE_KEY = 'ai-chat-history'
const MODEL_STORAGE_KEY = 'ai-chat-selected-model'

function storedModelSelection() {
  try {
    const stored = localStorage.getItem(MODEL_STORAGE_KEY)
    return MODEL_OPTIONS.some((model) => model.id === stored)
      ? stored!
      : MODEL_OPTIONS[0].id
  } catch {
    return MODEL_OPTIONS[0].id
  }
}

function directivesFromCommand(
  message: string,
  preferredPlanningModel: string,
  command?: { exclude_elements?: string[] } | null,
): ProcessingDirectives {
  const excludedElements = [...new Set(command?.exclude_elements ?? [])]
  return {
    originalInstruction: message,
    excludedElements,
    isFullScene: excludedElements.length === 0,
    preferredPlanningModel,
  }
}

export function AIChatPanel({ roomId: _roomId, onProcess }: AIChatPanelProps) {
  const [selectedModel, setSelectedModel] = useState(storedModelSelection)
  const [vramHealth, setVramHealth] = useState<VRAMHealth | null>(null)
  const [messages, setMessages] = useState<ReactChatMessage[]>(() => {
    const stored = localStorage.getItem(STORAGE_KEY)
    return stored ? JSON.parse(stored) : [
      { id: 'welcome', role: 'assistant', content: 'Ready to process your scan. What would you like to do?' },
    ]
  })
  const [input, setInput] = useState('')
  const [sending, setSending] = useState(false)

  useEffect(() => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(messages))
  }, [messages])

  useEffect(() => {
    localStorage.setItem(MODEL_STORAGE_KEY, selectedModel)
  }, [selectedModel])

  useEffect(() => {
    const checkVram = async () => {
      try {
        const response = await fetch('http://127.0.0.1:8765/health')
        if (response.ok) {
          const data = (await response.json()) as {
            vram_available_mib?: number
            vram_total_mib?: number
            configured_model?: string
          }
          const available = data.vram_available_mib ?? null
          const total = data.vram_total_mib ?? available
          const model = MODEL_OPTIONS.find((m) => m.id === selectedModel)
          const required = model?.vramRequired ?? 0
          const fallback = total !== null && total < required
            ? MODEL_OPTIONS.find((m) => m.vramRequired <= (total ?? 0))?.id
            : undefined
          setVramHealth({
            availableMib: available,
            totalMib: total,
            selectedModel,
            status: total !== null && total < required ? 'insufficient' : 'ok',
            fallbackTo: fallback,
          })
        }
      } catch {
        setVramHealth({ availableMib: null, totalMib: null, selectedModel, status: 'ok' })
      }
    }
    checkVram()
    const interval = setInterval(checkVram, 30000)
    return () => clearInterval(interval)
  }, [selectedModel])

  const handleSend = useCallback(async () => {
    if (!input.trim()) return
    const userMessage: ReactChatMessage = { id: `user-${Date.now()}-${Math.random()}`, role: 'user', content: input }
    setMessages((prev) => [...prev, userMessage])
    const currentInput = input
    setInput('')
    setSending(true)
    
    const streamMsgId = `assistant-stream-${Date.now()}`
    let accumulatedContent = ''
    
    try {
      // Determine the correct endpoint based on environment (packaged mode uses API proxy)
      const isPackaged = !window.location.hostname.includes('localhost') && !window.location.hostname.includes('127.0.0.1')
      const endpoint = isPackaged
        ? `${configuredPipelineApiBaseUrl()}/api/chat/message/stream`
        : 'http://127.0.0.1:8765/ai/chat/stream'

      const requestBody = isPackaged
        ? { message: currentInput, preferredModel: selectedModel }
        : { message: currentInput, preferred_model: selectedModel }

      const response = await fetch(endpoint, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          ...(isPackaged ? { 'X-Api-Key': configuredPipelineApiKey() } : {})
        },
        body: JSON.stringify(requestBody),
      })
      if (!response.ok) {
        const body = await response.text()
        throw new Error(`Chat request failed: ${response.status}${body ? ` ${body}` : ''}`)
      }
      if (!response.body) throw new Error('No response body')
      
      const reader = response.body.getReader()
      const decoder = new TextDecoder()
      let buffer = ''
      
      while (true) {
        const { done, value } = await reader.read()
        if (done) break
        buffer += decoder.decode(value, { stream: true })
        const lines = buffer.split('\n\n')
        buffer = lines.pop() || ''
        
        for (const line of lines) {
          if (line.startsWith('data: ')) {
            const data = JSON.parse(line.slice(6)) as {
              type: string
              message?: string
              chunk?: string
              assistant_message?: string
              in_scope?: boolean
              intent?: string
              requires_confirmation?: boolean
              confirmation_action?: { type: string }
              command?: { type: string; element_scope: string[]; exclude_elements?: string[]; summary_required: boolean } | null
            }
if (data.type === 'status' && data.message) {
               setMessages((prev) => [...prev, { id: `status-${Date.now()}`, role: 'system', content: data.message! }])
             } else if (data.type === 'stream') {
               // Accumulate stream chunks
               accumulatedContent += data.chunk ?? ''
               setMessages((prev) => {
                 const existing = prev.find((m) => m.id === streamMsgId)
                 if (existing && existing.role === 'assistant') {
                   return prev.map((m) => m.id === streamMsgId ? { ...m, content: accumulatedContent } : m) as ReactChatMessage[]
                 }
                 return [...prev, { id: streamMsgId, role: 'assistant', content: accumulatedContent }]
               })
             } else if (data.type === 'error') {
               setMessages((prev) => [...prev, {
                 id: `error-${Date.now()}`,
                 role: 'system',
                 content: data.message ?? 'AI chat failed.',
               }])
             } else if (data.type === 'response') {
               const assistantMessage: ReactChatMessage = {
                 id: accumulatedContent ? streamMsgId : `assistant-${Date.now()}`,
                 role: 'assistant',
                 content: data.assistant_message ?? '',
               }
               setMessages((prev) => {
                 const streamed = prev.some((message) => message.id === streamMsgId)
                 return streamed
                   ? prev.map((message) => message.id === streamMsgId ? assistantMessage : message)
                   : [...prev, assistantMessage]
               })

               if (data.requires_confirmation) {
                 setMessages((prev) => [...prev, { id: `confirm-${Date.now()}`, role: 'system', content: 'Click "Process entire scene" below to confirm.' }])
               } else if (data.command && data.command.type === 'process_point_cloud') {
                 onProcess?.(directivesFromCommand(currentInput, selectedModel, data.command))
               }
             }
          }
        }
      }
    } catch (error) {
      setMessages((prev) => [...prev, { id: `error-${Date.now()}`, role: 'system', content: error instanceof Error ? error.message : 'Failed to send message' }])
    } finally {
      setSending(false)
    }
  }, [input, onProcess, selectedModel])

  const handleSuggestionClick = useCallback((suggestion: { text: string; action: string }) => {
    if (suggestion.action === 'process') {
      onProcess?.({
        originalInstruction: '',
        excludedElements: [],
        isFullScene: true,
        preferredPlanningModel: selectedModel,
      })
    } else {
      setInput(suggestion.text)
    }
  }, [onProcess, selectedModel])

  const handleModelChange = useCallback((modelId: string) => {
    setSelectedModel(modelId)
    const model = MODEL_OPTIONS.find((m) => m.id === modelId)
    const total = vramHealth?.totalMib ?? null
    const fallback = total !== null && total < (model?.vramRequired ?? 0)
      ? MODEL_OPTIONS.find((m) => m.vramRequired <= (total ?? 0))?.id
      : undefined
    const msg = model?.vramRequired && total !== null && total < model.vramRequired
      ? `Model ${model.label} selected. VRAM is insufficient; fallback to ${fallback}.`
      : `Model ${model?.label ?? modelId} selected.`
    setMessages((prev) => [...prev, { id: `model-${Date.now()}`, role: 'system', content: msg }])
  }, [vramHealth?.totalMib])

  return (
    <div className="ai-chat-panel" data-tour="ai-chat">
<header className="ai-chat-header">
         <div className="ai-model-selector">
           <Bot size={16} />
           <select
             value={selectedModel}
             onChange={(e) => handleModelChange(e.target.value)}
             aria-label="Select AI model"
           >
             {MODEL_OPTIONS.map((model) => (
               <option key={model.id} value={model.id}>
                 {model.label}
               </option>
             ))}
           </select>
           <ChevronDown size={12} />
         </div>
         <button
           type="button"
           className="secondary-action"
           title="Clear chat"
           onClick={() => {
             setMessages([{ id: 'welcome', role: 'assistant', content: 'Ready to process your scan. What would you like to do?' }])
             localStorage.removeItem(STORAGE_KEY)
           }}
         >
           <MessageSquareX size={14} />
         </button>
       </header>
      <div className="chat-messages">
        {messages.map((msg) => (
          <div key={msg.id} className={`chat-message ${msg.role}`}>
            <span>{msg.content}</span>
          </div>
        ))}
      </div>
      {/* VRAM warning box hidden - auto-fallback handled silently */}

      <div className="chat-suggestions">
        {SUGGESTIONS.map((s) => (
          <button
            key={s.text}
            type="button"
            className="suggestion-chip"
            data-tour={s.action === 'process' ? 'process-chip' : undefined}
            onClick={() => handleSuggestionClick(s)}
          >
            {s.text}
          </button>
        ))}
      </div>
      <div className="chat-input-row">
        <input
          type="text"
          data-tour="chat-input"
          placeholder="Type instructions for AI processing..."
          value={input}
          onChange={(e) => setInput(e.target.value)}
          onKeyDown={(e) => e.key === 'Enter' && handleSend()}
        />
        <button
          type="button"
          className="chat-send"
          onClick={handleSend}
          disabled={!input.trim() || sending}
        >
          <Send size={14} />
        </button>
      </div>
    </div>
  )
}
