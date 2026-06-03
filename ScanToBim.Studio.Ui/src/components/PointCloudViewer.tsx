import { Canvas, extend, type ThreeElement, useFrame, useThree } from '@react-three/fiber'
import { Eye, EyeOff, Focus, Minus, Plus } from 'lucide-react'
import { useEffect, useMemo, useRef, useState, type CSSProperties, type MouseEvent, type PointerEvent } from 'react'
import * as THREE from 'three'
import { OrbitControls } from 'three/addons/controls/OrbitControls.js'
import type { ViewerMode, XyzPointCloud } from '../domain/models.ts'

extend({ OrbitControls })

declare module '@react-three/fiber' {
  interface ThreeElements {
    orbitControls: ThreeElement<typeof OrbitControls>
  }
}

interface PointCloudViewerProps {
  cloud: XyzPointCloud | null
  mode: ViewerMode
  loading?: boolean
}

const homeOrientation = { yaw: 42, pitch: 24 }
const snapOrientations = {
  home: homeOrientation,
  top: { yaw: 42, pitch: 82 },
  front: { yaw: 0, pitch: 10 },
  right: { yaw: 90, pitch: 10 },
  back: { yaw: 180, pitch: 10 },
} satisfies Record<string, GizmoOrientation>

interface GizmoOrientation {
  yaw: number
  pitch: number
}

function clamp(value: number, min: number, max: number) {
  return Math.min(Math.max(value, min), max)
}

function viewDirectionFromOrientation({ yaw, pitch }: GizmoOrientation): [number, number, number] {
  const yawRadians = THREE.MathUtils.degToRad(yaw)
  const pitchRadians = THREE.MathUtils.degToRad(pitch)
  const horizontal = Math.cos(pitchRadians)
  return [
    Math.sin(yawRadians) * horizontal,
    -Math.cos(yawRadians) * horizontal,
    Math.sin(pitchRadians),
  ]
}

function Scene({
  cloud,
  pointSize,
  visible,
  resetToken,
  viewDirection,
}: {
  cloud: XyzPointCloud
  pointSize: number
  visible: boolean
  resetToken: number
  viewDirection: [number, number, number]
}) {
  const { camera, gl, invalidate, size } = useThree()
  const controls = useRef<OrbitControls | null>(null)
  const geometry = useMemo(() => {
    const output = new THREE.BufferGeometry()
    const center = new THREE.Vector3(
      (cloud.bounds.min[0] + cloud.bounds.max[0]) / 2,
      (cloud.bounds.min[1] + cloud.bounds.max[1]) / 2,
      cloud.bounds.min[2],
    )
    const centered = cloud.positions.slice()
    for (let index = 0; index < centered.length; index += 3) {
      centered[index] -= center.x
      centered[index + 1] -= center.y
      centered[index + 2] -= center.z
    }
    output.setAttribute('position', new THREE.BufferAttribute(centered, 3))
    output.setAttribute('color', new THREE.BufferAttribute(cloud.colors, 3))
    output.computeBoundingSphere()
    return output
  }, [cloud])

  useEffect(() => () => geometry.dispose(), [geometry])

  // Three.js cameras and OrbitControls are mutable objects outside React state.
  /* eslint-disable react-hooks/immutability */
  useEffect(() => {
    const radius = Math.max(geometry.boundingSphere?.radius ?? 1, 1)
    const perspectiveCamera = camera as THREE.PerspectiveCamera
    const verticalFov = THREE.MathUtils.degToRad(perspectiveCamera.fov)
    const horizontalFov = 2 * Math.atan(Math.tan(verticalFov / 2) * perspectiveCamera.aspect)
    const framingMargin = perspectiveCamera.aspect < 1 ? 0.92 : 0.86
    const fitDistance = (radius / Math.sin(Math.min(verticalFov, horizontalFov) / 2)) * framingMargin
    const target = geometry.boundingSphere?.center ?? new THREE.Vector3(0, 0, 0)
    const cameraDirection = new THREE.Vector3(...viewDirection).normalize()
    camera.up.set(0, 0, 1)
    camera.position.copy(target.clone().add(cameraDirection.multiplyScalar(fitDistance)))
    camera.near = Math.max(radius / 1000, 0.001)
    camera.far = Math.max(radius * 100, 1000)
    camera.updateProjectionMatrix()
    controls.current?.target.copy(target)
    controls.current?.update()
    invalidate()
  }, [camera, geometry, invalidate, resetToken, size.height, size.width, viewDirection])

  useEffect(() => {
    const instance = controls.current
    if (!instance) {
      return
    }
    const redraw = () => invalidate()
    instance.addEventListener('change', redraw)
    return () => instance.removeEventListener('change', redraw)
  }, [invalidate])

  useFrame(() => {
    controls.current?.update()
  })
  /* eslint-enable react-hooks/immutability */

  return (
    <>
      <gridHelper args={[20, 20, '#263535', '#1c2828']} rotation={[Math.PI / 2, 0, 0]} />
      <axesHelper args={[1.2]} />
      <points geometry={geometry} visible={visible}>
        <pointsMaterial
          vertexColors
          size={pointSize}
          sizeAttenuation={false}
        />
      </points>
      <orbitControls
        ref={controls}
        args={[camera, gl.domElement]}
        enableDamping
        dampingFactor={0.08}
      />
    </>
  )
}

