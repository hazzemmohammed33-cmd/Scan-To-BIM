import type { PointCloudPreviewSource, XyzPointCloud } from '../domain/models.ts'
import { parseXyzPreview } from './xyzParser.ts'

type ArtifactPreviewMode = 'segmented' | 'classified'
type ArtifactPreviewLoader = () => Promise<string>

async function loadStaticAsset(path: string, name: string) {
  const response = await fetch(path)
  if (!response.ok) {
    throw new Error(`Could not load local demo asset: ${name}`)
  }
  return parseXyzPreview(await response.text(), { name })
}

export class LocalDemoPointCloudSource implements PointCloudPreviewSource {
  private readonly rawUploads = new Map<string, File>()
  private readonly artifactLoaders = new Map<string, Partial<Record<ArtifactPreviewMode, ArtifactPreviewLoader>>>()

  attachRawUpload(roomId: string, file: File) {
    this.rawUploads.set(roomId, file)
  }

  getRawUpload(roomId: string) {
    return this.rawUploads.get(roomId)
  }

  hasRawUpload(roomId: string) {
    return this.rawUploads.has(roomId)
  }

  async createRawJobFile(roomId: string) {
    const uploaded = this.getRawUpload(roomId)
    if (uploaded) {
      return uploaded
    }

    const response = await fetch('/demo/room.xyz')
    if (!response.ok) {
      throw new Error('Could not load demo room.xyz for backend processing')
    }

    const blob = await response.blob()
    return new File([blob], `${roomId}.xyz`, { type: 'text/plain' })
  }

  attachArtifactLoader(roomId: string, mode: ArtifactPreviewMode, loader: ArtifactPreviewLoader) {
    this.artifactLoaders.set(roomId, {
      ...this.artifactLoaders.get(roomId),
      [mode]: loader,
    })
  }

  async loadRaw(roomId: string) {
    const uploaded = this.rawUploads.get(roomId)
    if (uploaded) {
      return parseXyzPreview(await uploaded.text(), { name: uploaded.name })
    }
    return loadStaticAsset('/demo/room.xyz', `${roomId}/room.xyz`)
  }

  async loadSegmented(roomId: string): Promise<XyzPointCloud | null> {
    const artifact = this.artifactLoaders.get(roomId)?.segmented
    if (artifact) {
      return parseXyzPreview(await artifact(), { name: `${roomId}/segmented_xyz` })
    }

    if (this.hasRawUpload(roomId)) {
      throw new Error('Processed segmented XYZ is not available for this uploaded room yet')
    }

    return loadStaticAsset('/demo/room_segmented.xyz', `${roomId}/room_segmented.xyz`)
  }

  async loadClassified(roomId: string): Promise<XyzPointCloud | null> {
    const artifact = this.artifactLoaders.get(roomId)?.classified
    if (artifact) {
      return parseXyzPreview(await artifact(), { name: `${roomId}/semantic_candidates.xyz` })
    }

    if (this.hasRawUpload(roomId)) {
      throw new Error('Processed classified XYZ is not available for this uploaded room yet')
    }

    return loadStaticAsset('/demo/semantic_candidates.xyz', `${roomId}/semantic_candidates.xyz`)
  }
}
