import { readFileSync } from 'node:fs'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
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

beforeEach(() => {
  window.localStorage.clear()
})

afterEach(() => {
  cleanup()
  vi.restoreAllMocks()
  window.history.pushState({}, '', '/')
})

describe('Studio navigation and mock actions', () => {
  it('navigates between operational screens', async () => {
    mockHealthFetch()
    seedStoredRoom()
    window.history.pushState({}, '', '/review')
    render(<App />)

    expect(await screen.findByText('Review BIM Candidates')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('link', { name: 'Import Scan' }))
    expect(window.location.pathname).toBe('/import')
  })

  it('does not create backend jobs when saving review decisions or drawing', async () => {
    const fetchSpy = mockHealthFetch()
    seedStoredRoom()
    window.history.pushState({}, '', '/review')
    render(<App />)

    expect((await screen.findAllByRole('button', { name: 'Save Review Decisions' })).length).toBeGreaterThan(0)
    expect(screen.getByRole('button', { name: 'Create Revit Elements' })).toBeInTheDocument()

    expect(fetchSpy.mock.calls.some(([input]) => String(input).includes('/v1/jobs'))).toBe(false)
  })

  it('assigns a local XYZ file on the import screen without creating a job', async () => {
    const fetchSpy = mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    const file = new File(['0 0 0\n1 1 1'], 'survey-room.xyz', { type: 'text/plain' })
    fireEvent.change(screen.getByLabelText('Browse XYZ / TXT'), { target: { files: [file] } })

    expect(await screen.findByText('survey-room.xyz')).toBeInTheDocument()
    expect(screen.getByText('Ready for local preview')).toBeInTheDocument()
    expect(fetchSpy.mock.calls.some(([input]) => String(input).includes('/v1/jobs'))).toBe(false)
  })

  it('shows the walkthrough launcher while keeping import usable', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    expect(await screen.findByRole('button', { name: 'Walkthrough' })).toBeInTheDocument()
    expect(screen.getByLabelText('Browse XYZ / TXT')).toBeInTheDocument()
  })

  it('opens the walkthrough from the top bar', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'Walkthrough' }))

    expect(await screen.findByText(/Start in Input/i)).toBeInTheDocument()
    expect(window.location.pathname).toBe('/import')
  })

  it('seeds the Stanford conference room demo when the walkthrough starts empty', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'Walkthrough' }))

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

  it('does not show the backend status control in the top bar', async () => {
    mockHealthFetch()
    render(<App />)

    expect(await screen.findByText('SCAN-TO-BIM')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Check backend status' })).not.toBeInTheDocument()
    expect(screen.queryByText('BACKEND CONNECTED')).not.toBeInTheDocument()
  })

  it('keeps the Reactour close button compact through a scoped CSS override', () => {
    const css = readFileSync('src/styles.css', 'utf8')

    expect(css).toContain('.studio-tour-popover .reactour__close-button')
    expect(css).toContain('width: 1.75rem !important')
    expect(css).toContain('width: 0.875rem !important')
  })
})
