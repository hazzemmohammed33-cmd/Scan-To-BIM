import {
  useCallback,
  createContext,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type PropsWithChildren,
} from 'react'
import { pipelineApiClient, toKnownArtifactKind } from '../api/pipelineApi.ts'
import { demoFolders, demoRooms } from '../data/studioProvider.ts'
import type { PipelineArtifact, PipelineJob, RoomScan, ScanFolder } from '../domain/models.ts'
import { LocalDemoPointCloudSource } from '../pointcloud/previewSources.ts'

interface ActivityEntry {
  id: number
  message: string
  level: 'info' | 'success' | 'warning'
  createdAt: string
}

interface StudioState {
  rooms: RoomScan[]
  folders: ScanFolder[]
  source: LocalDemoPointCloudSource
  revision: number
  artifactRevision: number
  pipelineJobs: Record<string, PipelineJob>
  artifactsByRoom: Record<string, PipelineArtifact[]>
  backendStatus: 'checking' | 'connected' | 'offline'
  backendEndpoint: string
  activity: ActivityEntry[]
  checkBackendStatus: () => void
  addFolder: () => string
  renameFolder: (folderId: string, name: string) => void
  toggleFolder: (folderId: string) => void
  uploadRaw: (roomId: string, file: File, folderId?: string) => string
  beginProcessing: (roomId: string) => void
  completeProcessing: (roomId: string) => void
  addActivity: (message: string, level?: ActivityEntry['level']) => void
}

const StudioContext = createContext<StudioState | null>(null)

function wait(milliseconds: number) {
  return new Promise((resolve) => window.setTimeout(resolve, milliseconds))
}

function mapBackendStatus(status: string): PipelineJob['status'] {
  if (status === 'queued' || status === 'running') {
    return 'running'
  }
  if (status === 'failed') {
    return 'review'
  }
  return 'complete'
}

function estimateProgress(status: string, attempt: number) {
  if (status === 'queued') {
    return 18
  }
  if (status === 'running') {
    return Math.min(92, 24 + attempt * 4)
  }
  return status === 'succeeded' ? 100 : 0
}

function explainBackendFailure(message: string) {
  if (message.includes('Scan-quality preflight failed')) {
    return `${message}. The scan did not pass the density gate; inspect *_preflight.json in the output folder for pd_pts_per_m3_p10 and threshold details.`
  }

  return message
}

function createActivityEntry(id: number, message: string, level: ActivityEntry['level']): ActivityEntry {
  return {
    id,
    message,
    level,
    createdAt: new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }),
  }
}

function fileStem(fileName: string) {
  return fileName.replace(/\.(xyz|txt)$/i, '')
}

function slugify(value: string) {
  return value
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '') || 'scan'
}

function uniqueRoomId(baseName: string, rooms: RoomScan[]) {
  const base = slugify(baseName)
  let candidate = base
  let index = 2
  const existing = new Set(rooms.map((room) => room.id))
  while (existing.has(candidate)) {
    candidate = `${base}-${index}`
    index += 1
  }
  return candidate
}

