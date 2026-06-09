import {
  AlertTriangle,
  Box,
  ChevronDown,
  ChevronRight,
  CheckCircle2,
  Database,
  FileInput,
  Folder,
  FolderPlus,
  GripVertical,
  Layers3,
  Package,
  PanelLeftClose,
  PanelLeftOpen,
  PanelRightClose,
  PanelRightOpen,
  RefreshCw,
  ScanLine,
  Server,
  SquareStack,
  TriangleAlert,
  Trash2,
  XCircle,
  X,
} from 'lucide-react'
import type { CSSProperties, DragEvent, PointerEvent, PropsWithChildren, ReactNode } from 'react'
import { useCallback, useEffect, useMemo, useState } from 'react'
import { NavLink } from 'react-router-dom'
import { useStudioState } from '../state/StudioState.tsx'

interface StudioShellProps extends PropsWithChildren {
  title: string
  subtitle: string
  activeRoomId?: string
  inspector?: ReactNode
}

const pipeline = [
  { path: '/import', label: 'Import Scan', icon: FileInput },
  { path: '/workspace', label: 'Workspace', icon: ScanLine },
  { path: '/review', label: 'Review BIM', icon: TriangleAlert },
  { path: '/mapping', label: 'Mapping', icon: SquareStack },
  { path: '/export', label: 'Export', icon: Package },
  { path: '/bridge', label: 'Revit Bridge', icon: Box },
]

const panelLimits = {
  left: { defaultWidth: 272, min: 196, max: 420, collapsed: 44 },
  right: { defaultWidth: 306, min: 220, max: 460, collapsed: 44 },
}

const minimumMainWidth = 360
const panelResizeGap = 16

function clampPanelWidth(value: number, side: 'left' | 'right') {
  const { min, max } = panelLimits[side]
  return Math.min(Math.max(value, min), max)
}

function getResponsivePanelMax(viewportWidth: number, side: 'left' | 'right') {
  const ratio = side === 'left' ? 0.28 : 0.24
  return Math.min(panelLimits[side].max, Math.max(panelLimits[side].min, Math.floor(viewportWidth * ratio)))
}

function clampPanelsToViewport(leftWidth: number, rightWidth: number, viewportWidth: number) {
  let nextLeft = Math.min(Math.max(leftWidth, panelLimits.left.min), getResponsivePanelMax(viewportWidth, 'left'))
  let nextRight = Math.min(Math.max(rightWidth, panelLimits.right.min), getResponsivePanelMax(viewportWidth, 'right'))
  const totalSideWidth = nextLeft + nextRight
  const availableSideWidth = Math.max(
    panelLimits.left.min + panelLimits.right.min,
    viewportWidth - minimumMainWidth - panelResizeGap,
  )

  if (totalSideWidth > availableSideWidth) {
    const scale = availableSideWidth / totalSideWidth
    nextLeft = Math.max(panelLimits.left.min, Math.floor(nextLeft * scale))
    nextRight = Math.max(panelLimits.right.min, Math.floor(nextRight * scale))
  }

  return { leftWidth: nextLeft, rightWidth: nextRight }
}

function getStoredPanelWidth(key: string, side: 'left' | 'right') {
  if (typeof window === 'undefined') {
    return panelLimits[side].defaultWidth
  }

  const stored = Number(window.localStorage.getItem(key))
  return Number.isFinite(stored) ? clampPanelWidth(stored, side) : panelLimits[side].defaultWidth
}

