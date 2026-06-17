import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import '@fontsource/inter/latin-400.css'
import '@fontsource/inter/latin-500.css'
import '@fontsource/inter/latin-600.css'
import './styles.css'
import App from './App.tsx'
import { canPostToRevitHost } from './bridge/revitHostBridge.ts'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)

function notifyHostWhenStudioShellPaints() {
  if (!canPostToRevitHost()) {
    return
  }

  window.requestAnimationFrame(() => {
    window.requestAnimationFrame(() => {
      window.chrome?.webview?.postMessage({
        schema_version: '1.0',
        type: 'studio_shell_ready',
        payload: {},
      })
    })
  })
}

notifyHostWhenStudioShellPaints()
