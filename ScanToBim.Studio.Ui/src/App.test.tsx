import { readFileSync } from 'node:fs'
import { act, cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App.tsx'

const demoScanText = [
  '1.431 21.809 2.690 163 165 160',
  '1.412 21.902 2.700 157 158 150',
  '1.418 21.869 2.698 158 161 150',
].join('\n')

function mockHealthFetch() {
  return vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
    const url = input instanceof Request ? input.url : String(input)
    if (url.endsWith('/health/ready')) {
      return new Response(JSON.stringify({ status: 'ready' }), { status: 200 })
    }
    if (url.endsWith('/health/services')) {
      return Response.json({
        api: { status: 'ok', endpoint: 'http://localhost:5055' },
        ollama: { status: 'ok', endpoint: 'http://127.0.0.1:11434' },
        sidecar: { status: 'ok', endpoint: 'http://127.0.0.1:8765', model: 'gemma3:12b-it-qat' },
      })
    }
    if (url.endsWith('/demo/conferenceRoom_2_preview.txt')) {
      return new Response(demoScanText, { status: 200 })
    }

    throw new Error(`Unexpected backend call in this test: ${url}`)
  })
}

function mockOfflineBackendFetch() {
  return vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
    const url = input instanceof Request ? input.url : String(input)
    if (url.endsWith('/health/ready')) {
      return new Response(JSON.stringify({ status: 'offline' }), { status: 503 })
    }
    if (url.endsWith('/health/services')) {
      return Response.json({
        api: { status: 'ok', endpoint: 'http://localhost:5055' },
        ollama: { status: 'ok', endpoint: 'http://127.0.0.1:11434' },
        sidecar: { status: 'ok', endpoint: 'http://127.0.0.1:8765', model: 'gemma3:12b-it-qat' },
      })
    }
    if (url.endsWith('/demo/conferenceRoom_2_preview.txt')) {
      return new Response(demoScanText, { status: 200 })
    }

    throw new Error(`Unexpected backend call in this test: ${url}`)
  })
}

function seedStoredRoom() {
  window.localStorage.setItem(
    'scan-to-bim.studio.rooms',
    JSON.stringify([
      {
        id: 'room-101',
        name: 'Room 101',
        floor: 'Level 01',
        folderId: 'existing-conditions',
        status: 'processed',
        source: 'room.xyz',
        points: null,
        confidence: 0.93,
      },
    ]),
  )
}

function seedReviewedPlan(
  drawEligible = false,
  normalizedPlanPath = 'D:\\jobs\\room_normalized_room_shell_plan_reviewed.json',
) {
  window.localStorage.setItem(
    'scan-to-bim.studio.backendJobIdsByRoom',
    JSON.stringify({
      'room-101': 'job-101',
    }),
  )
  window.localStorage.setItem(
    'scan-to-bim.studio.reviewedPlansByRoom',
    JSON.stringify({
      'room-101': {
        schema_version: '1.0',
        status: 'reviewed_action_plan_ready',
        job_id: 'job-101',
        reviewed_action_plan_path: 'D:\\jobs\\room_ai_revit_action_plan_reviewed.json',
        reviewed_action_plan_identity: 'abc123',
        reviewed_review_handoff_path: 'D:\\jobs\\room_ai_revit_review_reviewed.json',
        reviewed_normalized_room_shell_plan_path: normalizedPlanPath,
        reviewed_execution_preview_path: 'D:\\jobs\\room_revit_execution_preview_reviewed.json',
        counts: {
          approved: 1,
          rejected: 0,
          reclassified: 0,
          remaining_review: 7,
          draw_ready: drawEligible,
        },
        unresolved_required_count: 7,
        draw_eligible: drawEligible,
        warnings: [],
      },
    }),
  )
}

