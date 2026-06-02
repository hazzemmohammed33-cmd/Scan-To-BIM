import { useEffect, useState, type DragEvent } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import type {
  ExportReadiness,
  PipelineArtifact,
  RevitMapping,
  RoomScan,
  ViewerMode,
  XyzPointCloud,
} from '../domain/models.ts'
import { studioDataProvider } from '../services/studioServices.ts'
import { useStudioState } from '../state/StudioState.tsx'

export function roomLabel(room: RoomScan | undefined) {
  return room?.name ?? 'Room 101'
}

export function validXyzFile(file: File | undefined): file is File {
  return Boolean(file?.name.toLowerCase().endsWith('.xyz'))
}

export function usePointCloudViewModel(roomId: string, mode: ViewerMode) {
  const { source, revision } = useStudioState()
  const [cloud, setCloud] = useState<XyzPointCloud | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  useEffect(() => {
    let cancelled = false
    // A source or route change begins a new asynchronous local-asset read.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setLoading(true)
    setError('')
    const request =
      mode === 'raw'
        ? source.loadRaw(roomId)
        : mode === 'segmented'
          ? source.loadSegmented(roomId)
          : source.loadClassified(roomId)

    void request
      .then((value) => {
        if (!cancelled) {
          setCloud(value)
        }
      })
      .catch((reason: unknown) => {
        if (!cancelled) {
          setCloud(null)
          setError(reason instanceof Error ? reason.message : 'Preview failed')
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false)
        }
      })

    return () => {
      cancelled = true
    }
  }, [mode, revision, roomId, source])

  return { cloud, loading, error }
}

export function useInspectorViewModel(roomId: string) {
  const { artifactsByRoom, artifactRevision, rooms, source } = useStudioState()
  const backendArtifacts = artifactsByRoom[roomId]
  const [fallbackArtifacts, setFallbackArtifacts] = useState<PipelineArtifact[]>([])
  const room = rooms.find((entry) => entry.id === roomId)

  useEffect(() => {
    if (backendArtifacts?.length) {
      return
    }

    if (source.hasRawUpload(roomId) || room?.status === 'uploaded' || room?.status === 'processing') {
      setFallbackArtifacts([])
      return
    }

    void studioDataProvider.getArtifacts(roomId).then(setFallbackArtifacts)
  }, [artifactRevision, backendArtifacts, room?.status, roomId, source])

  return { artifacts: backendArtifacts?.length ? backendArtifacts : fallbackArtifacts }
}

export function useViewerViewModel(mode: ViewerMode, workspace = false) {
  const params = useParams()
  const navigate = useNavigate()
  const { rooms, uploadRaw, addActivity } = useStudioState()
  const roomId = params.roomId ?? 'room-101'
  const room = rooms.find((entry) => entry.id === roomId)
  const pointCloud = usePointCloudViewModel(roomId, mode)

  const acceptUpload = (file: File | undefined) => {
    if (!validXyzFile(file)) {
      addActivity('Only .xyz files can be previewed locally in v1', 'warning')
      return
    }
    uploadRaw(roomId, file)
    navigate(`/viewer/raw/${roomId}`)
  }

  const dropFile = (event: DragEvent) => {
    event.preventDefault()
    acceptUpload(event.dataTransfer.files[0])
  }

  const startProcess = () => {
    navigate(`/processing/${roomId}`)
  }

  return {
    roomId,
    room,
    workspace,
    mode,
    ...pointCloud,
    title: workspace ? 'Multi-Room Workspace' : roomLabel(room),
    subtitle: workspace ? 'North Tower / Level 01' : `${mode.toUpperCase()} POINT CLOUD PREVIEW`,
    headingEyebrow: workspace ? 'PROJECT WORKSPACE' : 'POINT CLOUD VIEWER',
    headingTitle: workspace ? 'Multi-Room Workspace' : `${roomLabel(room)} / ${mode} preview`,
    acceptUpload,
    dropFile,
    startProcess,
  }
}

export function useImportViewModel() {
  const navigate = useNavigate()
  const { rooms, uploadRaw, addActivity } = useStudioState()
  const [roomId, setRoomId] = useState('room-102')
  const [fileName, setFileName] = useState('')

  const acceptFile = (file: File | undefined) => {
    if (!validXyzFile(file)) {
      addActivity('E57 and LAS/LAZ require a future backend adapter; select an XYZ file now', 'warning')
      return
    }
    uploadRaw(roomId, file)
    setFileName(file.name)
  }

  const dropFile = (event: DragEvent) => {
    event.preventDefault()
    acceptFile(event.dataTransfer.files[0])
  }

  const previewRawScan = () => navigate(`/viewer/raw/${roomId}`)

  return { rooms, roomId, setRoomId, fileName, acceptFile, dropFile, previewRawScan }
}

export function useProcessingViewModel() {
  const { roomId = 'room-101' } = useParams()
  const navigate = useNavigate()
  const { rooms, beginProcessing, completeProcessing, pipelineJobs } = useStudioState()
  const room = rooms.find((entry) => entry.id === roomId)
  const pointCloud = usePointCloudViewModel(roomId, 'raw')
  const job = pipelineJobs[roomId]
  const [progress, setProgress] = useState(18)

  useEffect(() => {
    beginProcessing(roomId)
    const timer = window.setInterval(() => setProgress((value) => Math.min(value + 7, 86)), 950)
    return () => window.clearInterval(timer)
  }, [beginProcessing, roomId])

  const complete = () => {
    if (job?.status !== 'complete') {
      return
    }

    completeProcessing(roomId)
    navigate(`/viewer/segmented/${roomId}`)
  }

  return {
    roomId,
    room,
    progress: job?.progress ?? progress,
    stage: job?.stage ?? 'Semantic candidate generation',
    complete,
    completeDisabled: job?.status !== 'complete',
    ...pointCloud,
  }
}

export function useReviewViewModel() {
  const { rooms, addActivity } = useStudioState()
  const roomId = 'room-104'
  const room = rooms.find((entry) => entry.id === roomId)
  const pointCloud = usePointCloudViewModel(roomId, 'classified')

  const confirmSelected = () => addActivity('Review decisions stored in demo state', 'success')

  return { roomId, room, confirmSelected, ...pointCloud }
}

export function useMappingViewModel() {
  const [mappings, setMappings] = useState<RevitMapping[]>([])
  const { addActivity } = useStudioState()

  useEffect(() => {
    void studioDataProvider.getMappings().then(setMappings)
  }, [])

  const savePreset = () => addActivity('Mapping preset saved locally', 'success')

  return { mappings, savePreset }
}

export function useExportViewModel() {
  const [readiness, setReadiness] = useState<ExportReadiness | null>(null)
  const [prepared, setPrepared] = useState(false)
  const { addActivity } = useStudioState()

  useEffect(() => {
    void studioDataProvider.getExportReadiness().then(setReadiness)
  }, [])

  const prepare = () => {
    setPrepared(true)
    addActivity('Mock handoff package prepared; no file exported', 'success')
  }

  return { readiness, prepared, prepare }
}

export function useBridgeViewModel() {
  const [connected, setConnected] = useState(false)
  const { addActivity } = useStudioState()

  const toggle = () => {
    setConnected((value) => !value)
    addActivity('Bridge control changed in visual mock only', 'info')
  }

  return { connected, toggle }
}
