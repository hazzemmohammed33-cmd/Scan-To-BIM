import { useEffect } from 'react'
import { BrowserRouter, HashRouter, Navigate, Route, Routes } from 'react-router-dom'
import {
  ImportPage,
  ProcessingPage,
  ReviewPage,
  ViewerPage,
} from './pages/StudioPages.tsx'
import { addHostNotificationListener } from './bridge/revitHostBridge.ts'
import type { HostNotification } from './domain/models.ts'
import { StudioStateProvider } from './state/StudioState.tsx'
import { StudioTourProvider } from './tour/StudioTourProvider.tsx'

export default function App() {
  const isDesktopShell =
    window.location.protocol === 'file:' || new URLSearchParams(window.location.search).has('desktop')
  const Router = isDesktopShell ? HashRouter : BrowserRouter

  useEffect(() => {
    const applyTheme = (theme: string) => {
      const nextTheme = theme === 'dark' ? 'dark' : 'light'
      document.documentElement.dataset.theme = nextTheme
      document.body.dataset.theme = nextTheme
    }

    applyTheme('light')

    return addHostNotificationListener((notification: HostNotification) => {
      if (notification.type !== 'theme_changed') {
        return
      }

      const theme = String(notification.payload.theme ?? 'light')
      applyTheme(theme)
    })
  }, [])

  return (
    <Router>
      <StudioStateProvider>
        <StudioTourProvider>
          <Routes>
          <Route path="/import" element={<ImportPage />} />
          <Route path="/workspace/:roomId" element={<ViewerPage mode="raw" workspace />} />
          <Route path="/workspace" element={<ViewerPage mode="raw" workspace />} />
          <Route path="/viewer/raw/:roomId" element={<ViewerPage mode="raw" />} />
          <Route path="/viewer/segmented/:roomId" element={<ViewerPage mode="segmented" />} />
          <Route path="/viewer/classified/:roomId" element={<ViewerPage mode="classified" />} />
          <Route path="/processing/:roomId" element={<ProcessingPage />} />
          <Route path="/review/:roomId" element={<ReviewPage />} />
          <Route path="/review" element={<ReviewPage />} />
          <Route path="*" element={<Navigate replace to="/workspace" />} />
        </Routes>
        </StudioTourProvider>
      </StudioStateProvider>
    </Router>
  )
}