export function StudioStateProvider({ children }: PropsWithChildren) {
  const [rooms, setRooms] = useState<RoomScan[]>(() => structuredClone(demoRooms))
  const [folders, setFolders] = useState<ScanFolder[]>(() => structuredClone(demoFolders))
  const [revision, setRevision] = useState(0)
  const [artifactRevision, setArtifactRevision] = useState(0)
  const [pipelineJobs, setPipelineJobs] = useState<Record<string, PipelineJob>>({})
  const [artifactsByRoom, setArtifactsByRoom] = useState<Record<string, PipelineArtifact[]>>({})
  const [backendStatus, setBackendStatus] = useState<'checking' | 'connected' | 'offline'>('checking')
  const [activity, setActivity] = useState<ActivityEntry[]>([
    createActivityEntry(1, 'Local XYZ / TXT preview source ready', 'success'),
    createActivityEntry(2, `Pipeline API target: ${pipelineApiClient.endpoint}`, 'info'),
  ])
  const nextActivityId = useRef(3)
  const activeProcessing = useRef(new Set<string>())
  const roomsRef = useRef<RoomScan[]>(rooms)
  const source = useMemo(() => new LocalDemoPointCloudSource(), [])

  useEffect(() => {
    roomsRef.current = rooms
  }, [rooms])

  const addActivity = useCallback((message: string, level: ActivityEntry['level'] = 'info') => {
    setActivity((entries) => [
      createActivityEntry(nextActivityId.current++, message, level),
      ...entries,
    ].slice(0, 4))
  }, [])

  const addFolder = useCallback(() => {
    const id = `folder-${Date.now()}`
    setFolders((entries) => [...entries, { id, name: 'New Folder', expanded: true }])
    addActivity('Folder added to scan tree', 'success')
    return id
  }, [addActivity])

  const renameFolder = useCallback((folderId: string, name: string) => {
    const trimmedName = name.trim() || 'Untitled Folder'
    setFolders((entries) =>
      entries.map((folder) => (folder.id === folderId ? { ...folder, name: trimmedName } : folder)),
    )
  }, [])

  const toggleFolder = useCallback((folderId: string) => {
    setFolders((entries) =>
      entries.map((folder) =>
        folder.id === folderId ? { ...folder, expanded: !folder.expanded } : folder,
      ),
    )
  }, [])

  const updatePipelineJob = useCallback((roomId: string, patch: Partial<PipelineJob>) => {
    setPipelineJobs((entries) => {
      const existing = entries[roomId]
      const next: PipelineJob = {
        roomId,
        status: patch.status ?? existing?.status ?? 'running',
        stage: patch.stage ?? existing?.stage ?? 'Queued',
        progress: patch.progress ?? existing?.progress ?? 0,
      }

      return { ...entries, [roomId]: next }
    })
  }, [])

  const checkBackendStatus = useCallback(() => {
    const controller = new AbortController()
    const timeout = window.setTimeout(() => controller.abort(), 1200)

    setBackendStatus('checking')
    void pipelineApiClient
      .healthReady(controller.signal)
      .then((ready) => {
        setBackendStatus(ready ? 'connected' : 'offline')
        addActivity(
          ready
            ? `Backend API connected at ${pipelineApiClient.endpoint}`
            : 'Backend API is not ready; demo fallback remains available',
          ready ? 'success' : 'warning',
        )
      })
      .catch(() => {
        setBackendStatus('offline')
        addActivity('Backend API is offline; demo fallback remains available', 'warning')
      })
      .finally(() => window.clearTimeout(timeout))

    return () => {
      controller.abort()
      window.clearTimeout(timeout)
    }
  }, [addActivity])

  useEffect(() => {
    // Initial backend probe synchronizes UI state with the external API service.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    const cleanup = checkBackendStatus()
    return () => {
      cleanup()
    }
  }, [checkBackendStatus])

  const uploadRaw = useCallback((roomId: string, file: File, folderId?: string) => {
    const scanName = fileStem(file.name)
    const existingRoom = roomsRef.current.find((room) => room.id === roomId)
    const targetRoomId = existingRoom ? roomId : uniqueRoomId(scanName, roomsRef.current)
    setRooms((entries) =>
      existingRoom
        ? entries.map((room) =>
            room.id === roomId
              ? {
                  ...room,
                  name: scanName,
                  source: file.name,
                  folderId: folderId ?? room.folderId,
                  status: 'uploaded',
                  points: null,
                  confidence: null,
                }
              : room,
          )
        : (() => {
            return [
              ...entries,
              {
                id: targetRoomId,
                name: scanName,
                floor: 'Level 01',
                folderId: folderId ?? folders[0]?.id ?? 'existing-conditions',
                status: 'uploaded',
                source: file.name,
                points: null,
                confidence: null,
              },
            ]
          })(),
    )
    source.attachRawUpload(targetRoomId, file)
    setRevision((value) => value + 1)
    addActivity(`${file.name} assigned to ${targetRoomId}; backend upload will occur on processing`, 'success')
    return targetRoomId
  }, [addActivity, folders, source])

  const beginProcessing = useCallback((roomId: string) => {
    if (activeProcessing.current.has(roomId)) {
      return
    }

    activeProcessing.current.add(roomId)
    setRooms((entries) =>
      entries.map((room) => (room.id === roomId ? { ...room, status: 'processing' } : room)),
    )
    updatePipelineJob(roomId, {
      status: 'running',
      stage: 'Submitting backend job',
      progress: 12,
    })
    addActivity(`Submitting ${roomId} to backend pipeline`, 'info')

    void (async () => {
      try {
        const file = await source.createRawJobFile(roomId)
        const room = roomsRef.current.find((entry) => entry.id === roomId)
        const created = await pipelineApiClient.createUploadJob(file, {
          runSegmentClassification: true,
          writeFeatureCsv: true,
          areaName: room?.floor ?? 'Area',
          roomName: room?.name ?? roomId,
        })
        setBackendStatus('connected')
        addActivity(`Backend job ${created.id.slice(0, 8)} queued for ${roomId}`, 'success')
        addActivity(`Output folder: ${created.outputDirectory}`, 'info')

        let finalStatus = await pipelineApiClient.getJob(created.id)
        for (let attempt = 0; attempt < 120; attempt += 1) {
          updatePipelineJob(roomId, {
            status: mapBackendStatus(finalStatus.status),
            stage: finalStatus.status === 'queued' ? 'Queued' : 'Pipeline execution',
            progress: estimateProgress(finalStatus.status, attempt),
          })

          if (finalStatus.status === 'succeeded' || finalStatus.status === 'failed') {
            break
          }

          await wait(1000)
          finalStatus = await pipelineApiClient.getJob(created.id)
        }

        if (finalStatus.status !== 'succeeded') {
          throw new Error(finalStatus.errorMessage ?? 'Backend job did not complete successfully')
        }

        const artifactRecords = await pipelineApiClient.getArtifacts(created.id)
        const artifacts: PipelineArtifact[] = []
        for (const artifact of artifactRecords) {
          const kind = toKnownArtifactKind(artifact.kind)
          if (kind) {
            artifacts.push({
              id: `${created.id}-${kind}`,
              roomId,
              kind,
              state: 'available',
            })
          }
        }

        setArtifactsByRoom((entries) => ({ ...entries, [roomId]: artifacts }))
        setArtifactRevision((value) => value + 1)

        if (artifacts.some((artifact) => artifact.kind === 'segmented_xyz')) {
          source.attachArtifactLoader(roomId, 'segmented', () =>
            pipelineApiClient.getArtifactText(created.id, 'segmented_xyz'),
          )
        }

        if (artifacts.some((artifact) => artifact.kind === 'semantic_candidates.xyz')) {
          source.attachArtifactLoader(roomId, 'classified', () =>
            pipelineApiClient.getArtifactText(created.id, 'semantic_candidates.xyz'),
          )
        }

        setRooms((entries) =>
          entries.map((room) =>
            room.id === roomId
              ? { ...room, status: 'processed', points: null, confidence: 0.93 }
              : room,
          ),
        )
        updatePipelineJob(roomId, {
          status: 'complete',
          stage: 'Artifacts ready',
          progress: 100,
        })
        setRevision((value) => value + 1)
        addActivity(`Backend artifacts published for ${roomId}`, 'success')
      } catch (error) {
        setBackendStatus('offline')
        setRooms((entries) =>
          entries.map((room) => (room.id === roomId ? { ...room, status: 'review' } : room)),
        )
        updatePipelineJob(roomId, {
          status: 'review',
          stage: 'Backend processing failed',
          progress: 0,
        })
        addActivity(
          `Backend processing unavailable: ${explainBackendFailure(error instanceof Error ? error.message : 'unknown error')}`,
          'warning',
        )
      } finally {
        activeProcessing.current.delete(roomId)
      }
    })()
  }, [addActivity, source, updatePipelineJob])

  const completeProcessing = useCallback((roomId: string) => {
    setRooms((entries) =>
      entries.map((room) =>
        room.id === roomId ? { ...room, status: 'processed', confidence: 0.93 } : room,
      ),
    )
    updatePipelineJob(roomId, {
      status: 'complete',
      stage: 'Demo artifacts ready',
      progress: 100,
    })
    addActivity(`Segmented and classified previews available for ${roomId}`, 'success')
  }, [addActivity, updatePipelineJob])

  return (
    <StudioContext.Provider
      value={{
        rooms,
        folders,
        source,
        revision,
        artifactRevision,
        pipelineJobs,
        artifactsByRoom,
        backendStatus,
        backendEndpoint: pipelineApiClient.endpoint,
        activity,
        checkBackendStatus,
        addFolder,
        renameFolder,
        toggleFolder,
        uploadRaw,
        beginProcessing,
        completeProcessing,
        addActivity,
      }}
    >
      {children}
    </StudioContext.Provider>
  )
}

// Hooks and provider intentionally share this small state module.
// eslint-disable-next-line react-refresh/only-export-components
export function useStudioState() {
  const state = useContext(StudioContext)
  if (!state) {
    throw new Error('useStudioState must be used inside StudioStateProvider')
  }
  return state
}
