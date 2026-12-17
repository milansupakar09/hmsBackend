import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'

// In development every /api call is forwarded to the HMS API, so the browser only
// talks to the Vite server (no CORS setup needed). Change the target with HMS_API_URL in .env.local.
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  const api = 'http://3.106.184.124:5000/' || 'http://localhost:5055'
  return {
    plugins: [react()],
    server: {
      port: 5173,
      proxy: { '/api': { target: api, changeOrigin: true } },
    },
  }
})
