export interface DrawActionPlanMessage {
  type: 'draw_action_plan'
  action_plan_path: string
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

export function drawActionPlan(actionPlanPath: string) {
  if (!actionPlanPath.trim()) {
    throw new Error('Reviewed action plan path is required before drawing.')
  }

  const message: DrawActionPlanMessage = {
    type: 'draw_action_plan',
    action_plan_path: actionPlanPath,
  }

  if (!canPostToRevitHost()) {
    throw new Error('Revit host bridge is unavailable. Open this UI from the Revit Studio window.')
  }

  window.chrome!.webview!.postMessage(message)
}
