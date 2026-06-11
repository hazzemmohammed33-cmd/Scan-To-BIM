import { afterEach, describe, expect, it, vi } from 'vitest'
import { addHostNotificationListener, drawActionPlan } from './revitHostBridge.ts'

describe('revitHostBridge', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    delete window.chrome
  })

  it('posts only the v1 draw_action_plan envelope', () => {
    const postMessage = vi.fn()
    window.chrome = {
      webview: { postMessage },
    }
    vi.spyOn(crypto, 'randomUUID').mockReturnValue('00000000-0000-4000-8000-000000000001')

    const requestId = drawActionPlan(
      'D:\\jobs\\room_normalized_room_shell_plan_reviewed.json',
      { jobId: 'job-1' },
    )

    expect(requestId).toBe('00000000-0000-4000-8000-000000000001')
    expect(postMessage).toHaveBeenCalledWith({
      schema_version: '1.0',
      type: 'draw_action_plan',
      request_id: '00000000-0000-4000-8000-000000000001',
      job_id: 'job-1',
      payload: {
        action_plan_path: 'D:\\jobs\\room_normalized_room_shell_plan_reviewed.json',
      },
    })
  })

  it('dispatches typed host notifications to listeners', () => {
    const handler = vi.fn()
    const remove = addHostNotificationListener(handler)

    window.dispatchEvent(new CustomEvent('scanToBimHostNotification', {
      detail: {
        schema_version: '1.0',
        type: 'draw_state_changed',
        request_id: 'request-1',
        payload: {
          state: 'succeeded',
          result_path: 'result.json',
        },
      },
    }))
    remove()
    window.dispatchEvent(new CustomEvent('scanToBimHostNotification', {
      detail: {
        schema_version: '1.0',
        type: 'draw_state_changed',
        payload: { state: 'failed' },
      },
    }))

    expect(handler).toHaveBeenCalledTimes(1)
    expect(handler.mock.calls[0][0].payload.state).toBe('succeeded')
  })
})
