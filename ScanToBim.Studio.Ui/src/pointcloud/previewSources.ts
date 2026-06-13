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

function sourceFileName(sourceName: string, roomId: string) {
  const name = sourceName.split(/[\\/]/).filter(Boolean).pop()
  if (name?.match(/\.(xyz|txt)$/i)) {
    return name
  }

  return `${roomId}.xyz`
}

function isLocallyPreviewableFile(fileName: string) {
  return /\.(xyz|txt)$/i.test(fileName)
}

export class LocalDemoPointCloudSource implements PointCloudPreviewSource {
  private readonly rawUploads = new Map<string, File>()
  private readonly rawLoaders = new Map<string, RawPreviewLoader>()
  private readonly artifactLoaders = new Map<string, Partial<Record<ArtifactPreviewMode, ArtifactPreviewLoader>>>()

  attachRawUpload(roomId: string, file: File) {
    this.rawUploads.set(roomId, file)
    if (!isLocallyPreviewableFile(file.name)) {
      try {
        window.localStorage.removeItem(rawUploadStorageKey(roomId))
      } catch {
        // localStorage may be unavailable in restricted browser profiles.
      }
      return
    }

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

  hasRawLoader(roomId: string) {
    return this.rawLoaders.has(roomId)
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
      return uploaded
    }

    const rawLoader = this.rawLoaders.get(roomId)
    if (rawLoader) {
      try {
        const raw = await rawLoader()
        return new File([raw.text], sourceFileName(raw.sourceName, roomId), { type: 'text/plain' })
      } catch {
        // Demo rooms can be processed before they have backend scan-storage input.
      }
    }

    throw new Error(`No input available for room ${roomId}; upload a point cloud first`)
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
      if (isLocallyPreviewableFile(uploaded.name)) {
        return parseXyzPreview(await uploaded.text(), { name: uploaded.name })
      }
    }

    const rawLoader = this.rawLoaders.get(roomId)
    if (rawLoader) {
      const uploadedName = uploaded?.name?.toLowerCase() ?? ''
      const isE57Upload = uploadedName.endsWith('.e57')
      let attempt = 0
      const startedAt = Date.now()

      // E57 preview conversion is asynchronous; keep the viewer in loading
      // state until the converted XYZ is actually available.
      while (true) {
        try {
          const raw = await rawLoader()
          if (raw?.text) {
            console.log(`[previewSources] Successfully loaded XYZ for room ${roomId}, text length: ${raw.text.length}`)
            return parseXyzPreview(raw.text, { name: raw.sourceName })
          }
        } catch (error) {
          if (!isE57Upload && attempt >= 7) {
            break
          }

          console.log(
            `[previewSources] Retry ${attempt + 1} for room ${roomId}, error: ${error instanceof Error ? error.message : 'unknown'}`,
          )
        }

        if (isE57Upload && Date.now() - startedAt >= 60_000) {
          throw new Error('E57 preview conversion timed out — check backend logs for details')
        }

        attempt += 1
        await new Promise((resolve) => window.setTimeout(resolve, isE57Upload ? 750 : 500))
      }
    }

    // No demo fallback - return null to indicate no data available
    console.log(`[previewSources] No loader found for room ${roomId}`)
    return null
  }

  async loadSegmented(roomId: string): Promise<XyzPointCloud | null> {
    const artifact = this.artifactLoaders.get(roomId)?.segmented
    if (artifact) {
      return parseXyzPreview(await artifact(), { name: `${roomId}/segmented_xyz` })
    }

    if (this.hasRawUpload(roomId)) {
      throw new Error('Processed segmented XYZ is not available for this uploaded room yet')
    }

    // No demo fallback - return null
    return null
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

    // No demo fallback - return null
    return null
  }
}
