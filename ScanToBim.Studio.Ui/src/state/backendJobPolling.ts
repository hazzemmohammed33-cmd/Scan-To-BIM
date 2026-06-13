export const BACKEND_JOB_POLL_INTERVAL_MS = 1000
export const BACKEND_JOB_POLL_TIMEOUT_MS = 15 * 60 * 1000

export function isTerminalBackendJobStatus(status: string) {
  return status === 'succeeded' || status === 'failed'
}

export function hasBackendJobPollingTimedOut(startedAtMs: number, nowMs: number) {
  return nowMs - startedAtMs >= BACKEND_JOB_POLL_TIMEOUT_MS
}
