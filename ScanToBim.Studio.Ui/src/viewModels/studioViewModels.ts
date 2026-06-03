import { useEffect, useState, type DragEvent } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import type {
  ColorLegendEntry,
  ExportReadiness,
  PipelineArtifact,
  RevitMapping,
  RoomScan,
  ViewerMode,
  XyzPointCloud,
} from '../domain/models.ts'
import { pipelineApiClient } from '../api/pipelineApi.ts'
import { studioDataProvider } from '../services/studioServices.ts'
import { useStudioState } from '../state/StudioState.tsx'

export function roomLabel(room: RoomScan | undefined) {
  return room?.name ?? 'hallway_1'
}

export function validXyzFile(file: File | undefined): file is File {
  return Boolean(file?.name.toLowerCase().match(/\.(xyz|txt)$/))
}

function artifactJobId(artifact: PipelineArtifact) {
  const suffix = `-${artifact.kind}`
  return artifact.id.endsWith(suffix) ? artifact.id.slice(0, -suffix.length) : null
}

function parseCsvLine(line: string) {
  const values: string[] = []
  let current = ''
  let quoted = false

  for (let index = 0; index < line.length; index += 1) {
    const character = line[index]
    const next = line[index + 1]

    if (character === '"' && quoted && next === '"') {
      current += '"'
      index += 1
    } else if (character === '"') {
      quoted = !quoted
    } else if (character === ',' && !quoted) {
      values.push(current)
      current = ''
    } else {
      current += character
    }
  }

  values.push(current)
  return values
}

function visualLegendLabel(label: string) {
  switch (label) {
    case 'Wall':
    case 'WallCandidate':
    case 'FinishSurfaceCandidate':
      return 'FinishSurface'
    case 'FloorCandidate':
      return 'Floor'
    case 'CeilingCandidate':
      return 'Ceiling'
    default:
      return label
  }
}

