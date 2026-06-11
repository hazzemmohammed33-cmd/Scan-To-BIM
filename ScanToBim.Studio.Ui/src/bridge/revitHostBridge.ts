import type { HostNotification } from '../domain/models.ts'

export interface DrawActionPlanMessage {
  schema_version: '1.0'
  type: 'draw_action_plan'
  request_id: string
  job_id: string
  payload: {
    action_plan_path: string
  }
}

interface WebView2Host {
  postMessage(message: unknown): void
}

declare global {
  interface Window {
    chrome?: {
      webview?: WebView2Host
    }
  }
}

export function canPostToRevitHost() {
  return typeof window !== 'undefined' && typeof window.chrome?.webview?.postMessage === 'function'
}

export interface DrawActionPlanOptions {
  jobId: string
  requestId?: string
}

export function drawActionPlan(actionPlanPath: string, options: DrawActionPlanOptions) {
  if (!actionPlanPath.trim()) {
    throw new Error('Reviewed draw plan path is required before drawing.')
  }
  if (!options.jobId.trim()) {
    throw new Error('Backend job id is required before drawing.')
  }

  const message: DrawActionPlanMessage = {
    schema_version: '1.0',
    type: 'draw_action_plan',
    request_id: options.requestId ?? crypto.randomUUID(),
    job_id: options.jobId,
    payload: {
      action_plan_path: actionPlanPath,
    },
  }

  if (!canPostToRevitHost()) {
    throw new Error('Revit host bridge is unavailable. Open this UI from the Revit Studio window.')
  }

  window.chrome!.webview!.postMessage(message)
  return message.request_id
}

export function addHostNotificationListener(handler: (notification: HostNotification) => void) {
  const listener = (event: Event) => {
    const customEvent = event as CustomEvent<HostNotification>
    if (customEvent.detail?.schema_version === '1.0') {
      handler(customEvent.detail)
    }
  }

  window.addEventListener('scanToBimHostNotification', listener)
  return () => window.removeEventListener('scanToBimHostNotification', listener)
}
