import { Canvas, extend, type ThreeElement, type ThreeEvent, useFrame, useThree } from '@react-three/fiber'
import { ChevronDown, ChevronUp, Eye, EyeOff, Focus, Minus, Palette, Plus } from 'lucide-react'
import { useEffect, useMemo, useRef, useState, type CSSProperties, type MouseEvent, type PointerEvent } from 'react'
import * as THREE from 'three'
import { OrbitControls } from 'three/addons/controls/OrbitControls.js'
import type { ColorLegendEntry, ViewerMode, XyzPointCloud } from '../domain/models.ts'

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
  colorLegend?: ColorLegendEntry[]
  focusSegmentIndex?: number | null
  onSegmentSelect?: (selection: SegmentSelection) => void
}

export interface SegmentSelection {
  segmentIndex: number
  clientX: number
  clientY: number
}

const homeOrientation = { yaw: 42, pitch: 24 }
const snapOrientations = {
  home: homeOrientation,
  top: { yaw: 0, pitch: 89 },
  front: { yaw: 0, pitch: 0 },
  right: { yaw: 90, pitch: 0 },
  back: { yaw: 180, pitch: 0 },
  left: { yaw: -90, pitch: 0 },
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

function srgbToLinear(value: number) {
  return value <= 0.04045
    ? value / 12.92
    : ((value + 0.055) / 1.055) ** 2.4
}

function createLinearColorBuffer(colors: Float32Array) {
  const linear = new Float32Array(colors.length)
  for (let index = 0; index < colors.length; index += 1) {
    linear[index] = srgbToLinear(colors[index])
  }
  return linear
}

function Scene({
  cloud,
  pointSize,
  visible,
  resetToken,
  viewDirection,
  focusSegmentIndex,
  onSegmentSelect,
}: {
  cloud: XyzPointCloud
  pointSize: number
  visible: boolean
  resetToken: number
  viewDirection: [number, number, number]
  focusSegmentIndex?: number | null
  onSegmentSelect?: (selection: SegmentSelection) => void
}) {
  const { camera, gl, invalidate, size } = useThree()
  const controls = useRef<OrbitControls | null>(null)
  const fitState = useRef<{
    geometry: THREE.BufferGeometry
    resetToken: number
    width: number
    height: number
    focusSegmentIndex: number | null
  } | null>(null)
  const geometryState = useMemo(() => {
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
    output.setAttribute('color', new THREE.BufferAttribute(createLinearColorBuffer(cloud.colors), 3))
    output.computeBoundingSphere()
    return { geometry: output, center }
  }, [cloud])
  const geometry = geometryState.geometry

  useEffect(() => () => geometry.dispose(), [geometry])

  const highlightGeometry = useMemo(() => {
    if (focusSegmentIndex === null || focusSegmentIndex === undefined || !cloud.segmentIds) {
      return null
    }

    const positions = geometry.getAttribute('position') as THREE.BufferAttribute
    const highlighted: number[] = []
    for (let index = 0; index < cloud.segmentIds.length; index += 1) {
      if (cloud.segmentIds[index] !== focusSegmentIndex) {
        continue
      }

      highlighted.push(positions.getX(index), positions.getY(index), positions.getZ(index))
    }

    if (!highlighted.length) {
      return null
    }

    const output = new THREE.BufferGeometry()
    output.setAttribute('position', new THREE.BufferAttribute(new Float32Array(highlighted), 3))
    output.computeBoundingSphere()
    return output
  }, [cloud.segmentIds, focusSegmentIndex, geometry])

  useEffect(() => () => highlightGeometry?.dispose(), [highlightGeometry])

  // Three.js cameras and OrbitControls are mutable objects outside React state.
  /* eslint-disable react-hooks/immutability */
  useEffect(() => {
    const focusSegment = focusSegmentIndex === null || focusSegmentIndex === undefined
      ? undefined
      : cloud.segments?.find((segment) => segment.segmentIndex === focusSegmentIndex)
    const focusCenter = focusSegment
      ? new THREE.Vector3(
          (focusSegment.bounds.min[0] + focusSegment.bounds.max[0]) / 2,
          (focusSegment.bounds.min[1] + focusSegment.bounds.max[1]) / 2,
          (focusSegment.bounds.min[2] + focusSegment.bounds.max[2]) / 2,
        ).sub(geometryState.center)
      : null
    const focusSize = focusSegment
      ? new THREE.Vector3(
          Math.max(focusSegment.bounds.max[0] - focusSegment.bounds.min[0], 0.12),
          Math.max(focusSegment.bounds.max[1] - focusSegment.bounds.min[1], 0.12),
          Math.max(focusSegment.bounds.max[2] - focusSegment.bounds.min[2], 0.12),
        )
      : null
    const radius = Math.max(
      focusSize ? focusSize.length() * 0.5 : geometry.boundingSphere?.radius ?? 1,
      focusSegment ? 0.35 : 1,
    )
    const perspectiveCamera = camera as THREE.PerspectiveCamera
    const verticalFov = THREE.MathUtils.degToRad(perspectiveCamera.fov)
    const horizontalFov = 2 * Math.atan(Math.tan(verticalFov / 2) * perspectiveCamera.aspect)
    const framingMargin = perspectiveCamera.aspect < 1 ? 0.92 : 0.86
    const fitDistance = (radius / Math.sin(Math.min(verticalFov, horizontalFov) / 2)) * framingMargin
    const target = focusCenter ?? geometry.boundingSphere?.center ?? new THREE.Vector3(0, 0, 0)
    const cameraDirection = new THREE.Vector3(...viewDirection).normalize()
    const previousFit = fitState.current
    const shouldFit =
      !previousFit ||
      previousFit.geometry !== geometry ||
      previousFit.resetToken !== resetToken ||
      previousFit.width !== size.width ||
      previousFit.height !== size.height ||
      previousFit.focusSegmentIndex !== (focusSegmentIndex ?? null)
    const currentTarget = controls.current?.target ?? target
    const currentDistance = camera.position.distanceTo(currentTarget)
    const orbitDistance =
      shouldFit || !Number.isFinite(currentDistance) || currentDistance <= 0.001
        ? fitDistance
        : Math.max(currentDistance, radius * 0.05)

    camera.up.set(0, 0, 1)
    camera.position.copy(target.clone().add(cameraDirection.multiplyScalar(orbitDistance)))
    camera.near = Math.max(radius / 1000, 0.001)
    camera.far = Math.max(radius * 100, 1000)
    camera.updateProjectionMatrix()
    controls.current?.target.copy(target)
    controls.current?.update()
    fitState.current = {
      geometry,
      resetToken,
      width: size.width,
      height: size.height,
      focusSegmentIndex: focusSegmentIndex ?? null,
    }
    invalidate()
  }, [camera, cloud.segments, focusSegmentIndex, geometry, geometryState.center, invalidate, resetToken, size.height, size.width, viewDirection])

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

  const selectPointSegment = (event: ThreeEvent<globalThis.PointerEvent>) => {
    if (!onSegmentSelect || event.index === undefined || !cloud.segmentIds) {
      return
    }

    const segmentIndex = cloud.segmentIds[event.index]
    if (segmentIndex === undefined) {
      return
    }

    event.stopPropagation()
    onSegmentSelect({
      segmentIndex: Number(segmentIndex),
      clientX: event.nativeEvent.clientX,
      clientY: event.nativeEvent.clientY,
    })
  }

  return (
    <>
      <gridHelper args={[20, 20, '#263535', '#1c2828']} rotation={[Math.PI / 2, 0, 0]} />
      <axesHelper args={[1.2]} />
      <points geometry={geometry} visible={visible} onClick={onSegmentSelect ? selectPointSegment : undefined}>
        <pointsMaterial
          vertexColors
          size={pointSize}
          sizeAttenuation={false}
          toneMapped={false}
        />
      </points>
      {highlightGeometry && (
        <points geometry={highlightGeometry} visible={visible} renderOrder={2}>
          <pointsMaterial
            color="#ffffff"
            size={Math.max(pointSize + 2, 4)}
            sizeAttenuation={false}
            toneMapped={false}
            depthTest={false}
          />
        </points>
      )}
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
  const dragStart = useRef<{
    x: number
    y: number
    yaw: number
    pitch: number
    snapView: keyof typeof snapOrientations | null
  } | null>(null)
  const wasDragging = useRef(false)

  const startDrag = (event: PointerEvent<HTMLDivElement>) => {
    const target = event.target instanceof HTMLElement ? event.target : null
    const viewButton = target?.closest<HTMLButtonElement>('[data-gizmo-view]')
    const viewName = viewButton?.dataset.gizmoView
    event.currentTarget.setPointerCapture(event.pointerId)
    wasDragging.current = false
    dragStart.current = {
      x: event.clientX,
      y: event.clientY,
      yaw: orientation.yaw,
      pitch: orientation.pitch,
      snapView: viewName && viewName in snapOrientations ? viewName as keyof typeof snapOrientations : null,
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
    const snapView = dragStart.current?.snapView
    if (dragStart.current) {
      event.currentTarget.releasePointerCapture(event.pointerId)
    }
    if (!wasDragging.current && snapView) {
      onOrientationChange(snapOrientations[snapView])
    }
    dragStart.current = null
    window.setTimeout(() => {
      wasDragging.current = false
    }, 0)
  }

  const snapTo = (viewName: keyof typeof snapOrientations) => (event: MouseEvent<HTMLButtonElement>) => {
    event.stopPropagation()
    if (wasDragging.current) {
      return
    }
    onOrientationChange(snapOrientations[viewName])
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
          <button type="button" className="gizmo-cube-face face-front" data-gizmo-view="front" onClick={snapTo('front')}>
            FRONT
          </button>
          <button type="button" className="gizmo-cube-face face-top" data-gizmo-view="top" onClick={snapTo('top')}>
            TOP
          </button>
          <button type="button" className="gizmo-cube-face face-right" data-gizmo-view="right" onClick={snapTo('right')}>
            RIGHT
          </button>
          <button type="button" className="gizmo-cube-face face-left" data-gizmo-view="left" onClick={snapTo('left')}>
            LEFT
          </button>
          <button type="button" className="gizmo-cube-face face-back" data-gizmo-view="back" onClick={snapTo('back')}>
            BACK
          </button>
          <span className="gizmo-cube-face face-bottom" />
        </div>
      </div>
      <button
        type="button"
        className="gizmo-home"
        title="Isometric view"
        onClick={() => onOrientationChange(snapOrientations.home)}
      >
        HOME
      </button>
      <button type="button" className="gizmo-cardinal north" title="Back view" onClick={snapTo('back')}>N</button>
      <button type="button" className="gizmo-cardinal east" title="Right view" onClick={snapTo('right')}>E</button>
      <button type="button" className="gizmo-cardinal south" title="Front view" onClick={snapTo('front')}>S</button>
      <button type="button" className="gizmo-cardinal west" title="Left view" onClick={snapTo('left')}>W</button>
    </div>
  )
}

export function PointCloudViewer({
  cloud,
  mode,
  loading = false,
  colorLegend = [],
  focusSegmentIndex = null,
  onSegmentSelect,
}: PointCloudViewerProps) {
  const [pointSize, setPointSize] = useState(2)
  const [visible, setVisible] = useState(true)
  const [resetToken, setResetToken] = useState(0)
  const [orientation, setOrientation] = useState<GizmoOrientation>(homeOrientation)
  const [legendCollapsed, setLegendCollapsed] = useState(true)
  const viewDirection = useMemo(() => viewDirectionFromOrientation(orientation), [orientation])

  const updateOrientation = (nextOrientation: GizmoOrientation) => {
    setOrientation(nextOrientation)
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
          {mode === 'classified' && colorLegend.length > 0 && (
            <div className={legendCollapsed ? 'toolbar-color-index collapsed' : 'toolbar-color-index'}>
              <button
                type="button"
                className="color-index-toggle"
                aria-expanded={!legendCollapsed}
                title="Color index"
                onClick={() => setLegendCollapsed((value) => !value)}
              >
                <Palette size={14} />
                <span>Color index</span>
                {legendCollapsed ? <ChevronDown size={14} /> : <ChevronUp size={14} />}
              </button>
              {!legendCollapsed && (
                <div className="color-index-popover" aria-label="Classified color index">
                  <div className="color-index-list">
                    {colorLegend.map((entry) => (
                      <div className="color-index-row" key={`${entry.label}-${entry.color.join('-')}`}>
                        <span
                          className="color-swatch"
                          style={{ backgroundColor: `rgb(${entry.color.join(',')})` }}
                        />
                        <span>{entry.label}</span>
                        <small>{entry.count}</small>
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </div>
          )}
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
              setOrientation(homeOrientation)
              setResetToken((value) => value + 1)
            }}
          >
            <Focus size={15} />
          </button>
        </div>
      </header>
      <div className={onSegmentSelect ? 'viewer-stage selectable' : 'viewer-stage'}>
        {onSegmentSelect && (
          <div className="segment-select-tooltip" role="note">
            Click on this segment to manually re-classify
          </div>
        )}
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
              focusSegmentIndex={focusSegmentIndex}
              onSegmentSelect={onSegmentSelect}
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
