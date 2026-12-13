// Publishes the browser bundle to qiklog.com: www/public/embed/v0/.
// Pages load it from there until it is on npm, where jsDelivr and unpkg serve the same files.
// The output is committed, so the site builds without building this package. CI checks
// that it matches the source.
import { cpSync, mkdirSync, readFileSync, readdirSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const from = join(root, 'core/dist/qiklog-embed');
const { version } = JSON.parse(readFileSync(join(root, 'core/package.json'), 'utf8'));
// The address carries the major version, so a breaking change never reaches existing pages.
const to = join(root, '../../www/public/embed', `v${version.split('.')[0]}`);

rmSync(to, { recursive: true, force: true });
mkdirSync(to, { recursive: true });
for (const file of readdirSync(from).filter((name) => name.endsWith('.js'))) cpSync(join(from, file), join(to, file));
console.log(`copied ${readdirSync(to).length} files to ${to}`);
