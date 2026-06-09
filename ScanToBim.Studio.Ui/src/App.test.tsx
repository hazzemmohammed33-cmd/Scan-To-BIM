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

afterEach(() => {
  cleanup()
  vi.restoreAllMocks()
  window.history.pushState({}, '', '/')
})

describe('Studio navigation and mock actions', () => {
  it('navigates between operational screens', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/review')
    render(<App />)

    expect(await screen.findByText('Review BIM Candidates')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('link', { name: 'Import Scan' }))
    expect(window.location.pathname).toBe('/import')
  })

  it('does not create backend jobs when saving review decisions or drawing', async () => {
    const fetchSpy = mockHealthFetch()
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

  it('shows AI-unavailable fallback warning before processing while keeping import usable', async () => {
    mockHealthFetch()
    window.history.pushState({}, '', '/import')
    render(<App />)

    expect(await screen.findByLabelText('AI planner unavailable')).toBeInTheDocument()
    expect(screen.getByText('AI planner unavailable')).toBeInTheDocument()
    expect(screen.getByText(/deterministic review-only fallback/i)).toBeInTheDocument()
    expect(screen.getByLabelText('Browse XYZ / TXT')).toBeInTheDocument()
  })

  it('does not show the backend status control in the top bar', async () => {
    mockHealthFetch()
    render(<App />)

    expect(await screen.findByText('SCAN-TO-BIM')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Check backend status' })).not.toBeInTheDocument()
    expect(screen.queryByText('BACKEND CONNECTED')).not.toBeInTheDocument()
  })
})
