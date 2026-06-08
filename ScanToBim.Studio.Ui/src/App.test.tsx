import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App.tsx'

function mockHealthFetch() {
  return vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
    const url = input instanceof Request ? input.url : String(input)
    if (url.endsWith('/health/ready')) {
      return new Response(JSON.stringify({ status: 'ready' }), { status: 200 })
    }

    throw new Error(`Unexpected backend call in this test: ${url}`)
  })
}

function mockOfflineHealthFetch() {
  return vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
    const url = input instanceof Request ? input.url : String(input)
    if (url.endsWith('/health/ready')) {
      throw new Error('Pipeline API unavailable')
    }

    throw new Error(`Unexpected backend call in this test: ${url}`)
  })
}

afterEach(() => {
  cleanup()
  vi.restoreAllMocks()
  window.history.pushState({}, '', '/')
})

describe('Studio navigation and mock actions', () => {
  it('navigates between operational screens', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/mapping')
    render(<App />)

    expect(await screen.findByText('Element Classification Mapping')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('link', { name: 'Export' }))
    expect(await screen.findByText('Prepare BIM Handoff')).toBeInTheDocument()
  })

  it('does not create backend jobs when preparing export or using the bridge mock', async () => {
    const fetchSpy = mockHealthFetch()
    window.history.pushState({}, '', '/export')
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'Download IFC' }))
    fireEvent.click(screen.getByRole('link', { name: 'Revit Bridge' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Create Revit Elements' }))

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

  it('shows AI-unavailable fallback warning before processing while keeping import usable', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    expect(await screen.findByLabelText('AI planner unavailable')).toBeInTheDocument()
    expect(screen.getByText('AI planner unavailable')).toBeInTheDocument()
    expect(screen.getByText(/deterministic review-only fallback/i)).toBeInTheDocument()
    expect(screen.getByLabelText('Browse XYZ / TXT')).toBeInTheDocument()
  })

  it('presents connected host and service readiness in the status popover', async () => {
    mockHealthFetch()
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'Check backend status' }))

    expect((await screen.findAllByText('BACKEND CONNECTED')).length).toBeGreaterThanOrEqual(1)
    expect(screen.getByText('Studio UI')).toBeInTheDocument()
    expect(screen.getByText('Pipeline API')).toBeInTheDocument()
    expect(screen.getByText('AI planner')).toBeInTheDocument()
    expect(screen.getByText('FALLBACK')).toBeInTheDocument()
  })

  it('presents local recovery status when the backend is unavailable', async () => {
    mockOfflineHealthFetch()
    render(<App />)

    fireEvent.click(await screen.findByRole('button', { name: 'Check backend status' }))

    expect((await screen.findAllByText('LOCAL PREVIEW')).length).toBeGreaterThanOrEqual(1)
    expect(screen.getByText('NOT RUNNING')).toBeInTheDocument()
    expect(screen.getByText(/preview local XYZ data without the API/i)).toBeInTheDocument()
  })
})