function seedReviewedDrawPlanArtifact(path = 'D:\\jobs\\latest_normalized_room_shell_plan_reviewed.json') {
  window.localStorage.setItem(
    'scan-to-bim.studio.artifactsByRoom',
    JSON.stringify({
      'room-101': [
        {
          id: 'job-101-normalized_room_shell_plan_reviewed.json',
          roomId: 'room-101',
          kind: 'normalized_room_shell_plan_reviewed.json',
          state: 'available',
          path,
        },
      ],
    }),
  )
}

function seedReviewableClassificationArtifact() {
  window.localStorage.setItem(
    'scan-to-bim.studio.backendJobIdsByRoom',
    JSON.stringify({
      'room-101': 'job-101',
    }),
  )
  window.localStorage.setItem(
    'scan-to-bim.studio.artifactsByRoom',
    JSON.stringify({
      'room-101': [
        {
          id: 'job-101-segment_classifications.csv',
          roomId: 'room-101',
          kind: 'segment_classifications.csv',
          state: 'available',
          path: 'D:\\jobs\\room_segment_classifications.csv',
        },
      ],
    }),
  )
}

function mockReviewSaveFetch() {
  const classificationCsv = [
    'segment_index,label,confidence,fusion_outcome,fallback_reason,evidence_summary,palette_r,palette_g,palette_b',
    ...Array.from(
      { length: 30 },
      (_, index) => `${index + 1},Wall,0.42,accepted,,Low confidence wall,255,0,0`,
    ),
  ].join('\n')
  let reviewSaved = false

  return vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
    const url = input instanceof Request ? input.url : String(input)
    if (url.endsWith('/health/ready')) {
      return new Response(JSON.stringify({ status: 'ready' }), { status: 200 })
    }
    if (url.endsWith('/health/services')) {
      return Response.json({
        api: { status: 'ok', endpoint: 'http://localhost:5055' },
        ollama: { status: 'ok', endpoint: 'http://127.0.0.1:11434' },
        sidecar: { status: 'ok', endpoint: 'http://127.0.0.1:8765', model: 'gemma3:12b-it-qat' },
      })
    }
    if (url.includes('/v1/scan-storage/artifact') && url.includes('segment_classifications.csv')) {
      return new Response(classificationCsv, { status: 200 })
    }
    if (url.endsWith('/v1/jobs/job-101/review-queue')) {
      return Response.json({
        schema_version: '1.0',
        source_plan_kind: 'normalized_room_shell_plan.json',
        source_plan_path: reviewSaved
          ? 'D:\\jobs\\room_normalized_room_shell_plan_reviewed.json'
          : 'D:\\jobs\\room_normalized_room_shell_plan.json',
        source_plan_identity: reviewSaved ? 'reviewed123' : 'source123',
        pending_count: reviewSaved ? 0 : 1,
        items: reviewSaved ? [] : [
          {
            action_id: 'opening_001',
            action: 'create_wall_opening',
            source_ids: ['segment_000001'],
            reason: 'Opening requires confirmation.',
            confidence: 0.91,
            provenance: 'projected_open_leaf',
            approval_state: 'pending',
            required_for_closure: false,
          },
        ],
        diagnostics: [],
      })
    }
    if (url.endsWith('/v1/jobs/job-101/review/confirm') && init?.method === 'POST') {
      reviewSaved = true
      return Response.json({
        schema_version: '1.0',
        status: 'reviewed_action_plan_ready',
        job_id: 'job-101',
        reviewed_action_plan_path: 'D:\\jobs\\room_ai_revit_action_plan_reviewed.json',
        reviewed_action_plan_identity: 'reviewed123',
        reviewed_review_handoff_path: 'D:\\jobs\\room_ai_revit_review_reviewed.json',
        reviewed_normalized_room_shell_plan_path: 'D:\\jobs\\room_normalized_room_shell_plan_reviewed.json',
        reviewed_execution_preview_path: 'D:\\jobs\\room_revit_execution_preview_reviewed.json',
        counts: {
          approved: 1,
          rejected: 0,
          reclassified: 0,
          remaining_review: 0,
          draw_ready: true,
        },
        unresolved_required_count: 0,
        draw_eligible: true,
        warnings: [],
      })
    }
    if (url.endsWith('/v1/jobs/job-101/artifacts')) {
      return Response.json([
        {
          kind: 'segment_classifications.csv',
          identity: 'classifications123',
          path: 'D:\\jobs\\room_segment_classifications.csv',
        },
        {
          kind: 'normalized_room_shell_plan_reviewed.json',
          identity: 'reviewed123',
          path: 'D:\\jobs\\room_normalized_room_shell_plan_reviewed.json',
        },
        {
          kind: 'revit_execution_preview_reviewed.json',
          identity: 'preview123',
          path: 'D:\\jobs\\room_revit_execution_preview_reviewed.json',
        },
      ])
    }
    if (url.endsWith('/demo/conferenceRoom_2_preview.txt')) {
      return new Response(demoScanText, { status: 200 })
    }

    throw new Error(`Unexpected backend call in this test: ${url}`)
  })
}

