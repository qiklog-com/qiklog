import { fileURLToPath } from 'node:url';
import { defineConfig } from 'astro/config';
import react from '@astrojs/react';
import tailwindcss from '@tailwindcss/vite';
import { qiklogTheme, qiklogUrls } from './src/lib/shiki-theme.mjs';

export default defineConfig({
  site: 'https://www.qiklog.com',
  compressHTML: true,
  integrations: [react()],
  markdown: {
    shikiConfig: { theme: qiklogTheme, transformers: [qiklogUrls] },
  },
  vite: {
    plugins: [tailwindcss()],
    resolve: {
      alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
    },
  },
});