function ViewGizmo({
  orientation,
  onOrientationChange,
}: {
  orientation: GizmoOrientation
  onOrientationChange: (orientation: GizmoOrientation) => void
}) {
  const dragStart = useRef<{ x: number; y: number; yaw: number; pitch: number } | null>(null)
  const wasDragging = useRef(false)

  const startDrag = (event: PointerEvent<HTMLDivElement>) => {
    event.preventDefault()
    event.currentTarget.setPointerCapture(event.pointerId)
    wasDragging.current = false
    dragStart.current = {
      x: event.clientX,
      y: event.clientY,
      yaw: orientation.yaw,
      pitch: orientation.pitch,
    }
  }

  const rotateDrag = (event: PointerEvent<HTMLDivElement>) => {
    const start = dragStart.current
    if (!start) {
      return
    }

    const deltaX = event.clientX - start.x
    const deltaY = event.clientY - start.y
    if (Math.hypot(deltaX, deltaY) > 5) {
      wasDragging.current = true
    }

    onOrientationChange({
      yaw: start.yaw + deltaX * 0.45,
      pitch: clamp(start.pitch - deltaY * 0.35, -65, 82),
    })
  }

  const finishDrag = (event: PointerEvent<HTMLDivElement>) => {
    if (dragStart.current) {
      event.currentTarget.releasePointerCapture(event.pointerId)
    }
    dragStart.current = null
    window.setTimeout(() => {
      wasDragging.current = false
    }, 0)
  }

  const snapTo = (nextOrientation: GizmoOrientation) => (event: MouseEvent<HTMLButtonElement>) => {
    if (wasDragging.current) {
      event.preventDefault()
      return
    }
    onOrientationChange(nextOrientation)
  }

  return (
    <div
      className="view-gizmo"
      role="group"
      aria-label="Viewport orientation control"
      style={
        {
          '--gizmo-yaw': `${orientation.yaw}deg`,
          '--gizmo-pitch': `${-orientation.pitch}deg`,
        } as CSSProperties
      }
    >
      <span className="gizmo-ring" />
      <div
        className="gizmo-cube-scene"
        onPointerDown={startDrag}
        onPointerMove={rotateDrag}
        onPointerUp={finishDrag}
        onPointerCancel={finishDrag}
      >
        <div className="gizmo-cube">
          <button type="button" className="gizmo-cube-face face-front" onClick={snapTo(snapOrientations.front)}>
            FRONT
          </button>
          <button type="button" className="gizmo-cube-face face-top" onClick={snapTo(snapOrientations.top)}>
            TOP
          </button>
          <button type="button" className="gizmo-cube-face face-right" onClick={snapTo(snapOrientations.right)}>
            RIGHT
          </button>
          <button type="button" className="gizmo-cube-face face-left" onClick={snapTo(snapOrientations.back)}>
            LEFT
          </button>
          <button type="button" className="gizmo-cube-face face-back" onClick={snapTo(snapOrientations.back)}>
            BACK
          </button>
          <span className="gizmo-cube-face face-bottom" />
        </div>
      </div>
      <button type="button" className="gizmo-home" title="Isometric view" onClick={snapTo(snapOrientations.home)}>
        HOME
      </button>
      <span className="gizmo-cardinal north">N</span>
      <span className="gizmo-cardinal east">E</span>
      <span className="gizmo-cardinal south">S</span>
      <span className="gizmo-cardinal west">W</span>
    </div>
  )
}

