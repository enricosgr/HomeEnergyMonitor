import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// In dev, proxy API + SignalR to the ASP.NET Core backend.
export default defineConfig({
  plugins: [react()],
  build: { outDir: '../src/EnergyMonitor.Api/wwwroot', emptyOutDir: true, chunkSizeWarningLimit: 1500 },
  server: {
    proxy: {
      '/api': 'http://127.0.0.1:5080',
      '/hubs': { target: 'http://127.0.0.1:5080', ws: true },
    },
  },
})
