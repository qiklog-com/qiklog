import { defineConfig } from 'astro/config';
import { qiklogTheme, qiklogUrls } from './src/lib/shiki-theme.mjs';

export default defineConfig({
  site: 'https://www.qiklog.com',
  compressHTML: true,
  markdown: {
    shikiConfig: { theme: qiklogTheme, transformers: [qiklogUrls] },
  },
});
