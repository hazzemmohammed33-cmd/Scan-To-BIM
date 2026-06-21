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
import type {
  HostNotification,
  HostServiceStatus,
  PipelineArtifact,
  PipelineJob,
  ProcessingDirectives,
  RevitReviewDecision,
  RevitReviewResponse,
  RoomScan,
  ScanFolder,
} from '../domain/models.ts'
import { LocalDemoPointCloudSource } from '../pointcloud/previewSources.ts'
import {
  BACKEND_JOB_POLL_INTERVAL_MS,
  BACKEND_JOB_POLL_TIMEOUT_MS,
  hasBackendJobPollingTimedOut,
  isTerminalBackendJobStatus,
} from './backendJobPolling.ts'
import { randLaOutcomeFromReviewArtifact } from './randLaStatus.ts'

interface ActivityEntry {
  id: number
  message: string
  level: 'info' | 'success' | 'warning' | 'error'
  createdAt: string
}

const ACTIVITY_TIMEOUT_MS = 5000

interface StudioState {
   rooms: RoomScan[]
   folders: ScanFolder[]
   source: LocalDemoPointCloudSource
   revision: number
   artifactRevision: number
   pipelineJobs: Record<string, PipelineJob>
   artifactsByRoom: Record<string, PipelineArtifact[]>
   backendJobIdsByRoom: Record<string, string>
   reviewedPlansByRoom: Record<string, RevitReviewResponse>
   processingDirectivesByRoom: Record<string, ProcessingDirectives>
   backendStatus: 'checking' | 'connected' | 'offline'
   backendEndpoint: string
   aiPlannerStatus: 'ready' | 'unavailable'
   activity: ActivityEntry[]
   checkBackendStatus: () => void
   addFolder: () => string
   renameFolder: (folderId: string, name: string) => void
   finalizeFolderName: (folderId: string) => void
   toggleFolder: (folderId: string) => void
   moveRoomToFolder: (roomId: string, folderId: string) => void
   deleteRoom: (roomId: string) => void
   deleteFolder: (folderId: string) => void
   duplicateFolder: (folderId: string) => void
   uploadRaw: (roomId: string, file: File, folderId?: string) => string
   beginProcessing: (roomId: string, directives?: ProcessingDirectives) => void
   uploadForPreview: (roomId: string) => Promise<void>
   completeProcessing: (roomId: string) => void
    saveReviewDecisions: (
      roomId: string,
      decisions: RevitReviewDecision[],
      source?: {
        kind: 'normalized_room_shell_plan.json'
        path: string
        identity: string
      },
    ) => Promise<RevitReviewResponse>
   addActivity: (message: string, level?: ActivityEntry['level'], persistent?: boolean) => void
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

function explainBackendFailure(message: string, failureCode: string | undefined) {
   if (message.includes('Scan-quality preflight failed')) {
     return `${message}. The scan did not pass a preflight gate; inspect *_preflight.json in the output folder for pd_pts_per_m3_p10, doc_p10, and threshold details.`
   }

   if (failureCode === 'topology_generation_failed') {
     return `${message}. Room shell topology generation failed; inspect *_ai_revit_action_plan.json and *_ai_revit_review.json for floor/ceiling candidates.`
   }

   if (failureCode === 'preview_generation_failed') {
     return `${message}. Execution preview generation failed; check geometry validity in *_normalized_room_shell_plan.json.`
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

const storageKeys = {
  rooms: 'scan-to-bim.studio.rooms',
  folders: 'scan-to-bim.studio.folders',
  pipelineJobs: 'scan-to-bim.studio.pipelineJobs',
  artifactsByRoom: 'scan-to-bim.studio.artifactsByRoom',
  backendJobIdsByRoom: 'scan-to-bim.studio.backendJobIdsByRoom',
  reviewedPlansByRoom: 'scan-to-bim.studio.reviewedPlansByRoom',
  processingDirectivesByRoom: 'scan-to-bim.studio.processingDirectivesByRoom',
}

const fullSceneDirectives: ProcessingDirectives = {
  originalInstruction: '',
  excludedElements: [],
  isFullScene: true,
  preferredPlanningModel: undefined,
}

function readStoredState<T>(key: string, fallback: T): T {
  try {
    const raw = window.localStorage.getItem(key)
    return raw ? (JSON.parse(raw) as T) : structuredClone(fallback)
  } catch {
    return structuredClone(fallback)
  }
}

function writeStoredState(key: string, value: unknown) {
  try {
    window.localStorage.setItem(key, JSON.stringify(value))
  } catch {
    // Workspace state is best-effort; large imported previews can hit browser quota.
  }
}

function fileStem(fileName: string) {
  return fileName.replace(/\.(xyz|txt|e57)$/i, '')
}

function artifactJobId(artifact: PipelineArtifact) {
  const suffix = `-${artifact.kind}`
  return artifact.id.endsWith(suffix) ? artifact.id.slice(0, -suffix.length) : null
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
  const [rooms, setRooms] = useState<RoomScan[]>(() => readStoredState(storageKeys.rooms, demoRooms))
  const [folders, setFolders] = useState<ScanFolder[]>(() => readStoredState(storageKeys.folders, demoFolders))
  const [revision, setRevision] = useState(0)
  const [artifactRevision, setArtifactRevision] = useState(0)
  const [pipelineJobs, setPipelineJobs] = useState<Record<string, PipelineJob>>(() =>
    readStoredState(storageKeys.pipelineJobs, {}),
  )
  const [artifactsByRoom, setArtifactsByRoom] = useState<Record<string, PipelineArtifact[]>>(() =>
    readStoredState(storageKeys.artifactsByRoom, {}),
  )
  const [backendJobIdsByRoom, setBackendJobIdsByRoom] = useState<Record<string, string>>(() =>
    readStoredState(storageKeys.backendJobIdsByRoom, {}),
  )
  const [reviewedPlansByRoom, setReviewedPlansByRoom] = useState<Record<string, RevitReviewResponse>>(() =>
    readStoredState(storageKeys.reviewedPlansByRoom, {}),
  )
  const [processingDirectivesByRoom, setProcessingDirectivesByRoom] = useState<Record<string, ProcessingDirectives>>(() =>
    readStoredState(storageKeys.processingDirectivesByRoom, {}),
  )
  const [backendStatus, setBackendStatus] = useState<'checking' | 'connected' | 'offline'>('checking')
  const [aiPlannerStatus, setAiPlannerStatus] = useState<'ready' | 'unavailable'>('unavailable')
  const [activity, setActivity] = useState<ActivityEntry[]>([
    createActivityEntry(1, 'Local XYZ / TXT preview source ready', 'success'),
    createActivityEntry(2, `Pipeline API target: ${pipelineApiClient.endpoint}`, 'info'),
  ])
  const nextActivityId = useRef(3)
  const activityTimeouts = useRef(new Map<number, number>())
  const activeProcessing = useRef(new Set<string>())
  const roomsRef = useRef<RoomScan[]>(rooms)
  const source = useMemo(() => new LocalDemoPointCloudSource(), [])

  useEffect(() => {
    roomsRef.current = rooms
  }, [rooms])

  useEffect(() => {
    writeStoredState(storageKeys.rooms, rooms)
  }, [rooms])

  useEffect(() => {
    writeStoredState(storageKeys.folders, folders)
  }, [folders])

  useEffect(() => {
    writeStoredState(storageKeys.pipelineJobs, pipelineJobs)
  }, [pipelineJobs])

  useEffect(() => {
    writeStoredState(storageKeys.artifactsByRoom, artifactsByRoom)
  }, [artifactsByRoom])

  useEffect(() => {
    writeStoredState(storageKeys.backendJobIdsByRoom, backendJobIdsByRoom)
  }, [backendJobIdsByRoom])

  useEffect(() => {
    writeStoredState(storageKeys.reviewedPlansByRoom, reviewedPlansByRoom)
  }, [reviewedPlansByRoom])

  useEffect(() => {
    writeStoredState(storageKeys.processingDirectivesByRoom, processingDirectivesByRoom)
  }, [processingDirectivesByRoom])

  useEffect(() => {
    return () => {
      activityTimeouts.current.forEach((timeoutId) => window.clearTimeout(timeoutId))
      activityTimeouts.current.clear()
    }
  }, [])

  useEffect(() => {
    for (const [roomId, artifacts] of Object.entries(artifactsByRoom)) {
      const room = rooms.find((entry) => entry.id === roomId)
      const folder = folders.find((entry) => entry.id === room?.folderId)
      const segmented = artifacts.find((artifact) => artifact.kind === 'segmented_xyz')
      const classified = artifacts.find((artifact) => artifact.kind === 'semantic_candidates.xyz')
      const persistedJobId = backendJobIdsByRoom[roomId] ?? null
      const segmentedJobId = segmented ? artifactJobId(segmented) ?? persistedJobId : persistedJobId
      const classifiedJobId = classified ? artifactJobId(classified) ?? persistedJobId : persistedJobId

      if (room) {
        const areaName = folder?.name.trim() || room.floor || 'Area'
        const roomName = room.name || room.id
        source.attachRawLoader(roomId, () =>
          pipelineApiClient.getScanInputText(areaName, roomName),
        )

        if (segmented) {
          source.attachArtifactLoader(roomId, 'segmented', async () => {
            if (segmentedJobId) {
              try {
                return await pipelineApiClient.getArtifactText(segmentedJobId, 'segmented_xyz')
              } catch {
                // Fall back to scan storage for legacy persisted rooms and renamed folders.
              }
            }

            try {
              return await pipelineApiClient.getScanArtifactText(areaName, roomName, 'segmented_xyz')
            } catch (error) {
              throw error
            }
          })
        }

        if (classified) {
          source.attachArtifactLoader(roomId, 'classified', async () => {
            if (classifiedJobId) {
              try {
                return await pipelineApiClient.getArtifactText(classifiedJobId, 'semantic_candidates.xyz')
              } catch {
                // Fall back to scan storage for legacy persisted rooms and renamed folders.
              }
            }

            try {
              return await pipelineApiClient.getScanArtifactText(areaName, roomName, 'semantic_candidates.xyz')
            } catch (error) {
              throw error
            }
          })
        }
      }
    }
  }, [artifactsByRoom, backendJobIdsByRoom, folders, rooms, source])

  const addActivity = useCallback((
    message: string,
    level: ActivityEntry['level'] = 'info',
    persistent = false,
  ) => {
    const activityId = nextActivityId.current++
    const entry = createActivityEntry(activityId, message, level)

    setActivity((entries) => {
      const nextEntries = [entry, ...entries]
      const trimmedEntries = nextEntries.slice(0, 4)

      for (const removedEntry of nextEntries.slice(4)) {
        const timeoutId = activityTimeouts.current.get(removedEntry.id)
        if (timeoutId !== undefined) {
          window.clearTimeout(timeoutId)
          activityTimeouts.current.delete(removedEntry.id)
        }
      }

      return trimmedEntries
    })

    if (persistent) {
      return
    }

    const timeoutId = window.setTimeout(() => {
      activityTimeouts.current.delete(activityId)
      setActivity((entries) => entries.filter((entry) => entry.id !== activityId))
    }, ACTIVITY_TIMEOUT_MS)

    activityTimeouts.current.set(activityId, timeoutId)
  }, [])

  useEffect(() => {
    const handleHostNotification = (event: Event) => {
      const notification = (event as CustomEvent<HostNotification>).detail
      if (!notification || notification.schema_version !== '1.0' || notification.type !== 'services_changed') {
        return
      }

      const services = Array.isArray(notification.payload.services)
        ? (notification.payload.services as HostServiceStatus[])
        : []
      const pipelineApi = services.find((service) => service.service === 'pipeline_api')
      const ollamaSidecar = services.find((service) => service.service === 'ollama_revit_sidecar')

      if (pipelineApi) {
        if (pipelineApi.endpoint) {
          pipelineApiClient.configureBaseUrl(pipelineApi.endpoint)
        }
        setBackendStatus(pipelineApi.state === 'ready' ? 'connected' : 'offline')
        addActivity(
          pipelineApi.state === 'ready'
            ? `Backend API connected at ${pipelineApiClient.endpoint}`
            : `Backend API unavailable at ${pipelineApi.endpoint}: ${pipelineApi.detail}`,
          pipelineApi.state === 'ready' ? 'success' : 'warning',
        )
      }

      if (ollamaSidecar) {
        setAiPlannerStatus(ollamaSidecar.state === 'ready' ? 'ready' : 'unavailable')
      }
    }

    window.addEventListener('scanToBimHostNotification', handleHostNotification)
    return () => window.removeEventListener('scanToBimHostNotification', handleHostNotification)
  }, [addActivity])

  const addFolder = useCallback(() => {
    const id = `folder-${Date.now()}`
    setFolders((entries) => [...entries, { id, name: 'New Folder', expanded: true }])
    addActivity('Folder added to scan tree', 'success')
    return id
  }, [addActivity])

  const renameFolder = useCallback((folderId: string, name: string) => {
    setFolders((entries) =>
      entries.map((folder) => (folder.id === folderId ? { ...folder, name } : folder)),
    )
  }, [])

  const finalizeFolderName = useCallback((folderId: string) => {
    setFolders((entries) =>
      entries.map((folder) =>
        folder.id === folderId ? { ...folder, name: folder.name.trim() || 'Untitled Folder' } : folder,
      ),
    )
  }, [])

  const toggleFolder = useCallback((folderId: string) => {
    setFolders((entries) =>
      entries.map((folder) =>
        folder.id === folderId ? { ...folder, expanded: !folder.expanded } : folder,
      ),
    )
  }, [])

  const moveRoomToFolder = useCallback((roomId: string, folderId: string) => {
    const room = roomsRef.current.find((entry) => entry.id === roomId)
    const folder = folders.find((entry) => entry.id === folderId)
    if (!room || !folder || room.folderId === folderId) {
      return
    }

    setRooms((entries) =>
      entries.map((entry) => (entry.id === roomId ? { ...entry, folderId } : entry)),
    )
    setFolders((entries) =>
      entries.map((entry) => (entry.id === folderId ? { ...entry, expanded: true } : entry)),
    )
    addActivity(`${room.name} moved to ${folder.name || 'Untitled Folder'}`, 'success')
  }, [addActivity, folders])

  const deleteRoom = useCallback((roomId: string) => {
    const room = roomsRef.current.find((entry) => entry.id === roomId)
    if (!room) {
      return
    }

    const folder = folders.find((entry) => entry.id === room.folderId)
    const areaName = folder?.name.trim() || room.floor || 'Area'
    const roomName = room.name || room.id

    activeProcessing.current.delete(roomId)
    source.forgetRoom(roomId)
    setRooms((entries) => entries.filter((entry) => entry.id !== roomId))
    setPipelineJobs((entries) => {
      const next = { ...entries }
      delete next[roomId]
      return next
    })
    setArtifactsByRoom((entries) => {
      const next = { ...entries }
      delete next[roomId]
      return next
    })
    setBackendJobIdsByRoom((entries) => {
      const next = { ...entries }
      delete next[roomId]
      return next
    })
    setReviewedPlansByRoom((entries) => {
      const next = { ...entries }
      delete next[roomId]
      return next
    })
setProcessingDirectivesByRoom((entries) => {
       const next = { ...entries }
       delete next[roomId]
       return next
     })
     setRevision((value) => value + 1)
     setArtifactRevision((value) => value + 1)
     addActivity(`${roomName} removed from workspace`, 'success')

     void pipelineApiClient
       .deleteScanStorage(areaName, roomName)
       .then(() => addActivity(`Deleted .tmp storage for ${areaName} / ${roomName}`, 'success'))
       .catch((error) =>
         addActivity(
           `Workspace entry deleted, but .tmp cleanup needs the backend online: ${
             error instanceof Error ? error.message : 'unknown error'
           }`,
           'warning',
         ),
       )
   }, [addActivity, folders, source])

   const deleteFolder = useCallback((folderId: string) => {
     const folder = folders.find((entry) => entry.id === folderId)
     if (!folder) {
       return
     }

     // Delete all rooms in the folder first
     const roomsInFolder = roomsRef.current.filter((room) => room.folderId === folderId)
     roomsInFolder.forEach((room) => {
       deleteRoom(room.id)
     })

     // Delete the folder
     setFolders((entries) => entries.filter((entry) => entry.id !== folderId))
     addActivity(`Folder "${folder.name}" and its ${roomsInFolder.length} rooms deleted`, 'success')
   }, [folders, deleteRoom])

   const duplicateFolder = useCallback((folderId: string) => {
     const sourceFolder = folders.find((entry) => entry.id === folderId)
     if (!sourceFolder) {
       return
     }

     // Generate unique name for duplicate
     let duplicateName = `${sourceFolder.name} (1)`
     const existingNames = new Set(folders.map((f) => f.name))
     let counter = 1
     while (existingNames.has(duplicateName)) {
       counter += 1
       duplicateName = `${sourceFolder.name} (${counter})`
     }

     const newFolderId = `folder-${Date.now()}`
     setFolders((entries) => [
       ...entries,
       { id: newFolderId, name: duplicateName, expanded: true },
     ])
     addActivity(`Folder "${sourceFolder.name}" duplicated to "${duplicateName}"`, 'success')
   }, [folders])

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
    const isE57 = file.name.toLowerCase().endsWith('.e57')
    const targetFolderId = folderId ?? folders[0]?.id ?? 'existing-conditions'
    setRooms((entries) =>
      existingRoom
        ? entries.map((room) =>
            room.id === roomId
              ? {
                  ...room,
                  name: scanName,
                  source: file.name,
                  folderId: targetFolderId,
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
                folderId: targetFolderId,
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
    addActivity(
      isE57
        ? `${file.name} assigned to ${targetRoomId}; click Preview to convert to XYZ`
        : `${file.name} assigned to ${targetRoomId}; backend upload will occur on processing`,
      'success',
    )
    return targetRoomId
  }, [addActivity, folders, source])

  // Upload-only function for E57 preview - converts E57 to XYZ without full processing
  const uploadForPreview = useCallback(async (roomId: string) => {
    const room = roomsRef.current.find((entry) => entry.id === roomId)
    const roomUpload = source.getRawUpload(roomId)
    if (!room || !roomUpload) {
      addActivity(`No room or upload found for ${roomId}`, 'warning')
      return
    }

    const folder = folders.find((entry) => entry.id === room.folderId)
    const areaName = folder?.name.trim() || room.floor || 'Area'
    const roomName = room.name || roomId
    console.log(`[uploadForPreview] Uploading ${roomUpload.name} as area=${areaName}, room=${roomName}`)

    // Register the scan-input loader before the upload request so the viewer can
    // keep polling for the converted XYZ even if the upload response is delayed
    // or reports a transient failure after the file has been written.
    source.attachRawLoader(roomId, () =>
      pipelineApiClient.getScanInputText(areaName, roomName),
    )

    try {
      const lowerFileName = roomUpload.name.toLowerCase()
      const inputFormat =
        lowerFileName.endsWith('.e57') ? 'e57' : lowerFileName.endsWith('.txt') ? 'txt' : 'auto'
      await pipelineApiClient.createUploadJob(roomUpload, {
        previewOnly: true,
        inputFormat,
        areaName,
        roomName,
      })
      console.log(`[uploadForPreview] Upload complete for area=${areaName}, room=${roomName}`)
      addActivity(`Converted to XYZ for preview`, 'success')
    } catch (error) {
      // The raw loader is already attached above, so the viewer will poll for
      // the XYZ independently once navigation occurs.
      addActivity(`Preview upload failed: ${error instanceof Error ? error.message : 'unknown'}`, 'warning')
    }
  }, [folders, source, addActivity])

  const beginProcessing = useCallback((roomId: string, directives: ProcessingDirectives = fullSceneDirectives) => {
    if (activeProcessing.current.has(roomId)) {
      return
    }

    setProcessingDirectivesByRoom((entries) => ({ ...entries, [roomId]: directives }))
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
         let jobSubmitted = false
         let finalStatusFailureCode: string | undefined
         let pollingTimedOut = false
         let randLaFailureReported = false
        try {
          const file = await source.createRawJobFile(roomId)
          const room = roomsRef.current.find((entry) => entry.id === roomId)
          const folder = folders.find((entry) => entry.id === room?.folderId)
          const lowerFileName = file.name.toLowerCase()
          const inputFormat =
            lowerFileName.endsWith('.e57') ? 'e57' : lowerFileName.endsWith('.txt') ? 'txt' : 'auto'
          const areaName = folder?.name.trim() || room?.floor || 'Area'
          const roomNameFromFolder = room?.name ?? roomId
          const created = await pipelineApiClient.createUploadJob(file, {
            runSegmentClassification: true,
            writeFeatureCsv: true,
            force: true,
            inputFormat,
            classificationMode: 'integration',
            exportMode: 'revit',
            projectContextPath: 'config/project_context.json',
            normalK: 14,
            segmentK: 18,
            segmentAngleDegrees: 2,
            segmentMinSize: 30,
            curvatureThreshold: 0.03,
            segmentPlaneBoundary: true,
            segmentPlaneOffsetThreshold: 0.03,
            scanQualityThresholdsPath: 'config/scan_quality_thresholds_evaluation.yaml',
            randLaEndpoint: 'http://127.0.0.1:8002/predict_randla',
            randLaRequestTimeoutSeconds: 300,
            randLaMinCoverage: 0.5,
            randLaMinVote: 0.65,
            randLaMinConfidence: 0.6,
            processingDirectives: directives,
            areaName,
            roomName: roomNameFromFolder,
          })

          // Attach raw loader for E57/XYZ preview after successful upload
          source.attachRawLoader(roomId, () =>
            pipelineApiClient.getScanInputText(areaName, roomNameFromFolder),
          )

          jobSubmitted = true
          setBackendStatus('connected')
          setBackendJobIdsByRoom((entries) => ({ ...entries, [roomId]: created.id }))
          addActivity(`Backend job ${created.id.slice(0, 8)} queued for ${roomId}`, 'success')
          addActivity(`Output folder: ${created.outputDirectory}`, 'info')

         const pollingStartedAt = Date.now()
         let finalStatus = await pipelineApiClient.getJob(created.id)
         for (;;) {
           updatePipelineJob(roomId, {
             status: mapBackendStatus(finalStatus.status),
             stage: finalStatus.progressStage ?? finalStatus.stage ?? 'Pipeline execution',
             progress: finalStatus.progressPercent ?? 0,
             randLaStatus: finalStatus.randLaStatus,
             randLaDetail: finalStatus.randLaDetail,
           })

           if (finalStatus.randLaStatus === 'failed' && !randLaFailureReported) {
             randLaFailureReported = true
             addActivity(
               `RandLA classification failed for ${roomId}: ${finalStatus.randLaDetail || 'geometry fallback was used.'}`,
               'error',
               true,
             )
           }

           if (isTerminalBackendJobStatus(finalStatus.status)) {
             break
           }

           if (hasBackendJobPollingTimedOut(pollingStartedAt, Date.now())) {
             pollingTimedOut = true
             const timeoutMinutes = BACKEND_JOB_POLL_TIMEOUT_MS / 60_000
             throw new Error(
               `Backend job ${created.id.slice(0, 8)} is still ${finalStatus.status} after ${timeoutMinutes} minutes. ` +
               'The backend may still complete; check the job status before starting another run.',
             )
           }

           await wait(BACKEND_JOB_POLL_INTERVAL_MS)
           finalStatus = await pipelineApiClient.getJob(created.id)
         }

         if (finalStatus.status !== 'succeeded') {
           finalStatusFailureCode = finalStatus.failureCode
           throw new Error(
             finalStatus.errorMessage ??
             (finalStatusFailureCode ? `${finalStatusFailureCode}` : 'Backend job did not complete successfully')
           )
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

        let resolvedRandLaStatus = finalStatus.randLaStatus
        let resolvedRandLaDetail = finalStatus.randLaDetail
        if (
          (!resolvedRandLaStatus || resolvedRandLaStatus === 'pending' || resolvedRandLaStatus === 'running') &&
          artifacts.some((artifact) => artifact.kind === 'ai_revit_review.json')
        ) {
          const reviewArtifact = await pipelineApiClient.getArtifactText(created.id, 'ai_revit_review.json')
          const artifactOutcome = randLaOutcomeFromReviewArtifact(reviewArtifact)
          if (artifactOutcome) {
            resolvedRandLaStatus = artifactOutcome.status
            resolvedRandLaDetail = artifactOutcome.detail
          }
        }

        if (resolvedRandLaStatus === 'failed' && !randLaFailureReported) {
          randLaFailureReported = true
          addActivity(
            `RandLA classification failed for ${roomId}: ${resolvedRandLaDetail || 'geometry fallback was used.'}`,
            'error',
            true,
          )
        }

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
          randLaStatus: resolvedRandLaStatus,
          randLaDetail: resolvedRandLaDetail,
        })
        setRevision((value) => value + 1)
        addActivity(`Backend artifacts published for ${roomId}`, 'success')
      } catch (error) {
        setBackendStatus(jobSubmitted ? 'connected' : 'offline')
        setRooms((entries) =>
          entries.map((room) => (room.id === roomId ? { ...room, status: 'review' } : room)),
        )
         updatePipelineJob(roomId, {
           status: 'review',
           stage: pollingTimedOut ? 'Backend job still running' : 'Backend processing failed',
           progress: 0,
         })
 addActivity(
            jobSubmitted
              ? `${pollingTimedOut ? 'Backend job still running' : 'Backend job failed'}: ${explainBackendFailure(error instanceof Error ? error.message : 'unknown error', finalStatusFailureCode)}`
              : `Backend processing unavailable: ${explainBackendFailure(error instanceof Error ? error.message : 'unknown error', finalStatusFailureCode)}`,
           'warning',
         )
      } finally {
        activeProcessing.current.delete(roomId)
      }
    })()
  }, [addActivity, folders, source, updatePipelineJob])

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

  const saveReviewDecisions = useCallback(async (
    roomId: string,
    decisions: RevitReviewDecision[],
    source?: {
      kind: 'normalized_room_shell_plan.json'
      path: string
      identity: string
    },
  ) => {
    const jobId = backendJobIdsByRoom[roomId]
    if (!jobId) {
      throw new Error('No backend job is associated with this scan yet.')
    }

    const response = await pipelineApiClient.confirmReview(jobId, {
      schema_version: '1.0',
      room_id: roomId,
      source_action_plan_path: source?.path,
      source_plan_kind: source?.kind,
      source_plan_identity: source?.identity,
      decisions,
    })
    setReviewedPlansByRoom((entries) => ({ ...entries, [roomId]: response }))

    const artifactRecords = await pipelineApiClient.getArtifacts(jobId)
    const artifacts: PipelineArtifact[] = []
    for (const artifact of artifactRecords) {
      const kind = toKnownArtifactKind(artifact.kind)
      if (kind) {
        artifacts.push({
          id: `${jobId}-${kind}`,
          roomId,
          kind,
          state: 'available',
          identity: artifact.identity ?? undefined,
          path: artifact.path ?? undefined,
        })
      }
    }

    setArtifactsByRoom((entries) => ({ ...entries, [roomId]: artifacts }))
    setArtifactRevision((value) => value + 1)
    addActivity(
      `Review decisions saved to reviewed draw plan: ${response.reviewed_normalized_room_shell_plan_path}`,
      'success',
    )
    return response
  }, [addActivity, backendJobIdsByRoom])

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
         backendJobIdsByRoom,
         reviewedPlansByRoom,
         processingDirectivesByRoom,
         backendStatus,
         backendEndpoint: pipelineApiClient.endpoint,
         aiPlannerStatus,
         activity,
         checkBackendStatus,
         addFolder,
         renameFolder,
         finalizeFolderName,
         toggleFolder,
         moveRoomToFolder,
         deleteRoom,
         deleteFolder,
         duplicateFolder,
         uploadRaw,
         beginProcessing,
         uploadForPreview,
         completeProcessing,
         saveReviewDecisions,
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
