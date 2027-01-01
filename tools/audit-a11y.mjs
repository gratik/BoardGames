// Automated accessibility & HTML landmark audit across all 27 standalone shelf pages (B-423).
// Checks: lang="en", <meta charset="utf-8">, non-empty <title>, <main> landmark, and viewport meta tag.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const webRoot = path.join(repoRoot, 'src/BoardGames.App/wwwroot');

const SHELVES = [
    'handhelds', 'tabletops', 'vectrex', 'electromech',
    'logic', 'parlour', 'paper', 'synth', 'classics', 'sports', 'puzzles', 'micro',
    'reflex', 'cipher', 'science', 'carnival', 'nav', 'terminal', 'studio',
    'atlas', 'theory', 'clocks', 'craft', 'scripts', 'sky', 'micro8', 'textadv',
];

const issues = [];
for (const shelf of SHELVES) {
    const file = path.join(webRoot, shelf, 'index.html');
    if (!fs.existsSync(file)) { issues.push(`${shelf}: missing index.html`); continue; }
    const html = fs.readFileSync(file, 'utf8');
    if (!/<html[^>]*\blang="en"/i.test(html)) issues.push(`${shelf}: missing lang="en"`);
    if (!/<meta[^>]*charset="utf-8"/i.test(html)) issues.push(`${shelf}: missing UTF-8 charset`);
    if (!/<title>[^<]+<\/title>/i.test(html)) issues.push(`${shelf}: missing/empty <title>`);
    if (!/<main\b/i.test(html)) issues.push(`${shelf}: missing <main> landmark`);
    if (!/name="viewport"/i.test(html)) issues.push(`${shelf}: missing viewport meta`);
}

console.log(`Audited ${SHELVES.length} standalone shelf pages.`);
if (issues.length > 0) {
    console.error(`Accessibility audit issues (${issues.length}):\n- ${issues.join('\n- ')}`);
    process.exit(1);
}
console.log('All 27/27 standalone shelf pages pass baseline landmark, lang, charset, title, and viewport checks.');