function seedStoredPipelineJobs() {
  window.localStorage.setItem(
    'scan-to-bim.studio.pipelineJobs',
    JSON.stringify({
      active: {
        roomId: 'room-101',
        status: 'running',
        stage: 'Pipeline execution',
        progress: 45,
      },
      review: {
        roomId: 'room-202',
        status: 'review',
        stage: 'Review required',
        progress: 100,
      },
    }),
  )
}

function seedCompletedPipelineJobWithoutRandLaStatus() {
  seedStoredRoom()
  window.localStorage.setItem(
    'scan-to-bim.studio.pipelineJobs',
    JSON.stringify({
      'room-101': {
        roomId: 'room-101',
        status: 'complete',
        stage: 'Artifacts ready',
        progress: 100,
      },
    }),
  )
  window.localStorage.setItem(
    'scan-to-bim.studio.backendJobIdsByRoom',
    JSON.stringify({ 'room-101': 'expired-job-id' }),
  )
}

function mockSuccessfulRandLaArtifactFetch() {
  return vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
    const url = input instanceof Request ? input.url : String(input)
    if (url.endsWith('/health/ready')) {
      return Response.json({ status: 'ready' })
    }
    if (url.endsWith('/health/services')) {
      return Response.json({
        api: { status: 'ok', endpoint: 'http://localhost:5055' },
        ollama: { status: 'ok', endpoint: 'http://127.0.0.1:11434' },
        sidecar: { status: 'ok', endpoint: 'http://127.0.0.1:8765', model: 'qwen3:8b' },
      })
    }
    if (url.includes('/v1/scan-storage/artifact') && url.includes('ai_revit_review.json')) {
      return Response.json({
        quality_status: {
          learned_inference_degraded: false,
          learned_inference_degraded_reason: null,
        },
      })
    }
    if (url.endsWith('/demo/conferenceRoom_2_preview.txt')) {
      return new Response(demoScanText, { status: 200 })
    }

    throw new Error(`Unexpected backend call in this test: ${url}`)
  })
}

beforeEach(() => {
  window.localStorage.clear()
})

afterEach(() => {
  cleanup()
  vi.restoreAllMocks()
  vi.useRealTimers()
  delete (window as unknown as { chrome?: unknown }).chrome
  window.history.pushState({}, '', '/')
})

