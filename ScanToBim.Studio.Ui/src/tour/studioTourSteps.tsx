import type { StepType } from '@reactour/tour'
import type { NavigateFunction } from 'react-router-dom'

export type StudioTourRoute = 'import' | 'workspace' | 'processing' | 'segmented' | 'classified' | 'review'

export interface StudioTourStep extends StepType {
  route: StudioTourRoute
}

function routePath(route: StudioTourRoute, roomId: string) {
  switch (route) {
    case 'import':
      return '/import'
    case 'workspace':
      return roomId ? `/workspace/${roomId}` : '/workspace'
    case 'processing':
      return roomId ? `/processing/${roomId}` : '/workspace'
    case 'segmented':
      return roomId ? `/viewer/segmented/${roomId}` : '/workspace'
    case 'classified':
      return roomId ? `/viewer/classified/${roomId}` : '/workspace'
    case 'review':
      return roomId ? `/review/${roomId}` : '/review'
  }
}

export function navigateForTourStep(navigate: NavigateFunction, step: StudioTourStep, roomId: string) {
  navigate(routePath(step.route, roomId))
}

export function createStudioTourSteps(): StudioTourStep[] {
  return [
    {
      selector: '[data-tour="input-tab"]',
      route: 'import',
      content: 'Start in Input. This is where local point clouds enter the Scan-to-BIM workflow.',
      position: 'right',
    },
    {
      selector: '[data-tour="add-folder"]',
      route: 'import',
      content: 'Add a folder for the scan area, then name it after the area you are importing.',
      position: 'right',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="folder-name"]',
      route: 'import',
      content: 'Use the folder name to group scans by area before processing.',
      position: 'right',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="import-dropzone"]',
      route: 'import',
      content: 'Drop the point cloud here, or browse for an XYZ, TXT, or E57 source in this build.',
      position: 'bottom',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="folder-select"]',
      route: 'import',
      content: 'Confirm the folder assignment before previewing the raw scan.',
      position: 'left',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="preview-raw"]',
      route: 'import',
      content: 'Continue with local preview for XYZ/TXT, or send E57 directly into backend processing.',
      position: 'top',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="workspace-tab"]',
      route: 'workspace',
      content: 'The Workspace tab is where you inspect the raw scan and start AI-assisted processing.',
      position: 'right',
    },
    {
      selector: '[data-tour="raw-viewer"]',
      route: 'workspace',
      content: 'The raw point cloud appears in this viewport. Use the viewer controls to inspect the scan before processing.',
      position: 'top',
    },
    {
      selector: '[data-tour="view-gizmo"]',
      route: 'workspace',
      content: 'Use the orientation gizmo to rotate or snap the view while checking the scan.',
      position: 'left',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="ai-chat"]',
      route: 'workspace',
      content: 'The AI panel can process the whole scene or respond to specific modeling instructions.',
      position: 'left',
    },
    {
      selector: '[data-tour="process-chip"]',
      route: 'workspace',
      content: 'Process entire scene starts the default full-scene pipeline.',
      position: 'top',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="chat-input"]',
      route: 'workspace',
      content: 'For specific instructions, type here. The AI may ask for confirmation before processing.',
      position: 'top',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="processing-modal"]',
      route: 'processing',
      content: 'Processing status appears here while the deterministic pipeline creates segmented, classified, and Revit handoff artifacts.',
      position: 'center',
    },
    {
      selector: '[data-tour="open-segmented"]',
      route: 'processing',
      content: 'When processing is finished, open the segmented preview.',
      position: 'top',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="segmented-preview-heading"]',
      route: 'segmented',
      content: 'Segmented Elements shows the separated geometry candidates produced by the pipeline.',
      position: ({ windowWidth }) => [Math.min(Math.max(windowWidth * 0.28, 320), 560), 84],
      stepInteraction: true,
    },
    {
      selector: '[data-tour="classified-tab"]',
      route: 'classified',
      content: 'Classified Elements shows the semantic labels used for Revit element creation.',
      position: 'bottom',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="color-index"]',
      route: 'classified',
      content: 'Open the color index to read what each classified color means.',
      position: 'left',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="review-tab"]',
      route: 'review',
      content: 'Review BIM is the quality gate before drawing Revit elements.',
      position: 'right',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="review-table"]',
      route: 'review',
      content: 'Review low-confidence or review-required elements here.',
      position: 'left',
    },
    {
      selector: '[data-tour="review-checkbox"]',
      route: 'review',
      content: 'Use checkboxes to approve classifications that are already correct.',
      position: 'left',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="review-classify-select"]',
      route: 'review',
      content: 'Use the classification menu when an element needs a different label.',
      position: 'left',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="save-review"]',
      route: 'review',
      content: 'Save Review Decisions writes the reviewed normalized shell plan required before drawing.',
      position: 'bottom',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="add-draw-queue"]',
      route: 'review',
      content: 'Add to Draw Queue stores this reviewed room for project-level continuity resolution.',
      position: 'bottom',
      stepInteraction: true,
    },
    {
      selector: '[data-tour="resolve-draw-queue"]',
      route: 'review',
      content: 'Resolve and Draw Queue normalizes queued rooms together, then sends the resolved plan to Revit.',
      position: 'bottom',
      stepInteraction: true,
    },
  ]
}