export function parseClassificationColorLegend(csv: string): ColorLegendEntry[] {
  const lines = csv.split(/\r?\n/).filter((line) => line.trim())
  const header = lines[0] ? parseCsvLine(lines[0]) : []
  const labelIndex = header.indexOf('label')
  const redIndex = header.indexOf('palette_r')
  const greenIndex = header.indexOf('palette_g')
  const blueIndex = header.indexOf('palette_b')
  if (labelIndex < 0 || redIndex < 0 || greenIndex < 0 || blueIndex < 0) {
    return []
  }

  const entries = new Map<string, ColorLegendEntry>()
  for (const line of lines.slice(1)) {
    const values = parseCsvLine(line)
    const label = values[labelIndex]?.trim()
    const red = Number(values[redIndex])
    const green = Number(values[greenIndex])
    const blue = Number(values[blueIndex])
    if (!label || !Number.isFinite(red) || !Number.isFinite(green) || !Number.isFinite(blue)) {
      continue
    }

    const displayLabel = visualLegendLabel(label)
    const key = `${displayLabel}:${red}:${green}:${blue}`
    const existing = entries.get(key)
    if (existing) {
      existing.count += 1
    } else {
      entries.set(key, { label: displayLabel, color: [red, green, blue], count: 1 })
    }
  }

  const preferredOrder = [
    'Ceiling',
    'Floor',
    'FinishSurface',
    'Wall',
    'FinishSurfaceCandidate',
    'WallCandidate',
    'Door',
    'Window',
    'Beam',
    'Column',
    'Pipe',
    'Duct',
    'HvacCandidate',
    'Stair',
    'ReviewRequired',
    'Clutter',
    'Unknown',
  ]

  return [...entries.values()].sort((left, right) => {
    const leftOrder = preferredOrder.indexOf(left.label)
    const rightOrder = preferredOrder.indexOf(right.label)
    if (leftOrder !== rightOrder) {
      return (leftOrder === -1 ? preferredOrder.length : leftOrder) -
        (rightOrder === -1 ? preferredOrder.length : rightOrder)
    }
    return left.label.localeCompare(right.label)
  })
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

function useClassificationColorLegend(roomId: string, mode: ViewerMode) {
  const { artifactsByRoom, artifactRevision, folders, rooms } = useStudioState()
  const [legend, setLegend] = useState<ColorLegendEntry[]>([])
  const classificationArtifact = artifactsByRoom[roomId]?.find(
    (artifact) => artifact.kind === 'segment_classifications.csv',
  )
  const jobId = classificationArtifact ? artifactJobId(classificationArtifact) : null
  const room = rooms.find((entry) => entry.id === roomId)
  const folder = folders.find((entry) => entry.id === room?.folderId)
  const areaName = folder?.name.trim() || room?.floor || 'Area'
  const roomName = room?.name || roomId

  useEffect(() => {
    let cancelled = false
    if (mode !== 'classified' || !classificationArtifact) {
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setLegend([])
      return () => {
        cancelled = true
      }
    }

    const request = pipelineApiClient
      .getScanArtifactText(areaName, roomName, 'segment_classifications.csv')
      .catch((error) => {
        if (jobId) {
          return pipelineApiClient.getArtifactText(jobId, 'segment_classifications.csv')
        }
        throw error
      })

    void request
      .then((csv) => {
        if (!cancelled) {
          setLegend(parseClassificationColorLegend(csv))
        }
      })
      .catch(() => {
        if (!cancelled) {
          setLegend([])
        }
      })

    return () => {
      cancelled = true
    }
  }, [areaName, artifactRevision, classificationArtifact, jobId, mode, roomName])

  return legend
}

export function useInspectorViewModel(roomId: string) {
  const { artifactsByRoom, artifactRevision, rooms, source } = useStudioState()
  const backendArtifacts = artifactsByRoom[roomId]
  const [fallbackArtifacts, setFallbackArtifacts] = useState<PipelineArtifact[]>([])
  const room = rooms.find((entry) => entry.id === roomId)
  const suppressFallback = source.hasRawUpload(roomId) || room?.status === 'uploaded' || room?.status === 'processing'

  useEffect(() => {
    if (backendArtifacts?.length || suppressFallback) {
      // eslint-disable-next-line react-hooks/set-state-in-effect
      if (suppressFallback) {
        setFallbackArtifacts([])
      }
      return
    }

    void studioDataProvider.getArtifacts(roomId).then(setFallbackArtifacts)
  }, [artifactRevision, backendArtifacts, roomId, suppressFallback])

  return { artifacts: backendArtifacts?.length ? backendArtifacts : suppressFallback ? [] : fallbackArtifacts }
}

export function useViewerViewModel(mode: ViewerMode, workspace = false) {
  const params = useParams()
  const navigate = useNavigate()
  const { folders, rooms, uploadRaw, addActivity } = useStudioState()
  const roomId = params.roomId ?? rooms[0]?.id ?? 'hallway-1'
  const room = rooms.find((entry) => entry.id === roomId)
  const folder = folders.find((entry) => entry.id === room?.folderId)
  const pointCloud = usePointCloudViewModel(roomId, mode)
  const colorLegend = useClassificationColorLegend(roomId, mode)

  const acceptUpload = (file: File | undefined) => {
    if (!validXyzFile(file)) {
      addActivity('Only .xyz or .txt files can be previewed locally in v1', 'warning')
      return
    }
    const nextRoomId = uploadRaw(roomId, file, room?.folderId)
    navigate(`/viewer/raw/${nextRoomId}`)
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
    subtitle: workspace
      ? `North Tower / Level 01${folder ? ` / ${folder.name}` : ''}`
      : `${mode.toUpperCase()} POINT CLOUD PREVIEW`,
    headingEyebrow: workspace ? 'PROJECT WORKSPACE' : 'POINT CLOUD VIEWER',
    headingTitle: workspace
      ? `North Tower / Level 01${folder ? ` / ${folder.name}` : ''} / ${roomLabel(room)}`
      : `${folder ? `${folder.name} / ` : ''}${roomLabel(room)} / ${mode} preview`,
    colorLegend,
    acceptUpload,
    dropFile,
    startProcess,
  }
}

export function useImportViewModel() {
  const navigate = useNavigate()
  const { folders, uploadRaw, addActivity } = useStudioState()
  const [folderId, setFolderId] = useState(folders[0]?.id ?? 'existing-conditions')
  const [importedRoomId, setImportedRoomId] = useState('')
  const [fileName, setFileName] = useState('')

  const acceptFile = (file: File | undefined) => {
    if (!validXyzFile(file)) {
      addActivity('E57 and LAS/LAZ require a future backend adapter; select an XYZ or TXT file now', 'warning')
      return
    }
    const nextRoomId = uploadRaw('__new__', file, folderId)
    setImportedRoomId(nextRoomId)
    setFileName(file.name)
  }

  const dropFile = (event: DragEvent) => {
    event.preventDefault()
    acceptFile(event.dataTransfer.files[0])
  }

  const previewRawScan = () => {
    if (importedRoomId) {
      navigate(`/viewer/raw/${importedRoomId}`)
    }
  }

  return {
    folders,
    folderId,
    setFolderId,
    fileName,
    acceptFile,
    dropFile,
    previewRawScan,
    previewDisabled: !importedRoomId,
  }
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
  const roomId = rooms.find((room) => room.status === 'review')?.id ?? rooms[0]?.id ?? 'hallway-1'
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
  const [exporting, setExporting] = useState(false)
  const { addActivity, artifactsByRoom, backendJobIdsByRoom, rooms } = useStudioState()

  useEffect(() => {
    void studioDataProvider.getExportReadiness().then(setReadiness)
  }, [])

  const exportTarget = rooms
    .map((room) => ({
      room,
      jobId: backendJobIdsByRoom[room.id],
      hasIfc: artifactsByRoom[room.id]?.some(
        (artifact) => artifact.kind === 'building.ifc' && artifact.state === 'available',
      ),
      hasHandoff: artifactsByRoom[room.id]?.some(
        (artifact) => artifact.kind === 'bim_handoff.json' && artifact.state === 'available',
      ),
    }))
    .find((entry) => entry.jobId && entry.hasIfc)

  const prepare = async () => {
    if (!exportTarget) {
      addActivity('Run backend processing first; no IFC artifact is available yet', 'warning')
      return
    }

    setExporting(true)
    try {
      const blob = await pipelineApiClient.getArtifactBlob(exportTarget.jobId, 'building.ifc')
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `${exportTarget.room.name.toLowerCase().replace(/[^a-z0-9]+/g, '-')}-building.ifc`
      document.body.append(link)
      link.click()
      link.remove()
      URL.revokeObjectURL(url)
      setPrepared(true)
      addActivity(`IFC export downloaded for ${exportTarget.room.name}`, 'success')
    } catch (error) {
      addActivity(
        `IFC export download failed: ${error instanceof Error ? error.message : 'unknown error'}`,
        'warning',
      )
    } finally {
      setExporting(false)
    }
  }

  return {
    readiness,
    prepared,
    exporting,
    ifcAvailable: Boolean(exportTarget),
    exportRoomName: exportTarget?.room.name,
    handoffAvailable: Boolean(exportTarget?.hasHandoff),
    prepare,
  }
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
