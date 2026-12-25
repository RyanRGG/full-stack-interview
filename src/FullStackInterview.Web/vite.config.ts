import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

const api = 'http://localhost:5080'

export default defineConfig({
  plugins: [react()],
  server: { port: 5173, strictPort: true, proxy: { '/api': api, '/health': api } },
  // The API serves the built app, so both share one origin.
  build: { outDir: '../FullStackInterview.Api/wwwroot', emptyOutDir: true },
  test: { environment: 'jsdom', include: ['src/**/*.test.{ts,tsx}', 'content-tests/*.test.ts'], setupFiles: './src/test-setup.ts' },
})
