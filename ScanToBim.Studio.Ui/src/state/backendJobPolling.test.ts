import { describe, expect, it } from 'vitest'
import {
  BACKEND_JOB_POLL_TIMEOUT_MS,
  hasBackendJobPollingTimedOut,
  isTerminalBackendJobStatus,
} from './backendJobPolling'

describe('backend job polling', () => {
  it('allows jobs to run beyond the former two-minute polling limit', () => {
    expect(hasBackendJobPollingTimedOut(0, 2 * 60 * 1000)).toBe(false)
  })

  it('times out at the configured elapsed-time deadline', () => {
    expect(hasBackendJobPollingTimedOut(0, BACKEND_JOB_POLL_TIMEOUT_MS - 1)).toBe(false)
    expect(hasBackendJobPollingTimedOut(0, BACKEND_JOB_POLL_TIMEOUT_MS)).toBe(true)
  })

  it('recognizes only backend terminal states', () => {
    expect(isTerminalBackendJobStatus('succeeded')).toBe(true)
    expect(isTerminalBackendJobStatus('failed')).toBe(true)
    expect(isTerminalBackendJobStatus('running')).toBe(false)
    expect(isTerminalBackendJobStatus('queued')).toBe(false)
  })
})
