import {
  Box,
  Database,
  FileInput,
  Layers3,
  Package,
  ScanLine,
  Settings2,
  SquareStack,
  TriangleAlert,
} from 'lucide-react'
import type { PropsWithChildren, ReactNode } from 'react'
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

function RoomList({ activeRoomId }: { activeRoomId?: string }) {
  const { rooms } = useStudioState()
  return (
    <section className="room-section">
      <header>
        <span>ROOMS / SCANS</span>
        <button type="button" title="Room management is a future API capability">+</button>
      </header>
      <div className="room-tree">
        {rooms.map((room) => (
          <article className={activeRoomId === room.id ? 'room active' : 'room'} key={room.id}>
            <NavLink to={`/viewer/raw/${room.id}`}>
              <span className={`status-dot ${room.status}`} />
              <strong>{room.name}</strong>
              <small>{room.status}</small>
            </NavLink>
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
  const { activity, backendStatus, backendEndpoint } = useStudioState()
  const backendLabel =
    backendStatus === 'connected'
      ? 'BACKEND CONNECTED'
      : backendStatus === 'checking'
        ? 'CHECKING BACKEND'
        : 'LOCAL PREVIEW'

  return (
    <div className="studio-app">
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
          <button type="button" title="Project settings">
            <Settings2 size={15} />
          </button>
        </nav>
      </header>
      <div className="studio-grid">
        <aside className="left-panel">
          <p className="panel-label">PROJECT PIPELINE</p>
          <nav className="pipeline-nav">
            {pipeline.map(({ path, label, icon: Icon }) => (
              <NavLink key={path} to={path}>
                <Icon size={15} />
                {label}
              </NavLink>
            ))}
          </nav>
          <RoomList activeRoomId={activeRoomId} />
        </aside>
        <main className="screen-content">{children}</main>
        <aside className="right-panel">
          {inspector ?? (
            <div className="inspector-empty">
              <p className="panel-label">INSPECTOR</p>
              <span>Select a scan or artifact.</span>
            </div>
          )}
        </aside>
      </div>
      <section className="activity-drawer" aria-label="Activity log">
        <header>
          <span>ACTIVITY / ISSUES</span>
          <small>DEMO STATE ONLY</small>
        </header>
        <div className="activity-items">
          {activity.map((entry) => (
            <div className={entry.level} key={entry.id}>
              <span />
              {entry.message}
            </div>
          ))}
        </div>
      </section>
      <footer className="status-bar">
        <span>XYZ VIEWER READY</span>
        <span>{backendStatus === 'connected' ? `API: ${backendEndpoint}` : 'BACKEND FALLBACK MODE'}</span>
        <span>COORDINATES: LOCAL SURVEY ORIGIN</span>
      </footer>
    </div>
  )
}
