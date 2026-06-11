import { TourProvider, useTour } from '@reactour/tour'
import { useEffect, useMemo, useState, type PropsWithChildren } from 'react'
import { useNavigate } from 'react-router-dom'
import { useStudioState } from '../state/StudioState.tsx'
import { createStudioTourSteps, navigateForTourStep } from './studioTourSteps.tsx'

export function StudioTourProvider({ children }: PropsWithChildren) {
  const [currentStep, setCurrentStep] = useState(0)
  const steps = useMemo(() => createStudioTourSteps(), [])

  return (
    <TourProvider
      steps={steps}
      currentStep={currentStep}
      setCurrentStep={setCurrentStep}
      disableInteraction
      disableDotsNavigation
      scrollSmooth
      padding={{ mask: 8, popover: 12 }}
      className="studio-tour-popover"
      maskClassName="studio-tour-mask"
      highlightedMaskClassName="studio-tour-highlight"
      styles={{
        popover: (base) => ({
          ...base,
          backgroundColor: 'var(--surface-lowest)',
          border: '1px solid var(--outline-dim)',
          borderRadius: 8,
          color: 'var(--text)',
          maxWidth: 'min(21rem, calc(100vw - 2rem))',
          padding: '1rem',
        }),
        badge: (base) => ({
          ...base,
          backgroundColor: 'var(--primary)',
          color: '#ffffff',
          fontWeight: 700,
        }),
        controls: (base) => ({
          ...base,
          gap: 8,
          marginTop: '0.875rem',
        }),
        button: (base) => ({
          ...base,
          color: 'var(--text)',
          minWidth: 44,
          minHeight: 36,
        }),
        dot: (base, state) => ({
          ...base,
          backgroundColor: state?.current ? 'var(--primary)' : 'var(--outline-dim)',
        }),
        close: (base) => ({
          ...base,
          color: 'var(--text-muted)',
          minWidth: 28,
          minHeight: 28,
        }),
      }}
    >
      <StudioTourController steps={steps} />
      {children}
    </TourProvider>
  )
}

function StudioTourController({ steps }: { steps: ReturnType<typeof createStudioTourSteps> }) {
  const navigate = useNavigate()
  const { currentStep, isOpen } = useTour()
  const { addFolder, finalizeFolderName, folders, renameFolder, rooms, source, uploadRaw } = useStudioState()
  const [tourRoomId, setTourRoomId] = useState('')

  useEffect(() => {
    if (!isOpen) {
      return
    }

    const existingRoomId = rooms[0]?.id
    if (existingRoomId) {
      setTourRoomId(existingRoomId)
      return
    }

    if (tourRoomId) {
      return
    }

    let cancelled = false
    void (async () => {
      const response = await fetch('/demo/conferenceRoom_2_preview.txt')
      if (!response.ok) {
        throw new Error(`Could not load walkthrough demo scan: ${response.status}`)
      }

      const demoText = await response.text()
      if (cancelled) {
        return
      }

      const areaFolderId = folders.find((folder) => folder.name.trim() === 'Area 1')?.id ?? addFolder()
      renameFolder(areaFolderId, 'Area 1')
      finalizeFolderName(areaFolderId)

      const demoFile = new File([demoText], 'conferenceRoom_2.txt', { type: 'text/plain' })
      const roomId = uploadRaw('__tour__', demoFile, areaFolderId)
      source.attachArtifactLoader(roomId, 'segmented', async () => demoText)
      source.attachArtifactLoader(roomId, 'classified', async () => demoText)
      setTourRoomId(roomId)
    })().catch(() => {
      if (!cancelled) {
        const fallbackFile = new File(['0 0 0 160 210 210\n1 0 0 160 210 210\n0 1 0 160 210 210'], 'conferenceRoom_2.txt', {
          type: 'text/plain',
        })
        setTourRoomId(uploadRaw('__tour__', fallbackFile, folders[0]?.id))
      }
    })

    return () => {
      cancelled = true
    }
  }, [addFolder, finalizeFolderName, folders, isOpen, renameFolder, rooms, source, tourRoomId, uploadRaw])

  useEffect(() => {
    if (!isOpen) {
      return
    }

    const step = steps[currentStep]
    if (step) {
      navigateForTourStep(navigate, step, tourRoomId || rooms[0]?.id || '')
    }
  }, [currentStep, isOpen, navigate, rooms, steps, tourRoomId])

  return null
}
