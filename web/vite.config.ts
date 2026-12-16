import { resolve } from 'path';
import { defineConfig } from 'vite';
import { relicFuRelayPlugin } from './viteRelayPlugin';

export default defineConfig({
  base: './',
  plugins: [relicFuRelayPlugin()],
  server: {
    port: 5173,
    host: true,
  },
  preview: {
    port: 4173,
    host: true,
  },
  build: {
    outDir: 'dist',
    sourcemap: false,
    rollupOptions: {
      input: {
        main: resolve(__dirname, 'index.html'),
        controller: resolve(__dirname, 'controller.html'),
      },
    },
  },
});