export function PointCloudViewer({ cloud, mode, loading = false }: PointCloudViewerProps) {
  const [pointSize, setPointSize] = useState(2)
  const [visible, setVisible] = useState(true)
  const [resetToken, setResetToken] = useState(0)
  const [orientation, setOrientation] = useState<GizmoOrientation>(homeOrientation)
  const viewDirection = useMemo(() => viewDirectionFromOrientation(orientation), [orientation])

  const updateOrientation = (nextOrientation: GizmoOrientation) => {
    setOrientation(nextOrientation)
    setResetToken((value) => value + 1)
  }

  return (
    <section className="viewer" aria-label={`${mode} point cloud viewer`}>
      <header className="viewer-toolbar">
        <div className="segmented-switch" role="presentation">
          <span className={mode === 'raw' ? 'active' : ''}>RAW</span>
          <span className={mode === 'segmented' ? 'active' : ''}>SEGMENTED</span>
          <span className={mode === 'classified' ? 'active' : ''}>CLASSIFIED</span>
        </div>
        <div className="viewer-actions">
          <label title="Point size">
            <Minus size={13} />
            <input
              aria-label="Point size"
              type="range"
              min="1"
              max="6"
              step="1"
              value={pointSize}
              onChange={(event) => setPointSize(Number(event.target.value))}
            />
            <Plus size={13} />
          </label>
          <button type="button" title="Toggle points layer" onClick={() => setVisible((value) => !value)}>
            {visible ? <Eye size={15} /> : <EyeOff size={15} />}
          </button>
          <button
            type="button"
            title="Reset view"
            onClick={() => {
              updateOrientation(homeOrientation)
            }}
          >
            <Focus size={15} />
          </button>
        </div>
      </header>
      <div className="viewer-stage">
        {cloud && (
          <Canvas
            camera={{ fov: 42, position: [6, -6, 5], near: 0.01, far: 10000 }}
            dpr={[1, 2]}
            gl={{ antialias: true, alpha: false }}
          >
            <color attach="background" args={['#0a0f0f']} />
            <Scene
              cloud={cloud}
              pointSize={pointSize}
              visible={visible}
              resetToken={resetToken}
              viewDirection={viewDirection}
            />
          </Canvas>
        )}
        <ViewGizmo
          orientation={orientation}
          onOrientationChange={updateOrientation}
        />
        {loading && <div className="viewer-message">LOADING XYZ PREVIEW</div>}
        {!loading && !cloud && <div className="viewer-message">NO XYZ PREVIEW AVAILABLE</div>}
      </div>
      <footer className="viewer-metrics">
        <span>{cloud?.name ?? 'No source selected'}</span>
        <span>
          {cloud
            ? `${cloud.renderedCount.toLocaleString()} / ${cloud.originalCount.toLocaleString()} points shown`
            : '-- points'}
        </span>
        <span>{cloud?.hasRgb ? 'RGB SOURCE COLORS' : 'NEUTRAL PREVIEW COLOR'}</span>
      </footer>
    </section>
  )
}
