
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig, loadEnv } from 'vite'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  const GATEWAY = env.VITE_GATEWAY_URL || 'https://localhost:7285'

  return {
    plugins: [react(), tailwindcss()],
    server: {
      proxy: {
        '/graphql': {
          target: GATEWAY,
          changeOrigin: true,
          ws: true,
          secure: false,
        },
      },
    },
  }
})
