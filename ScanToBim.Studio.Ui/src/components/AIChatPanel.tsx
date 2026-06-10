import { Bot, ChevronDown, Send, Zap } from 'lucide-react'
import { useCallback, useEffect, useState } from 'react'
import { pipelineApiClient } from '../api/pipelineApi.ts'
import type { ReactChatMessage } from '../domain/models.ts'

interface AIChatPanelProps {
  roomId: string
  onProcess?: () => void
}

const MODEL_OPTIONS = [
  { id: 'gemma4:26b-a4b-it-qat', label: 'Gemma 4 (26B)', vramRequired: 17000 },
  { id: 'gemma4:12b-it-qat', label: 'Gemma 4 (12B)', vramRequired: 11000 },
  { id: 'qwen3:8b', label: 'Qwen 3 (8B)', vramRequired: 10000 },
]

const SUGGESTIONS = [
  { text: 'Process entire scene', action: 'process' as const },
  { text: 'Disregard structural elements', action: 'disregard' as const },
  { text: 'Process point cloud without model layer', action: 'fallback' as const },
]

interface VRAMHealth {
  availableMib: number | null
  selectedModel: string
  status: 'ok' | 'insufficient'
  fallbackTo?: string
}

export function AIChatPanel({ roomId: _roomId, onProcess }: AIChatPanelProps) {
  const [selectedModel, setSelectedModel] = useState(MODEL_OPTIONS[0].id)
  const [vramHealth, setVramHealth] = useState<VRAMHealth | null>(null)
  const [messages, setMessages] = useState<ReactChatMessage[]>([
    { id: 'welcome', role: 'assistant', content: 'Ready to process your scan. What would you like to do?' },
  ])
  const [input, setInput] = useState('')
  const [sending, setSending] = useState(false)

  useEffect(() => {
    const checkVram = async () => {
      try {
        const response = await fetch('http://127.0.0.1:8765/health')
        if (response.ok) {
          const data = (await response.json()) as {
            vram_available_mib?: number
            configured_model?: string
          }
          const available = data.vram_available_mib ?? null
          const model = MODEL_OPTIONS.find((m) => m.id === selectedModel)
          const required = model?.vramRequired ?? 0
          const fallback = available !== null && available < required
            ? MODEL_OPTIONS.find((m) => m.vramRequired <= (available ?? 0))?.id
            : undefined
          setVramHealth({
            availableMib: available,
            selectedModel,
            status: available !== null && available < required ? 'insufficient' : 'ok',
            fallbackTo: fallback,
          })
        }
      } catch {
        setVramHealth({ availableMib: null, selectedModel, status: 'ok' })
      }
    }
    checkVram()
    const interval = setInterval(checkVram, 30000)
    return () => clearInterval(interval)
  }, [selectedModel])

  const handleSend = useCallback(async () => {
    if (!input.trim()) return
    const userMessage: ReactChatMessage = { id: `user-${Date.now()}`, role: 'user', content: input }
    setMessages((prev) => [...prev, userMessage])
    const currentInput = input
    setInput('')
    setSending(true)
    try {
      const response = await pipelineApiClient.sendChatMessage({
        message: currentInput,
        currentRoomId: _roomId,
      })
      const assistantMessage: ReactChatMessage = {
        id: `assistant-${Date.now()}`,
        role: 'assistant',
        content: response.assistant_message,
      }
      setMessages((prev) => [...prev, assistantMessage])

      if (response.requires_confirmation && response.confirmation_action &&
          response.confirmation_action.type === 'ProcessPointCloud') {
        const confirmMsg: ReactChatMessage = {
          id: `confirm-${Date.now()}`,
          role: 'system',
          content: 'Click "Process entire scene" to confirm processing.',
        }
        setMessages((prev) => [...prev, confirmMsg])
      } else if (response.command && response.command.type === 'ProcessPointCloud') {
        onProcess?.()
      }
    } catch (error) {
      const errorMsg: ReactChatMessage = {
        id: `error-${Date.now()}`,
        role: 'system',
        content: error instanceof Error ? error.message : 'Failed to send message',
      }
      setMessages((prev) => [...prev, errorMsg])
    } finally {
      setSending(false)
    }
  }, [input, _roomId, onProcess])

  const handleSuggestionClick = useCallback((suggestion: { text: string; action: string }) => {
    if (suggestion.action === 'process') {
      onProcess?.()
    } else {
      setInput(suggestion.text)
    }
  }, [onProcess])

  const handleModelChange = useCallback((modelId: string) => {
    setSelectedModel(modelId)
    const model = MODEL_OPTIONS.find((m) => m.id === modelId)
    const available = vramHealth?.availableMib ?? null
    const fallback = available !== null && available < (model?.vramRequired ?? 0)
      ? MODEL_OPTIONS.find((m) => m.vramRequired <= (available ?? 0))?.id
      : undefined
    const msg = model?.vramRequired && available !== null && available < model.vramRequired
      ? `Model ${model.label} selected. VRAM is insufficient; fallback to ${fallback}.`
      : `Model ${model?.label ?? modelId} selected.`
    setMessages((prev) => [...prev, { id: `model-${Date.now()}`, role: 'system', content: msg }])
  }, [vramHealth?.availableMib])

  return (
    <div className="ai-chat-panel">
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
      </header>
      <div className="chat-messages">
        {messages.map((msg) => (
          <div key={msg.id} className={`chat-message ${msg.role}`}>
            <span>{msg.content}</span>
          </div>
        ))}
      </div>
      {vramHealth?.status === 'insufficient' && (
        <div className="vram-warning" role="alert">
          <Zap size={14} />
          <span>VRAM is insufficient for selected model, fallback to {vramHealth.fallbackTo}.</span>
        </div>
      )}
      <div className="chat-suggestions">
        {SUGGESTIONS.map((s) => (
          <button
            key={s.text}
            type="button"
            className="suggestion-chip"
            onClick={() => handleSuggestionClick(s)}
          >
            {s.text}
          </button>
        ))}
      </div>
      <div className="chat-input-row">
        <input
          type="text"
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