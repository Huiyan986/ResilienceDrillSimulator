import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';

// https://vitejs.dev/config/
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const apiTarget = env.VITE_API_TARGET || 'http://localhost:8081';

  return {
    plugins: [react()],
    // Relative base so the built assets resolve correctly when served from wwwroot.
    base: './',
    build: {
      // Emit the production build straight into the ASP.NET static files folder.
      outDir: '../wwwroot',
      emptyOutDir: true,
      // Deterministic (non-hashed) filenames so the .NET static Content glob always
      // matches the same files and they get packaged into the SF Code package.
      rollupOptions: {
        output: {
          entryFileNames: 'assets/index.js',
          chunkFileNames: 'assets/[name].js',
          assetFileNames: 'assets/index.[ext]',
        },
      },
    },
    server: {
      port: 5173,
      proxy: {
        // Forward API + health calls to the running FrontendService during development.
        '/api': {
          target: apiTarget,
          changeOrigin: true,
        },
        '/health': {
          target: apiTarget,
          changeOrigin: true,
        },
      },
    },
  };
});
