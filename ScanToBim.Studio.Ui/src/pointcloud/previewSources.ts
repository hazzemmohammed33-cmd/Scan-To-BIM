import type { PointCloudPreviewSource, XyzPointCloud } from '../domain/models.ts'
import { parseXyzPreview } from './xyzParser.ts'

type ArtifactPreviewMode = 'segmented' | 'classified'
type ArtifactPreviewLoader = () => Promise<string>
type RawPreviewLoader = () => Promise<{ text: string; sourceName: string }>

interface StoredRawUpload {
  name: string
  text: string
}

const rawUploadStoragePrefix = 'scan-to-bim.raw-upload.'

async function loadStaticAsset(path: string, name: string) {
  const response = await fetch(path)
  if (!response.ok) {
    throw new Error(`Could not load local demo asset: ${name}`)
  }
  return parseXyzPreview(await response.text(), { name })
}

function withSegmentMetadata(classified: XyzPointCloud, segmented: XyzPointCloud | null) {
  if (
    !segmented?.segmentIds ||
    !segmented.segments?.length ||
    segmented.renderedCount !== classified.renderedCount
  ) {
    return classified
  }

  return {
    ...classified,
    segmentIds: segmented.segmentIds,
    segments: segmented.segments,
  }
}

function rawUploadStorageKey(roomId: string) {
  return `${rawUploadStoragePrefix}${roomId}`
}

function readStoredRawUpload(roomId: string) {
  try {
    const raw = window.localStorage.getItem(rawUploadStorageKey(roomId))
    if (!raw) {
      return null
    }

    const stored = JSON.parse(raw) as Partial<StoredRawUpload>
    if (!stored.name || typeof stored.text !== 'string') {
      return null
    }

    return new File([stored.text], stored.name, { type: 'text/plain' })
  } catch {
    return null
  }
}

async function normalizeJobUpload(file: File) {
  if (!file.name.toLowerCase().endsWith('.txt')) {
    return file
  }

  return new File([await file.text()], file.name.replace(/\.txt$/i, '.xyz'), { type: 'text/plain' })
}

function sourceFileName(sourceName: string, roomId: string) {
  const name = sourceName.split(/[\\/]/).filter(Boolean).pop()
  if (name?.match(/\.(xyz|txt)$/i)) {
    return name
  }

  return `${roomId}.xyz`
}

export class LocalDemoPointCloudSource implements PointCloudPreviewSource {
  private readonly rawUploads = new Map<string, File>()
  private readonly rawLoaders = new Map<string, RawPreviewLoader>()
  private readonly artifactLoaders = new Map<string, Partial<Record<ArtifactPreviewMode, ArtifactPreviewLoader>>>()

  attachRawUpload(roomId: string, file: File) {
    this.rawUploads.set(roomId, file)
    void file
      .text()
      .then((text) => {
        window.localStorage.setItem(rawUploadStorageKey(roomId), JSON.stringify({ name: file.name, text }))
      })
      .catch(() => {
        window.localStorage.removeItem(rawUploadStorageKey(roomId))
      })
  }

  getRawUpload(roomId: string) {
    const upload = this.rawUploads.get(roomId) ?? readStoredRawUpload(roomId)
    if (upload && !this.rawUploads.has(roomId)) {
      this.rawUploads.set(roomId, upload)
    }

    return upload
  }

  hasRawUpload(roomId: string) {
    return Boolean(this.getRawUpload(roomId))
  }

  forgetRoom(roomId: string) {
    this.rawUploads.delete(roomId)
    this.rawLoaders.delete(roomId)
    this.artifactLoaders.delete(roomId)
    try {
      window.localStorage.removeItem(rawUploadStorageKey(roomId))
    } catch {
      // localStorage may be unavailable in restricted browser profiles.
    }
  }

  attachRawLoader(roomId: string, loader: RawPreviewLoader) {
    this.rawLoaders.set(roomId, loader)
  }

  async createRawJobFile(roomId: string) {
    const uploaded = this.getRawUpload(roomId)
    if (uploaded) {
      return normalizeJobUpload(uploaded)
    }

    const rawLoader = this.rawLoaders.get(roomId)
    if (rawLoader) {
      try {
        const raw = await rawLoader()
        return normalizeJobUpload(new File([raw.text], sourceFileName(raw.sourceName, roomId), { type: 'text/plain' }))
      } catch {
        // Demo rooms can be processed before they have backend scan-storage input.
      }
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
    const uploaded = this.getRawUpload(roomId)
    if (uploaded) {
      return parseXyzPreview(await uploaded.text(), { name: uploaded.name })
    }

    const rawLoader = this.rawLoaders.get(roomId)
    if (rawLoader) {
      try {
        const raw = await rawLoader()
        return parseXyzPreview(raw.text, { name: raw.sourceName })
      } catch {
        // Backend scan storage is optional for local/demo rooms.
      }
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
      const classified = await parseXyzPreview(await artifact(), { name: `${roomId}/semantic_candidates.xyz` })
      const segmentedLoader = this.artifactLoaders.get(roomId)?.segmented
      if (!segmentedLoader) {
        return classified
      }

      try {
        const segmented = await parseXyzPreview(await segmentedLoader(), { name: `${roomId}/segmented_xyz` })
        return withSegmentMetadata(classified, segmented)
      } catch {
        return classified
      }
    }

    if (this.hasRawUpload(roomId)) {
      throw new Error('Processed classified XYZ is not available for this uploaded room yet')
    }

    return loadStaticAsset('/demo/semantic_candidates.xyz', `${roomId}/semantic_candidates.xyz`)
  }
}