describe('Studio navigation and mock actions', () => {
  it('checks RandLA from the published artifact when reopening a completed job', async () => {
    mockSuccessfulRandLaArtifactFetch()
    seedCompletedPipelineJobWithoutRandLaStatus()
    window.history.pushState({}, '', '/processing/room-101')

    render(<App />)

    const randLaStage = await screen.findByText('RandLA Classification')
    await waitFor(() => {
      expect(randLaStage.closest('li')).toHaveAttribute('data-stage-status', 'done')
    })
  })

  it('navigates between operational screens', async () => {
    mockHealthFetch()
    seedStoredRoom()
    window.history.pushState({}, '', '/review')
    render(<App />)

    expect(await screen.findByText('Review BIM Candidates')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('link', { name: 'Import Scan' }))
    expect(window.location.pathname).toBe('/import')
  })

  it('does not create backend jobs when saving review decisions or queueing draws', async () => {
    const fetchSpy = mockHealthFetch()
    seedStoredRoom()
    window.history.pushState({}, '', '/review')
    render(<App />)

    expect((await screen.findAllByRole('button', { name: 'Save Review Decisions' })).length).toBeGreaterThan(0)
    expect(screen.getByRole('button', { name: 'Add to Draw Queue' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Resolve and Draw Queue' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Create Revit Elements' })).not.toBeInTheDocument()

    expect(fetchSpy.mock.calls.some(([input]) => String(input).includes('/v1/jobs'))).toBe(false)
  })

  it('enables queue actions for a persisted reviewed plan even when old draw_eligible is false', async () => {
    mockHealthFetch()
    seedStoredRoom()
    seedReviewedPlan(false)
    window.history.pushState({}, '', '/review')
    render(<App />)

    const addQueueButton = await screen.findByRole('button', { name: 'Add to Draw Queue' })
    const resolveQueueButton = screen.getByRole('button', { name: 'Resolve and Draw Queue' })

    expect(addQueueButton).toBeEnabled()
    expect(resolveQueueButton).toBeEnabled()
  })

  it('posts reviewed plan queue actions from the Review BIM buttons', async () => {
    mockHealthFetch()
    seedStoredRoom()
    seedReviewedPlan(true, 'D:\\jobs\\room_normalized_room_shell_plan.json')
    seedReviewedDrawPlanArtifact('D:\\jobs\\room_normalized_room_shell_plan_reviewed.json')
    const postMessage = vi.fn()
    ;(window as unknown as { chrome: { webview: { postMessage: typeof postMessage } } }).chrome = {
      webview: { postMessage },
    }
    window.history.pushState({}, '', '/review')
    render(<App />)

    fireEvent.click(screen.getByRole('button', { name: 'Add to Draw Queue' }))
    expect(postMessage).toHaveBeenCalledTimes(1)
    window.dispatchEvent(new CustomEvent('scanToBimHostNotification', {
      detail: {
        schema_version: '1.0',
        type: 'draw_state_changed',
        request_id: postMessage.mock.calls[0][0].request_id,
        payload: {
          state: 'succeeded',
          code: 'queue_added',
          message: 'Queued',
        },
      },
    }))

    fireEvent.click(await screen.findByRole('button', { name: 'Resolve and Draw Queue' }))

    await waitFor(() => expect(postMessage).toHaveBeenCalledTimes(2))
    expect(postMessage.mock.calls[0][0]).toMatchObject({
      schema_version: '1.0',
      type: 'add_to_draw_queue',
      job_id: 'job-101',
      payload: {
        action_plan_path: 'D:\\jobs\\room_normalized_room_shell_plan_reviewed.json',
      },
    })
    expect(postMessage.mock.calls[1][0]).toMatchObject({
      schema_version: '1.0',
      type: 'resolve_draw_queue',
      job_id: 'job-101',
      payload: {
        action_plan_path: 'D:\\jobs\\room_normalized_room_shell_plan_reviewed.json',
      },
    })
  })

  it('auto-dismisses review queue status messages after the standard timeout', async () => {
    vi.useFakeTimers()
    mockHealthFetch()
    seedStoredRoom()
    seedReviewedPlan(true, 'D:\\jobs\\room_normalized_room_shell_plan.json')
    seedReviewedDrawPlanArtifact('D:\\jobs\\room_normalized_room_shell_plan_reviewed.json')
    const postMessage = vi.fn()
    ;(window as unknown as { chrome: { webview: { postMessage: typeof postMessage } } }).chrome = {
      webview: { postMessage },
    }
    window.history.pushState({}, '', '/review')
    render(<App />)

    fireEvent.click(screen.getByRole('button', { name: 'Add to Draw Queue' }))
    expect(postMessage).toHaveBeenCalledTimes(1)

    await act(async () => {
      window.dispatchEvent(new CustomEvent('scanToBimHostNotification', {
        detail: {
          schema_version: '1.0',
          type: 'draw_state_changed',
          request_id: postMessage.mock.calls[0][0].request_id,
          payload: {
            state: 'queued',
            code: 'queue_added',
            message: 'Queued',
          },
        },
      }))
    })

    expect(screen.getByText('Queued')).toBeInTheDocument()

    await act(async () => {
      vi.advanceTimersByTime(5000)
    })

    expect(screen.queryByText('Queued')).not.toBeInTheDocument()
  })

  it('enables queueing after saving review decisions and posts the reviewed normalized shell plan', async () => {
    mockReviewSaveFetch()
    seedStoredRoom()
    seedReviewableClassificationArtifact()
    const postMessage = vi.fn()
    ;(window as unknown as { chrome: { webview: { postMessage: typeof postMessage } } }).chrome = {
      webview: { postMessage },
    }
    window.history.pushState({}, '', '/review')
    render(<App />)

    const addQueueButton = await screen.findByRole('button', { name: 'Add to Draw Queue' })
    expect(addQueueButton).toBeDisabled()
    expect(await screen.findByText(/REVIEW REQUIRED \/ 1 ITEMS/)).toBeInTheDocument()
    expect(screen.getByText(/Classification diagnostics \(30,/)).toBeInTheDocument()

    const reviewActionRow = screen.getByText('create wall opening').closest('.issue-row-action')
    expect(reviewActionRow).not.toHaveClass('focused')
    fireEvent.click(screen.getByText('create wall opening'))
    expect(reviewActionRow).toHaveClass('focused')

    fireEvent.change(await screen.findByLabelText('Decision for opening_001'), {
      target: { value: 'approved' },
    })
    fireEvent.click(screen.getByRole('button', { name: 'Save Review Decisions' }))

    await waitFor(() => expect(screen.getByText(/Reviewed draw plan ready:/)).toBeInTheDocument())
    await waitFor(() => expect(addQueueButton).toBeEnabled())

    fireEvent.click(addQueueButton)

    await waitFor(() => expect(postMessage).toHaveBeenCalled())
    expect(postMessage.mock.calls[0][0]).toMatchObject({
      schema_version: '1.0',
      type: 'add_to_draw_queue',
      job_id: 'job-101',
      payload: {
        action_plan_path: 'D:\\jobs\\room_normalized_room_shell_plan_reviewed.json',
      },
    })
  })

  it('assigns a local XYZ file on the import screen without creating a job', async () => {
    const fetchSpy = mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    const file = new File(['0 0 0\n1 1 1'], 'survey-room.xyz', { type: 'text/plain' })
    fireEvent.change(screen.getByLabelText('Browse Scan Source'), { target: { files: [file] } })

    expect(await screen.findByText('survey-room.xyz')).toBeInTheDocument()
    expect(screen.getByText('Ready for local preview')).toBeInTheDocument()
    expect(fetchSpy.mock.calls.some(([input]) => String(input).includes('/v1/jobs'))).toBe(false)
  })

  it('auto-dismisses transient activity messages after the standard timeout', async () => {
    vi.useFakeTimers()
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    const file = new File(['0 0 0\n1 1 1'], 'survey-room.xyz', { type: 'text/plain' })
    fireEvent.change(screen.getByLabelText('Browse Scan Source'), { target: { files: [file] } })

    expect(screen.getByText(/survey-room\.xyz assigned to survey-room/)).toBeInTheDocument()

    await act(async () => {
      vi.advanceTimersByTime(5000)
    })

    expect(screen.queryByText(/survey-room\.xyz assigned to survey-room/)).not.toBeInTheDocument()
  })

  it('opens a selected raw scan in the workspace with its point cloud preview', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    const { container } = render(<App />)
    const file = new File([demoScanText], 'office-1.xyz', { type: 'text/plain' })

    fireEvent.change(screen.getByLabelText('Browse Scan Source'), { target: { files: [file] } })
    fireEvent.click(screen.getByRole('button', { name: /Preview Raw Scan/i }))

    await waitFor(() => expect(window.location.pathname).toBe('/workspace/office-1'))
    expect(await screen.findByText('office-1.xyz')).toBeInTheDocument()
    expect(screen.getByLabelText('raw point cloud viewer')).toBeInTheDocument()
    expect(container.querySelector('[data-tour="ai-chat"]')).toBeInTheDocument()
    expect(screen.queryByText('NO XYZ PREVIEW AVAILABLE')).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: /office-1uploaded/i })).toHaveAttribute(
      'href',
      '/workspace/office-1',
    )
  })

  it('shows the user guide launcher while keeping import usable', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    expect(await screen.findByRole('button', { name: 'User Guide' })).toBeInTheDocument()
    expect(screen.getByLabelText('Browse Scan Source')).toBeInTheDocument()
  })

  it('opens the user guide from the top bar', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'User Guide' }))

    expect(await screen.findByText(/Start in Input/i)).toBeInTheDocument()
    expect(window.location.pathname).toBe('/import')
  })

  it('seeds the Stanford conference room demo when the walkthrough starts empty', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'User Guide' }))

    await screen.findByText(/Start in Input/i)
    await waitFor(() => {
      expect(screen.getByDisplayValue('Area 1')).toBeInTheDocument()
      expect(screen.getByText('conferenceRoom_2')).toBeInTheDocument()
    })
    expect(window.localStorage.getItem('scan-to-bim.raw-upload.conferenceroom-2')).toContain(
      '1.431 21.809 2.690',
    )
  })

  it('renders core tour targets across import, workspace, classified, and review screens', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    let { container } = render(<App />)
    expect(await screen.findByRole('heading', { name: 'Import Scan' })).toBeInTheDocument()
    expect(container.querySelector('[data-tour="input-tab"]')).toBeInTheDocument()
    expect(container.querySelector('[data-tour="import-dropzone"]')).toBeInTheDocument()
    expect(container.querySelector('[data-tour="folder-select"]')).toBeInTheDocument()

    cleanup()
    window.history.pushState({}, '', '/workspace')
    ;({ container } = render(<App />))
    expect(await screen.findByRole('heading', { name: /raw preview/i })).toBeInTheDocument()
    expect(container.querySelector('[data-tour="workspace-tab"]')).toBeInTheDocument()
    expect(container.querySelector('[data-tour="raw-viewer"]')).toBeInTheDocument()
    expect(container.querySelector('[data-tour="ai-chat"]')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Process point cloud without model layer' })).not.toBeInTheDocument()

    cleanup()
    seedStoredRoom()
    window.history.pushState({}, '', '/viewer/segmented/room-101')
    ;({ container } = render(<App />))
    expect(await screen.findByRole('heading', { name: /segmented preview/i })).toBeInTheDocument()
    expect(container.querySelector('[data-tour="segmented-preview-heading"]')).toBeInTheDocument()

    cleanup()
    seedStoredRoom()
    window.history.pushState({}, '', '/viewer/classified/room-101')
    ;({ container } = render(<App />))
    expect((await screen.findAllByText('Classified Elements')).length).toBeGreaterThan(0)
    expect(container.querySelector('[data-tour="classified-tab"]')).toBeInTheDocument()
    expect(container.querySelector('[data-tour="color-index"]')).toBeInTheDocument()

    cleanup()
    seedStoredRoom()
    window.history.pushState({}, '', '/review/room-101')
    ;({ container } = render(<App />))
    expect(await screen.findByText('Review BIM Candidates')).toBeInTheDocument()
    expect(container.querySelector('[data-tour="review-tab"]')).toBeInTheDocument()
    expect(container.querySelector('[data-tour="review-table"]')).toBeInTheDocument()
    expect(container.querySelector('[data-tour="save-review"]')).toBeInTheDocument()
  })

