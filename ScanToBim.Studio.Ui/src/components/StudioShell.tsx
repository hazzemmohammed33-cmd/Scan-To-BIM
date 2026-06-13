import { AlertCircle, Check, ChevronDown, ChevronRight, Database, FileInput, Folder, FolderPlus, GripVertical, HelpCircle, Layers3, PanelLeftClose, PanelLeftOpen, PanelRightClose, PanelRightOpen, RefreshCcw, ScanLine, TriangleAlert, Trash2, X } from 'lucide-react'
import { useTour } from '@reactour/tour'
import type { CSSProperties, DragEvent, PointerEvent, PropsWithChildren, ReactNode } from 'react'
import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { NavLink, useLocation } from 'react-router-dom'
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
    deleteFolder,
    duplicateFolder,
    finalizeFolderName,
    moveRoomToFolder,
    renameFolder,
    toggleFolder,
  } = useStudioState()
  const [dropTargetFolderId, setDropTargetFolderId] = useState<string | null>(null)
  const [folderContextMenu, setFolderContextMenu] = useState<{
    folderId: string
    x: number
    y: number
  } | null>(null)
  const [showDeleteConfirm, setShowDeleteConfirm] = useState<string | null>(null)
  const contextMenuRef = useRef<HTMLDivElement>(null)

  // Close context menu when clicking outside
  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (contextMenuRef.current && !contextMenuRef.current.contains(event.target as Node)) {
        setFolderContextMenu(null)
      }
    }
    if (folderContextMenu) {
      document.addEventListener('mousedown', handleClickOutside)
    }
    return () => document.removeEventListener('mousedown', handleClickOutside)
  }, [folderContextMenu])

  // Close context menu on escape key
  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setFolderContextMenu(null)
      }
    }
    if (folderContextMenu) {
      document.addEventListener('keydown', handleKeyDown)
    }
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [folderContextMenu])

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
        <button type="button" title="Add folder" onClick={addFolder} data-tour="add-folder">
          <FolderPlus size={16} />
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
              <div
                className="scan-folder-row"
                onContextMenu={(event) => {
                  event.preventDefault()
                  setFolderContextMenu({
                    folderId: folder.id,
                    x: event.clientX,
                    y: event.clientY,
                  })
                }}
              >
                <button type="button" title="Expand folder" onClick={() => toggleFolder(folder.id)}>
                  {folder.expanded ? <ChevronDown size={15} /> : <ChevronRight size={15} />}
                </button>
                <Folder size={15} />
                <input
                  aria-label={`Rename ${folder.name}`}
                  data-tour="folder-name"
                  value={folder.name}
                  onChange={(event) => renameFolder(folder.id, event.target.value)}
                  onBlur={() => finalizeFolderName(folder.id)}
                  onKeyDown={(event) => {
                    if (event.key === 'Enter') {
                      event.currentTarget.blur()
                    }
                  }}
                  onContextMenu={(event) => {
                    // Allow context menu on input for rename, but prevent folder context menu
                    event.stopPropagation()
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
                        <NavLink className="room-link" to={`/workspace/${room.id}`}>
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
                          <Trash2 size={15} />
                        </button>
                      </div>
{(room.status === 'processed' || room.status === 'review') && (
                        <div className="room-artifacts">
                          <NavLink to={`/viewer/segmented/${room.id}`}>
                            <Layers3 size={14} /> Segmented Elements
                          </NavLink>
                          <NavLink to={`/viewer/classified/${room.id}`}>
                            <Database size={14} /> Classified Elements
                          </NavLink>
                          <NavLink to={`/review/${room.id}`}>
                            <TriangleAlert size={14} /> Review BIM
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
        {folderContextMenu && (
          <div
            ref={contextMenuRef}
            className="folder-context-menu"
            style={{
              position: 'fixed',
              top: folderContextMenu.y,
              left: folderContextMenu.x,
              zIndex: 1100,
            }}
          >
            <button
              type="button"
              onClick={() => {
                const folder = folders.find((f) => f.id === folderContextMenu.folderId)
                if (folder) {
                  renameFolder(folderContextMenu.folderId, folder.name)
                  // Focus the input for inline rename
                  const input = document.querySelector(`input[aria-label="Rename ${folder.name}"]`) as HTMLInputElement
                  if (input) {
                    input.focus()
                  }
                }
                setFolderContextMenu(null)
              }}
            >
              Rename Folder
            </button>
            <button
              type="button"
              onClick={() => {
                setShowDeleteConfirm(folderContextMenu.folderId)
                setFolderContextMenu(null)
              }}
            >
              Delete Folder
            </button>
            <button
              type="button"
              onClick={() => {
                duplicateFolder(folderContextMenu.folderId)
                setFolderContextMenu(null)
              }}
            >
              Duplicate Folder
            </button>
          </div>
        )}
        {showDeleteConfirm && (
          <div className="folder-delete-confirm" role="dialog" aria-label="Confirm folder deletion">
            <div className="confirm-dialog-content">
              <p className="confirm-message">Delete folder and its contents?</p>
              <div className="confirm-actions">
                <button type="button" onClick={() => setShowDeleteConfirm(null)}>
                  Cancel
                </button>
                <button
                  type="button"
                  className="danger"
                  onClick={() => {
                    deleteFolder(showDeleteConfirm)
                    setShowDeleteConfirm(null)
                  }}
                >
                  Delete
                </button>
              </div>
            </div>
          </div>
        )}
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
  const { activity, backendStatus, backendEndpoint, pipelineJobs, checkBackendStatus } =
    useStudioState()
  const { setCurrentStep, setIsOpen } = useTour()
  const location = useLocation()
  const [leftWidth, setLeftWidth] = useState(() => getStoredPanelWidth('studio.leftPanelWidth', 'left'))
  const [rightWidth, setRightWidth] = useState(() => getStoredPanelWidth('studio.rightPanelWidth', 'right'))
  const [leftCollapsed, setLeftCollapsed] = useState(false)
  const [rightCollapsed, setRightCollapsed] = useState(false)
  const [selectedActivityId, setSelectedActivityId] = useState<number | null>(null)
  const [serviceStatus, setServiceStatus] = useState<Record<string, { status: string; endpoint?: string; model?: string }>>({})
  const [showStatusDropdown, setShowStatusDropdown] = useState(false)
  const statusDropdownRef = useRef<HTMLDivElement>(null)
  const selectedActivity = activity.find((entry) => entry.id === selectedActivityId)
  const activeJobCount = Object.values(pipelineJobs).filter((job) => job.status === 'running').length
  const reviewJobCount = Object.values(pipelineJobs).filter((job) => job.status === 'review').length
  const pipelineApiStatus = serviceStatus.api?.status ?? (backendStatus === 'checking' ? 'checking' : backendStatus === 'connected' ? 'ok' : 'offline')
  const pipelineApiRunning = pipelineApiStatus === 'ok'
  const backendSummary =
    backendStatus === 'connected'
      ? 'BACKEND CONNECTED'
      : backendStatus === 'checking'
        ? 'BACKEND CHECKING'
        : 'BACKEND OFFLINE'
  const backendStateLabel =
    backendStatus === 'connected'
      ? 'RUNNING'
      : backendStatus === 'checking'
        ? 'CHECKING'
        : 'OFFLINE'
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

const checkAllServices = useCallback(async () => {
    const results: Record<string, { status: string; endpoint?: string; model?: string }> = {}
    
    // Check all services via the API health endpoint
    try {
      const response = await fetch(`${backendEndpoint}/health/services`)
      if (response.ok) {
        const data = await response.json() as Record<string, { status: string; endpoint?: string; model?: string }>
        Object.entries(data).forEach(([key, value]) => {
          results[key] = value
        })
      } else {
        results['all'] = { status: 'error', endpoint: backendEndpoint }
      }
    } catch {
      results['api'] = { status: 'unreachable', endpoint: backendEndpoint }
      results['sidecar'] = { status: 'unreachable', endpoint: 'http://127.0.0.1:8765' }
      results['ollama'] = { status: 'unreachable', endpoint: 'http://127.0.0.1:11434' }
    }
    
    setServiceStatus(results)
  }, [backendEndpoint])

  const handleRetry = useCallback(() => {
    checkBackendStatus()
    void checkAllServices()
  }, [checkBackendStatus, checkAllServices])

  useEffect(() => {
    const handleResize = () => syncPanelsToViewport()
    handleResize()
    window.addEventListener('resize', handleResize)
    return () => window.removeEventListener('resize', handleResize)
  }, [syncPanelsToViewport])

  // Close dropdown when clicking outside
  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (statusDropdownRef.current && !statusDropdownRef.current.contains(event.target as Node)) {
        setShowStatusDropdown(false)
      }
    }
    if (showStatusDropdown) {
      document.addEventListener('mousedown', handleClickOutside)
    }
    return () => document.removeEventListener('mousedown', handleClickOutside)
  }, [showStatusDropdown])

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
          <ScanLine size={28} />
          <strong>SCAN-TO-BIM</strong>
          <span>STUDIO</span>
        </div>
        <div className="project-title">
          <strong>{title}</strong>
          <span>{subtitle}</span>
        </div>
        <div className="header-actions">
          <div className="backend-status-badge">
            {backendStatus === 'connected' ? (
              <span className="backend-status-label connected">BACKEND CONNECTED</span>
            ) : backendStatus === 'checking' ? (
              <span className="backend-status-label checking">
                <RefreshCcw size={12} className="spin" />
                BACKEND CHECKING
              </span>
            ) : (
              <button
                type="button"
                className="backend-status-label offline"
                title="Click to retry backend connection"
                onClick={handleRetry}
              >
                <RefreshCcw size={12} />
                BACKEND OFFLINE
              </button>
            )}
          </div>
          <button
            type="button"
            className="secondary-action"
            title="Open walkthrough"
            onClick={() => {
              setCurrentStep(0)
              setIsOpen(true)
            }}
          >
            <HelpCircle size={16} />
            <span>Walkthrough</span>
          </button>
          <div className="service-status-dropdown" ref={statusDropdownRef}>
            <button
              type="button"
              className="secondary-action"
              title="Check backend status"
              aria-haspopup="menu"
              aria-expanded={showStatusDropdown}
              onClick={() => {
                setShowStatusDropdown((isOpen) => {
                  if (!isOpen) {
                    void checkAllServices()
                  }
                  return !isOpen
                })
              }}
            >
              <RefreshCcw size={16} />
              <span>Check Backend</span>
              <ChevronDown size={14} />
            </button>
            {showStatusDropdown && (
              <div className="status-dropdown-menu" role="menu" aria-label="System status">
                <div className="status-header">
                  <span>SYSTEM STATUS</span>
                  <button
                    type="button"
                    className="status-refresh"
                    title="Refresh"
                    onClick={() => void checkAllServices()}
                  >
                    <RefreshCcw size={14} />
                  </button>
                </div>
                <strong className={`status-summary ${backendStatus}`}>{backendSummary}</strong>
                <div className="status-row">
                  {backendStatus === 'connected' ? (
                    <Check size={16} color="var(--success)" />
                  ) : backendStatus === 'checking' ? (
                    <RefreshCcw size={16} color="var(--warning)" />
                  ) : (
                    <AlertCircle size={16} color="var(--danger)" />
                  )}
                  <span>Studio backend</span>
                  <strong className={backendStatus === 'offline' ? 'status-value-warning' : undefined}>
                    {backendStateLabel}
                  </strong>
                </div>
                <div className="status-row">
                  <Check size={16} color="var(--success)" />
                  <span>Studio UI</span>
                  <strong>RUNNING</strong>
                </div>
                <div className="status-row">
                  {pipelineApiRunning ? (
                    <Check size={16} color="var(--success)" />
                  ) : (
                    <AlertCircle size={16} color="var(--danger)" />
                  )}
                  <span>Pipeline API</span>
                  <strong className={pipelineApiRunning ? undefined : 'status-value-warning'}>
                    {pipelineApiRunning ? 'RUNNING' : pipelineApiStatus.toUpperCase()}
                  </strong>
                </div>
                <div className="status-row">
                  <Database size={16} color="var(--outline)" />
                  <span>Endpoint</span>
                  <strong title={backendEndpoint}>{backendEndpoint}</strong>
                </div>
                <div className="status-row">
                  <RefreshCcw size={16} color="var(--outline)" />
                  <span>Active jobs</span>
                  <strong>{activeJobCount}</strong>
                </div>
                <div className="status-row">
                  <TriangleAlert size={16} color={reviewJobCount > 0 ? 'var(--warning)' : 'var(--success)'} />
                  <span>Review / failed jobs</span>
                  <strong className={reviewJobCount > 0 ? 'status-value-warning' : undefined}>{reviewJobCount}</strong>
                </div>
                {backendStatus === 'offline' && (
                  <button
                    type="button"
                    className="status-retry-btn"
                    onClick={handleRetry}
                  >
                    <RefreshCcw size={14} />
                    Retry Connection
                  </button>
                )}
                <p className="status-note">
                  The UI can preview local XYZ data without the API, but processing requires the Pipeline API.
                </p>
              </div>
            )}
          </div>
        </div>
      </header>
      <div className="studio-grid">
        <aside className={leftCollapsed ? 'left-panel panel-collapsed' : 'left-panel'}>
          <div className="panel-control-row">
            <button
              className="panel-toggle"
              type="button"
              title={leftCollapsed ? 'Expand left panel' : 'Collapse left panel'}
              onClick={() => setLeftCollapsed((collapsed) => !collapsed)}
            >
              {leftCollapsed ? <PanelLeftOpen size={18} /> : <PanelLeftClose size={18} />}
            </button>
          </div>
          <div className="panel-scroll-body">
<nav className="pipeline-nav">
                {pipeline.map(({ path, label, icon: Icon }) => {
                  const isWorkspaceActive = 
                    (path === '/workspace' && (location.pathname === '/workspace' || location.pathname.startsWith('/viewer'))) ||
                    (path === '/review' && location.pathname.startsWith('/review'))
                  return (
                    <NavLink
                      key={path}
                      to={path}
                      className={isWorkspaceActive ? 'selected' : ''}
                      data-tour={
                        path === '/import'
                          ? 'input-tab'
                          : path === '/workspace'
                            ? 'workspace-tab'
                            : 'review-tab'
                      }
                    >
                      <Icon size={17} />
                      {label}
                    </NavLink>
                  )
                })}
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
          <GripVertical size={14} />
        </button>
        <main className="screen-content">{children}</main>
        <button
          className="resize-handle resize-handle-right"
          type="button"
          title="Resize inspector panel"
          aria-label="Resize inspector panel"
          onPointerDown={(event) => startResize('right', event)}
        >
          <GripVertical size={14} />
        </button>
        <aside className={rightCollapsed ? 'right-panel panel-collapsed' : 'right-panel'}>
          <button
            className="panel-toggle right-panel-toggle"
            type="button"
            title={rightCollapsed ? 'Expand inspector panel' : 'Collapse inspector panel'}
            onClick={() => setRightCollapsed((collapsed) => !collapsed)}
          >
            {rightCollapsed ? <PanelRightOpen size={18} /> : <PanelRightClose size={18} />}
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
                <X size={15} />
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
    </div>
  )
}
