import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// export default defineConfig({
//   plugins: [react()],  
//   server: { port: 5173, proxy: {'/api': 'https://localhost:7097'}},
//   build: { outDir: '../backend/wwwroot', emptyOutDir: true}  
// })

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'https://localhost:7097',
        changeOrigin: true,
        secure: false,
      },
    },
  },
  build: {
    outDir: '../backend/wwwroot',
    emptyOutDir: true,
  },
});