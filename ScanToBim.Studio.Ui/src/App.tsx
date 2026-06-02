import { BrowserRouter, HashRouter, Navigate, Route, Routes } from 'react-router-dom'
import {
  BridgePage,
  ExportPage,
  ImportPage,
  MappingPage,
  ProcessingPage,
  ReviewPage,
  ViewerPage,
} from './pages/StudioPages.tsx'
import { StudioStateProvider } from './state/StudioState.tsx'

export default function App() {
  const isDesktopShell =
    window.location.protocol === 'file:' || new URLSearchParams(window.location.search).has('desktop')
  const Router = isDesktopShell ? HashRouter : BrowserRouter

  return (
    <Router>
      <StudioStateProvider>
        <Routes>
          <Route path="/import" element={<ImportPage />} />
          <Route path="/workspace" element={<ViewerPage mode="classified" workspace />} />
          <Route path="/viewer/raw/:roomId" element={<ViewerPage mode="raw" />} />
          <Route path="/viewer/segmented/:roomId" element={<ViewerPage mode="segmented" />} />
          <Route path="/viewer/classified/:roomId" element={<ViewerPage mode="classified" />} />
          <Route path="/processing/:roomId" element={<ProcessingPage />} />
          <Route path="/review" element={<ReviewPage />} />
          <Route path="/mapping" element={<MappingPage />} />
          <Route path="/export" element={<ExportPage />} />
          <Route path="/bridge" element={<BridgePage />} />
          <Route path="*" element={<Navigate replace to="/workspace" />} />
        </Routes>
      </StudioStateProvider>
    </Router>
  )
}
