/**
 * The install-qiklog skill, read at build time from the files people download, so the page
 * always shows what is in the ZIP. `make pack-skill` copies them from qiklog-com/claude-plugin.
 */
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

const read = (path: string): string =>
  readFileSync(join(process.cwd(), 'public/skills/install-qiklog', path), 'utf8');

const skillMd = read('SKILL.md');
const version = skillMd.match(/^  version: "([\d.]+)"$/m)?.[1];
if (!version) throw new Error('public/skills/install-qiklog/SKILL.md has no version');

const base = `install-qiklog-v${version}`;

export const skill = {
  version,
  zipName: `${base}.zip`,
  zip: `/skills/${base}.zip`,
  skillFile: `/skills/${base}.skill`,
  source: 'https://github.com/qiklog-com/claude-plugin/tree/main/plugins/qiklog/skills/install-qiklog',
  skillMd,
  references: ['references/server.md', 'references/browser.md', 'references/database.md'].map((name) => ({
    name,
    text: read(name),
  })),
};

export const skillParts = [
  { name: 'Server', text: 'Sends your ILogger or Serilog lines to a log link.' },
  { name: 'Browser', text: 'Adds one script tag that gives each request an ID and logs it.' },
  { name: 'Database', text: 'Sends the SQL that EF Core runs, with the same ID. Works with Azure SQL.' },
];
