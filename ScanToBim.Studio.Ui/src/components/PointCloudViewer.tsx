import { Canvas, extend, type ThreeElement, useFrame, useThree } from '@react-three/fiber'
import { Eye, EyeOff, Focus, Minus, Plus } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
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

const isometricDirection: [number, number, number] = [1.35, -1.55, 0.92]

function Scene({
  cloud,
  opacity,
  pointSize,
  visible,
  resetToken,
}: {
  cloud: XyzPointCloud
  opacity: number
  pointSize: number
  visible: boolean
  resetToken: number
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
    const viewDirection = new THREE.Vector3(...isometricDirection).normalize()
    camera.up.set(0, 0, 1)
    camera.position.copy(target.clone().add(viewDirection.multiplyScalar(fitDistance)))
    camera.near = Math.max(radius / 1000, 0.001)
    camera.far = Math.max(radius * 100, 1000)
    camera.updateProjectionMatrix()
    controls.current?.target.copy(target)
    controls.current?.update()
    invalidate()
  }, [camera, geometry, invalidate, resetToken, size.height, size.width])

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
          transparent={opacity < 1}
          opacity={opacity}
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

export function PointCloudViewer({ cloud, mode, loading = false }: PointCloudViewerProps) {
  const [pointSize, setPointSize] = useState(2)
  const [opacity, setOpacity] = useState(1)
  const [visible, setVisible] = useState(true)
  const [resetToken, setResetToken] = useState(0)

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
          <label title="Opacity">
            OPACITY
            <input
              aria-label="Opacity"
              type="range"
              min="0.15"
              max="1"
              step="0.05"
              value={opacity}
              onChange={(event) => setOpacity(Number(event.target.value))}
            />
          </label>
          <button type="button" title="Toggle points layer" onClick={() => setVisible((value) => !value)}>
            {visible ? <Eye size={15} /> : <EyeOff size={15} />}
          </button>
          <button type="button" title="Reset view" onClick={() => setResetToken((value) => value + 1)}>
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
              opacity={opacity}
              pointSize={pointSize}
              visible={visible}
              resetToken={resetToken}
            />
          </Canvas>
        )}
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