function RoomList({ activeRoomId }: { activeRoomId?: string }) {
  const {
    folders,
    rooms,
    addFolder,
    deleteRoom,
    finalizeFolderName,
    moveRoomToFolder,
    renameFolder,
    toggleFolder,
  } = useStudioState()
  const [dropTargetFolderId, setDropTargetFolderId] = useState<string | null>(null)

  const dragRoom = (roomId: string) => (event: DragEvent<HTMLElement>) => {
    event.dataTransfer.effectAllowed = 'move'
    event.dataTransfer.setData('application/x-scan-room-id', roomId)
  }

  const allowFolderDrop = (folderId: string) => (event: DragEvent<HTMLElement>) => {
    event.preventDefault()
    event.dataTransfer.dropEffect = 'move'
    setDropTargetFolderId(folderId)
  }

  const dropRoomIntoFolder = (folderId: string) => (event: DragEvent<HTMLElement>) => {
    event.preventDefault()
    const roomId = event.dataTransfer.getData('application/x-scan-room-id')
    if (roomId) {
      moveRoomToFolder(roomId, folderId)
    }
    setDropTargetFolderId(null)
  }

  return (
    <section className="room-section">
      <header>
        <span>ROOMS / SCANS</span>
        <button type="button" title="Add folder" onClick={addFolder}>
          <FolderPlus size={14} />
        </button>
      </header>
      <div className="room-tree">
        {folders.map((folder) => {
          const folderRooms = rooms.filter((room) => room.folderId === folder.id)
          return (
            <section
              className={dropTargetFolderId === folder.id ? 'scan-folder drop-target' : 'scan-folder'}
              key={folder.id}
              onDragEnter={allowFolderDrop(folder.id)}
              onDragOver={allowFolderDrop(folder.id)}
              onDragLeave={() => setDropTargetFolderId(null)}
              onDrop={dropRoomIntoFolder(folder.id)}
            >
              <div className="scan-folder-row">
                <button type="button" title="Expand folder" onClick={() => toggleFolder(folder.id)}>
                  {folder.expanded ? <ChevronDown size={13} /> : <ChevronRight size={13} />}
                </button>
                <Folder size={13} />
                <input
                  aria-label={`Rename ${folder.name}`}
                  value={folder.name}
                  onChange={(event) => renameFolder(folder.id, event.target.value)}
                  onBlur={() => finalizeFolderName(folder.id)}
                  onKeyDown={(event) => {
                    if (event.key === 'Enter') {
                      event.currentTarget.blur()
                    }
                  }}
                />
                <small>{folderRooms.length}</small>
              </div>
              {folder.expanded && (
                <div className="scan-folder-contents">
                  {folderRooms.map((room) => (
                    <article
                      className={activeRoomId === room.id ? 'room active' : 'room'}
                      draggable
                      key={room.id}
                      onDragStart={dragRoom(room.id)}
                      onDragEnd={() => setDropTargetFolderId(null)}
                    >
                      <div className="room-row">
                        <NavLink className="room-link" to={`/viewer/raw/${room.id}`}>
                          <span className={`status-dot ${room.status}`} />
                          <strong>{room.name}</strong>
                          <small>{room.status}</small>
                        </NavLink>
                        <button
                          type="button"
                          className="room-delete"
                          title={`Delete ${room.name}`}
                          aria-label={`Delete ${room.name}`}
                          onClick={() => deleteRoom(room.id)}
                        >
                          <Trash2 size={13} />
                        </button>
                      </div>
                      {(room.status === 'processed' || room.status === 'review') && (
                        <div className="room-artifacts">
                          <NavLink to={`/viewer/segmented/${room.id}`}>
                            <Layers3 size={12} /> Segmented Elements
                          </NavLink>
                          <NavLink to={`/viewer/classified/${room.id}`}>
                            <Database size={12} /> Classified Elements
                          </NavLink>
                        </div>
                      )}
                    </article>
                  ))}
                </div>
              )}
            </section>
          )
        })}
      </div>
    </section>
  )
}

