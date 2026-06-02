import { MockStudioDataProvider } from '../data/studioProvider.ts'
import type { StudioDataProvider } from '../domain/models.ts'

export const studioDataProvider: StudioDataProvider = new MockStudioDataProvider()
