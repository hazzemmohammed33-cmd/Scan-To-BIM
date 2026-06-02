import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { LocalDemoPointCloudSource } from './previewSources.ts'
import { parseXyzText } from './xyzParser.ts'

describe('parseXyzText', () => {
  it('reads XYZ and intensity rows while ignoring blank and comment lines', () => {
    const cloud = parseXyzText('# scan\n\n0 1 2\n// ignored\n3 4 5 0.8\nbad line')

    expect(cloud.originalCount).toBe(2)
    expect(cloud.invalidLineCount).toBe(1)
    expect(cloud.hasRgb).toBe(false)
    expect([...cloud.positions]).toEqual([0, 1, 2, 3, 4, 5])
    expect([...cloud.colors.slice(0, 3)]).toEqual([0.2800000011920929, 0.800000011920929, 0.7799999713897705])
  })

  it('uses RGB values from both byte and normalized RGB formats', () => {
    const cloud = parseXyzText('0 0 0 255 128 0\n1 1 1 0.1 0.2 0.3 0.75')

    expect(cloud.hasRgb).toBe(true)
    expect([...cloud.colors.slice(0, 3)]).toEqual([1, 0.501960813999176, 0])
    expect([...cloud.colors.slice(3, 6)]).toEqual([
      0.10000000149011612,
      0.20000000298023224,
      0.30000001192092896,
    ])
  })

  it('samples large previews while retaining the original valid point count', () => {
    const input = Array.from({ length: 10 }, (_, index) => `${index} 0 0`).join('\n')
    const cloud = parseXyzText(input, { maxPoints: 3 })

    expect(cloud.originalCount).toBe(10)
    expect(cloud.renderedCount).toBe(3)
    expect([...cloud.positions]).toEqual([0, 0, 0, 4, 0, 0, 8, 0, 0])
  })

  it('loads the repository raw and segmented XYZ demo assets', () => {
    const raw = readFileSync(resolve('public/demo/room.xyz'), 'utf8')
    const segmented = readFileSync(resolve('public/demo/room_segmented.xyz'), 'utf8')

    const rawPreview = parseXyzText(raw)
    const segmentedPreview = parseXyzText(segmented)

    expect(rawPreview.originalCount).toBe(12000)
    expect(rawPreview.hasRgb).toBe(false)
    expect(segmentedPreview.originalCount).toBeGreaterThan(9000)
    expect(segmentedPreview.hasRgb).toBe(true)
  })

  it('does not fall back to demo processed artifacts for uploaded rooms', async () => {
    const source = new LocalDemoPointCloudSource()
    source.attachRawUpload('room-102', new File(['0 0 0\n1 1 1'], 'uploaded.xyz'))

    await expect(source.loadSegmented('room-102')).rejects.toThrow('Processed segmented XYZ')
    await expect(source.loadClassified('room-102')).rejects.toThrow('Processed classified XYZ')
  })
})
