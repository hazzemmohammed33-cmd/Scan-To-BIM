import type { XyzPointCloud } from '../domain/models.ts'

const DEFAULT_PREVIEW_LIMIT = 250_000
const DEFAULT_COLOR: [number, number, number] = [0.28, 0.8, 0.78]

interface MutableSegmentSummary {
  segmentIndex: number
  renderedCount: number
  color?: [number, number, number]
  bounds: {
    min: [number, number, number]
    max: [number, number, number]
  }
}

interface ParsedLine {
  position: [number, number, number]
  color: [number, number, number] | null
}

export interface XyzParseOptions {
  name?: string
  maxPoints?: number
  fallbackColor?: [number, number, number]
}

function clampColor(value: number) {
  return Math.min(1, Math.max(0, value))
}

function parseLine(line: string): ParsedLine | 'skip' | 'invalid' {
  const clean = line.trim()
  if (!clean || clean.startsWith('#') || clean.startsWith('//')) {
    return 'skip'
  }

  const parts = clean.split(/\s+/)
  if (![3, 4, 6, 7].includes(parts.length)) {
    return 'invalid'
  }

  const values = parts.map(Number)
  if (values.some((value) => !Number.isFinite(value))) {
    return 'invalid'
  }

  const color =
    values.length >= 6
      ? (values.slice(3, 6).some((component) => component > 1)
          ? values.slice(3, 6).map((component) => clampColor(component / 255))
          : values.slice(3, 6).map(clampColor)) as [number, number, number]
      : null

  return {
    position: [values[0], values[1], values[2]],
    color,
  }
}

export function parseXyzText(text: string, options: XyzParseOptions = {}): XyzPointCloud {
  const lines = text.split(/\r?\n/)
  const maxPoints = Math.max(1, options.maxPoints ?? DEFAULT_PREVIEW_LIMIT)
  const fallbackColor = options.fallbackColor ?? DEFAULT_COLOR
  let originalCount = 0
  let invalidLineCount = 0
  let hasRgb = false

  for (const line of lines) {
    const row = parseLine(line)
    if (row === 'invalid') {
      invalidLineCount += 1
    } else if (row !== 'skip') {
      originalCount += 1
      hasRgb ||= row.color !== null
    }
  }

  const samplingStep = Math.max(1, Math.ceil(originalCount / maxPoints))
  const positions: number[] = []
  const colors: number[] = []
  const segmentIds: number[] = []
  const segments = new Map<number, MutableSegmentSummary>()
  const min: [number, number, number] = [Infinity, Infinity, Infinity]
  const max: [number, number, number] = [-Infinity, -Infinity, -Infinity]
  let validIndex = 0
  let currentSegmentIndex = -1
  let previousRgbKey = ''

  for (const line of lines) {
    const row = parseLine(line)
    if (row === 'skip' || row === 'invalid') {
      continue
    }
    const rgbKey = row.color ? row.color.join(':') : ''
    if (hasRgb && rgbKey && rgbKey !== previousRgbKey) {
      currentSegmentIndex += 1
      previousRgbKey = rgbKey
    }
    const takePoint = validIndex % samplingStep === 0 && positions.length / 3 < maxPoints
    validIndex += 1
    if (!takePoint) {
      continue
    }

    positions.push(...row.position)
    colors.push(...(row.color ?? fallbackColor))
    if (hasRgb && currentSegmentIndex >= 0) {
      segmentIds.push(currentSegmentIndex)
      const segment = segments.get(currentSegmentIndex) ?? {
        segmentIndex: currentSegmentIndex,
        renderedCount: 0,
        color: row.color
          ? [
              Math.round(row.color[0] * 255),
              Math.round(row.color[1] * 255),
              Math.round(row.color[2] * 255),
            ]
          : undefined,
        bounds: {
          min: [Infinity, Infinity, Infinity],
          max: [-Infinity, -Infinity, -Infinity],
        },
      }
      segment.renderedCount += 1
      row.position.forEach((coordinate, axis) => {
        segment.bounds.min[axis] = Math.min(segment.bounds.min[axis], coordinate)
        segment.bounds.max[axis] = Math.max(segment.bounds.max[axis], coordinate)
      })
      segments.set(currentSegmentIndex, segment)
    }
    row.position.forEach((coordinate, axis) => {
      min[axis] = Math.min(min[axis], coordinate)
      max[axis] = Math.max(max[axis], coordinate)
    })
  }

  const renderedCount = positions.length / 3
  if (renderedCount === 0) {
    min.fill(0)
    max.fill(0)
  }

  return {
    name: options.name ?? 'preview.xyz',
    positions: new Float32Array(positions),
    colors: new Float32Array(colors),
    segmentIds: segmentIds.length ? new Uint32Array(segmentIds) : undefined,
    segments: [...segments.values()].map((segment) => ({
      ...segment,
      bounds: {
        min: [...segment.bounds.min] as [number, number, number],
        max: [...segment.bounds.max] as [number, number, number],
      },
    })),
    originalCount,
    renderedCount,
    invalidLineCount,
    hasRgb,
    bounds: { min, max },
  }
}

export function parseXyzPreview(text: string, options: XyzParseOptions = {}) {
  if (typeof Worker === 'undefined') {
    return Promise.resolve(parseXyzText(text, options))
  }

  return new Promise<XyzPointCloud>((resolve, reject) => {
    const worker = new Worker(new URL('./xyzParser.worker.ts', import.meta.url), { type: 'module' })
    worker.onmessage = (event: MessageEvent<XyzPointCloud>) => {
      resolve(event.data)
      worker.terminate()
    }
    worker.onerror = (event) => {
      reject(new Error(event.message || 'XYZ preview worker failed'))
      worker.terminate()
    }
    worker.postMessage({ text, options })
  })
}

export const xyzPreviewLimit = DEFAULT_PREVIEW_LIMIT