export function StudioShell({
  title,
  subtitle,
  activeRoomId,
  inspector,
  children,
}: StudioShellProps) {
  const { activity, backendStatus, backendEndpoint, aiPlannerStatus, checkBackendStatus, pipelineJobs } =
    useStudioState()
  const [leftWidth, setLeftWidth] = useState(() => getStoredPanelWidth('studio.leftPanelWidth', 'left'))
  const [rightWidth, setRightWidth] = useState(() => getStoredPanelWidth('studio.rightPanelWidth', 'right'))
  const [leftCollapsed, setLeftCollapsed] = useState(false)
  const [rightCollapsed, setRightCollapsed] = useState(false)
  const [backendPopoverOpen, setBackendPopoverOpen] = useState(false)
  const [selectedActivityId, setSelectedActivityId] = useState<number | null>(null)
  const activeJobCount = Object.values(pipelineJobs).filter((job) => job.status === 'running').length
  const failedJobCount = Object.values(pipelineJobs).filter((job) => job.status === 'review').length
  const selectedActivity = activity.find((entry) => entry.id === selectedActivityId)
  const backendLabel =
    backendStatus === 'connected'
      ? 'BACKEND CONNECTED'
      : backendStatus === 'checking'
        ? 'CHECKING BACKEND'
      : 'LOCAL PREVIEW'
  const shellStyle = useMemo(
    () =>
      ({
        '--left-panel-width': `${leftCollapsed ? panelLimits.left.collapsed : leftWidth}px`,
        '--right-panel-width': `${rightCollapsed ? panelLimits.right.collapsed : rightWidth}px`,
      }) as CSSProperties,
    [leftCollapsed, leftWidth, rightCollapsed, rightWidth],
  )

  const syncPanelsToViewport = useCallback(() => {
    if (typeof window === 'undefined') {
      return
    }

    const viewportWidth = window.innerWidth
    const next = clampPanelsToViewport(leftWidth, rightWidth, viewportWidth)

    if (next.leftWidth !== leftWidth) {
      setLeftCollapsed(false)
      setLeftWidth(next.leftWidth)
      window.localStorage.setItem('studio.leftPanelWidth', String(next.leftWidth))
    }

    if (next.rightWidth !== rightWidth) {
      setRightCollapsed(false)
      setRightWidth(next.rightWidth)
      window.localStorage.setItem('studio.rightPanelWidth', String(next.rightWidth))
    }
  }, [leftWidth, rightWidth])

  useEffect(() => {
    const handleResize = () => syncPanelsToViewport()
    handleResize()
    window.addEventListener('resize', handleResize)
    return () => window.removeEventListener('resize', handleResize)
  }, [syncPanelsToViewport])

  const backendIcon =
    backendStatus === 'connected' ? (
      <CheckCircle2 size={14} />
    ) : backendStatus === 'checking' ? (
      <RefreshCw size={14} />
    ) : (
      <AlertTriangle size={14} />
    )

  const startResize = useCallback(
    (side: 'left' | 'right', event: PointerEvent<HTMLButtonElement>) => {
      event.preventDefault()
      const startX = event.clientX
      const startWidth = side === 'left' ? leftWidth : rightWidth

      document.body.classList.add('panel-resizing')

      const handlePointerMove = (moveEvent: globalThis.PointerEvent) => {
        const delta = moveEvent.clientX - startX
        const nextWidth = side === 'left' ? startWidth + delta : startWidth - delta
        const clampedWidth = clampPanelWidth(nextWidth, side)

        if (side === 'left') {
          setLeftCollapsed(false)
          setLeftWidth(clampedWidth)
          window.localStorage.setItem('studio.leftPanelWidth', String(clampedWidth))
        } else {
          setRightCollapsed(false)
          setRightWidth(clampedWidth)
          window.localStorage.setItem('studio.rightPanelWidth', String(clampedWidth))
        }
      }

      const handlePointerUp = () => {
        document.body.classList.remove('panel-resizing')
        window.removeEventListener('pointermove', handlePointerMove)
        window.removeEventListener('pointerup', handlePointerUp)
      }

      window.addEventListener('pointermove', handlePointerMove)
      window.addEventListener('pointerup', handlePointerUp, { once: true })
    },
    [leftWidth, rightWidth],
  )

  return (
    <div className="studio-app" style={shellStyle}>
      <header className="top-bar">
        <div className="brand">
          <ScanLine size={18} />
          <strong>SCAN-TO-BIM</strong>
          <span>STUDIO</span>
        </div>
        <div className="project-title">
          <strong>{title}</strong>
          <span>{subtitle}</span>
        </div>
        <nav className="top-actions">
          <span className="local-chip" title={backendEndpoint}>{backendLabel}</span>
          <div className="backend-status-control">
            <button
              className={`backend-status-button ${backendStatus}`}
              type="button"
              title="Check backend status"
              aria-expanded={backendPopoverOpen}
              onClick={() => {
                setBackendPopoverOpen((open) => !open)
                checkBackendStatus()
              }}
            >
              {backendIcon}
              <span>Check backend status</span>
            </button>
            {backendPopoverOpen && (
              <section className="backend-status-popover" aria-label="Backend status">
                <header>
                  <div>
                    <p className="panel-label">SYSTEM STATUS</p>
                    <strong>{backendLabel}</strong>
                  </div>
                  <button type="button" title="Refresh backend status" onClick={checkBackendStatus}>
                    <RefreshCw size={13} />
                  </button>
                </header>
                <div className="backend-status-row success">
                  <CheckCircle2 size={14} />
                  <span>Studio UI</span>
                  <strong>RUNNING</strong>
                </div>
                <div className={`backend-status-row ${backendStatus === 'connected' ? 'success' : backendStatus === 'checking' ? 'warning' : 'offline'}`}>
                  {backendStatus === 'connected' ? <CheckCircle2 size={14} /> : backendStatus === 'checking' ? <RefreshCw size={14} /> : <XCircle size={14} />}
                  <span>Pipeline API</span>
                  <strong>{backendStatus === 'connected' ? 'RUNNING' : backendStatus === 'checking' ? 'CHECKING' : 'NOT RUNNING'}</strong>
                </div>
                <div className="backend-status-row info">
                  <Server size={14} />
                  <span>Endpoint</span>
                  <strong title={backendEndpoint}>{backendEndpoint}</strong>
                </div>
                <div className={`backend-status-row ${activeJobCount > 0 ? 'warning' : 'info'}`}>
                  <RefreshCw size={14} />
                  <span>Active jobs</span>
                  <strong>{activeJobCount}</strong>
                </div>
                <div className={`backend-status-row ${failedJobCount > 0 ? 'warning' : 'success'}`}>
                  <AlertTriangle size={14} />
                  <span>Review / failed jobs</span>
                  <strong>{failedJobCount}</strong>
                </div>
                <div className={`backend-status-row ${aiPlannerStatus === 'ready' ? 'success' : 'warning'}`}>
                  {aiPlannerStatus === 'ready' ? <CheckCircle2 size={14} /> : <AlertTriangle size={14} />}
                  <span>AI planner</span>
                  <strong>{aiPlannerStatus === 'ready' ? 'READY' : 'FALLBACK'}</strong>
                </div>
                <p className="backend-status-note">
                  The UI can preview local XYZ data without the API. If AI is unavailable, processing can still use
                  deterministic review-only fallback artifacts.
                </p>
              </section>
            )}
          </div>
        </nav>
      </header>
      <div className="studio-grid">
        <aside className={leftCollapsed ? 'left-panel panel-collapsed' : 'left-panel'}>
          <div className="panel-control-row">
            <p className="panel-label">PROJECT PIPELINE</p>
            <button
              className="panel-toggle"
              type="button"
              title={leftCollapsed ? 'Expand left panel' : 'Collapse left panel'}
              onClick={() => setLeftCollapsed((collapsed) => !collapsed)}
            >
              {leftCollapsed ? <PanelLeftOpen size={15} /> : <PanelLeftClose size={15} />}
            </button>
          </div>
          <div className="panel-scroll-body">
            <nav className="pipeline-nav">
              {pipeline.map(({ path, label, icon: Icon }) => (
                <NavLink key={path} to={path}>
                  <Icon size={15} />
                  {label}
                </NavLink>
              ))}
            </nav>
            <RoomList activeRoomId={activeRoomId} />
          </div>
        </aside>
        <button
          className="resize-handle resize-handle-left"
          type="button"
          title="Resize left panel"
          aria-label="Resize left panel"
          onPointerDown={(event) => startResize('left', event)}
        >
          <GripVertical size={12} />
        </button>
        <main className="screen-content">{children}</main>
        <button
          className="resize-handle resize-handle-right"
          type="button"
          title="Resize inspector panel"
          aria-label="Resize inspector panel"
          onPointerDown={(event) => startResize('right', event)}
        >
          <GripVertical size={12} />
        </button>
        <aside className={rightCollapsed ? 'right-panel panel-collapsed' : 'right-panel'}>
          <button
            className="panel-toggle right-panel-toggle"
            type="button"
            title={rightCollapsed ? 'Expand inspector panel' : 'Collapse inspector panel'}
            onClick={() => setRightCollapsed((collapsed) => !collapsed)}
          >
            {rightCollapsed ? <PanelRightOpen size={15} /> : <PanelRightClose size={15} />}
          </button>
          <div className="panel-scroll-body">
            {inspector ?? (
              <div className="inspector-empty">
                <p className="panel-label">INSPECTOR</p>
                <span>Select a scan or artifact.</span>
              </div>
            )}
          </div>
        </aside>
      </div>
      <section className="activity-drawer" aria-label="Activity log">
        <header>
          <span>ACTIVITY / ISSUES</span>
          <small>DEMO STATE ONLY</small>
        </header>
        <div className="activity-items">
          {activity.map((entry) => (
            <button
              className={entry.level}
              key={entry.id}
              type="button"
              onClick={() => setSelectedActivityId(entry.id)}
            >
              <span />
              {entry.message}
            </button>
          ))}
        </div>
        {selectedActivity && (
          <section className="activity-popover" aria-label="Activity details">
            <header>
              <div>
                <p className="panel-label">ACTIVITY DETAIL</p>
                <strong>{selectedActivity.level.toUpperCase()}</strong>
              </div>
              <button type="button" title="Close activity detail" onClick={() => setSelectedActivityId(null)}>
                <X size={13} />
              </button>
            </header>
            <p>{selectedActivity.message}</p>
            <dl>
              <div>
                <dt>Source</dt>
                <dd>Studio runtime</dd>
              </div>
              <div>
                <dt>Time</dt>
                <dd>{selectedActivity.createdAt}</dd>
              </div>
            </dl>
          </section>
        )}
      </section>
      <footer className="status-bar">
        <span>XYZ VIEWER READY</span>
        <span>{backendStatus === 'connected' ? `API: ${backendEndpoint}` : 'BACKEND FALLBACK MODE'}</span>
        <span>COORDINATES: LOCAL SURVEY ORIGIN</span>
      </footer>
    </div>
  )
}
