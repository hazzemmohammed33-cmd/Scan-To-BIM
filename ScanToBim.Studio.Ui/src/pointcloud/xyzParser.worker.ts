/// <reference lib="webworker" />

import { parseXyzText, type XyzParseOptions } from './xyzParser.ts'

interface PreviewRequest {
  text: string
  options: XyzParseOptions
}

self.onmessage = (event: MessageEvent<PreviewRequest>) => {
  const cloud = parseXyzText(event.data.text, event.data.options)
  self.postMessage(cloud, { transfer: [cloud.positions.buffer, cloud.colors.buffer] })
}