it('shows the backend status control in the top bar', async () => {
     mockHealthFetch()
     render(<App />)

     expect(await screen.findByText('SCAN-TO-BIM')).toBeInTheDocument()
     expect(screen.queryByRole('button', { name: 'Check Backend' })).toBeInTheDocument()
     expect(screen.queryByText('BACKEND CONNECTED')).toBeInTheDocument()
   })

  it('opens the backend status popover with service and job details', async () => {
    mockHealthFetch()
    seedStoredPipelineJobs()
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'Check Backend' }))

    expect(await screen.findByRole('menu', { name: 'System status' })).toBeInTheDocument()
    expect(screen.getByText('SYSTEM STATUS')).toBeInTheDocument()
    expect(screen.getByText('Pipeline API')).toBeInTheDocument()
    expect(screen.getByText('Endpoint')).toBeInTheDocument()
    expect(screen.getByText('http://localhost:5055')).toBeInTheDocument()
    expect(screen.getByText('Active jobs')).toBeInTheDocument()
    expect(screen.getByText('Review / failed jobs')).toBeInTheDocument()
    expect(screen.getAllByText('1').length).toBeGreaterThanOrEqual(2)
  })

  it('shows the studio backend row when the host backend is offline', async () => {
    mockOfflineBackendFetch()
    seedStoredPipelineJobs()
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'Check Backend' }))

    const menu = await screen.findByRole('menu', { name: 'System status' })
    expect(within(menu).getByText('Studio backend')).toBeInTheDocument()
    expect(within(menu).getByText('OFFLINE')).toBeInTheDocument()
    expect(within(menu).getByText('Pipeline API')).toBeInTheDocument()
  })

  it('toggles the backend status popover from the Check Backend button', async () => {
    mockHealthFetch()
    render(<App />)

    const statusButton = await screen.findByRole('button', { name: 'Check Backend' })
    fireEvent.click(statusButton)
    expect(await screen.findByRole('menu', { name: 'System status' })).toBeInTheDocument()

    fireEvent.click(statusButton)
    expect(screen.queryByRole('menu', { name: 'System status' })).not.toBeInTheDocument()
  })

  it('closes the backend status popover on outside click', async () => {
    mockHealthFetch()
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'Check Backend' }))
    expect(await screen.findByRole('menu', { name: 'System status' })).toBeInTheDocument()

    fireEvent.mouseDown(document.body)
    expect(screen.queryByRole('menu', { name: 'System status' })).not.toBeInTheDocument()
  })

  it('keeps backend status popover positioning in base CSS', () => {
    const css = readFileSync('src/styles.css', 'utf8')
    const baseCss = css.slice(0, css.indexOf('@media (max-width: 1050px)'))

    expect(baseCss).toContain('.status-dropdown-menu')
    expect(baseCss).toContain('position: absolute')
    expect(baseCss).toContain('top: calc(100% + 0.5rem)')
    expect(baseCss).toContain('right: 0')
  })

  it('keeps the Reactour close button compact through a scoped CSS override', () => {
    const css = readFileSync('src/styles.css', 'utf8')

    expect(css).toContain('.studio-tour-popover .reactour__close-button')
    expect(css).toContain('width: 1.75rem !important')
    expect(css).toContain('width: 0.875rem !important')
  })

  it('applies host theme notifications to the document theme', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    await screen.findByLabelText('Browse Scan Source')
    expect(document.documentElement.dataset.theme).toBe('light')

    window.dispatchEvent(new CustomEvent('scanToBimHostNotification', {
      detail: {
        schema_version: '1.0',
        type: 'theme_changed',
        payload: {
          theme: 'dark',
        },
      },
    }))

    await waitFor(() => expect(document.documentElement.dataset.theme).toBe('dark'))
    expect(document.body.dataset.theme).toBe('dark')
  })
})
