// Audits standalone preview WebPs under wwwroot/images/previews/handhelds/ for missing, duplicate SHA-256, oversized (>120 KB), or orphaned files (B-498).
// Usage: node tools/audit-previews.mjs
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const webRoot = path.join(repoRoot, 'src/BoardGames.App/wwwroot');
const previewDir = path.join(webRoot, 'images/previews/handhelds');

const SHELVES = [
    'handhelds', 'tabletops', 'vectrex', 'electromech',
    'logic', 'parlour', 'paper', 'synth', 'classics', 'sports', 'puzzles', 'micro',
    'reflex', 'cipher', 'science', 'carnival', 'nav', 'terminal', 'studio',
    'atlas', 'theory', 'clocks', 'craft', 'scripts', 'sky', 'micro8', 'textadv',
];

const catalogIds = new Set();
const dupIds = [];
for (const shelf of SHELVES) {
    const gamesFile = path.join(webRoot, shelf, 'games.js');
    if (!fs.existsSync(gamesFile)) continue;
    const mod = await import(`file://${path.resolve(gamesFile).replace(/\\/g, '/')}`);
    for (const g of mod.GAMES ?? []) {
        if (catalogIds.has(g.id)) dupIds.push(`${shelf}:${g.id}`);
        catalogIds.add(g.id);
    }
}

const files = fs.readdirSync(previewDir).filter((f) => f.endsWith('.webp'));
const fileSet = new Set(files.map((f) => f.replace(/\.webp$/, '')));
const missing = [...catalogIds].filter((id) => !fileSet.has(id)).sort();
const orphaned = [...fileSet].filter((id) => !catalogIds.has(id)).sort();

const byHash = new Map();
const oversized = [];
for (const f of files) {
    const full = path.join(previewDir, f);
    const buf = fs.readFileSync(full);
    if (buf.length > 120 * 1024) oversized.push(`${f} (${(buf.length / 1024).toFixed(1)} KB)`);
    const hash = crypto.createHash('sha256').update(buf).digest('hex');
    if (!byHash.has(hash)) byHash.set(hash, []);
    byHash.get(hash).push(f);
}
const dupHashes = [...byHash.values()].filter((g) => g.length > 1);

console.log(`Catalog IDs: ${catalogIds.size} | Preview WebPs: ${files.length}`);
if (dupIds.length) console.log(`Duplicate IDs: ${dupIds.join(', ')}`);
if (missing.length) console.log(`Missing previews: ${missing.join(', ')}`);
if (orphaned.length) console.log(`Orphaned previews: ${orphaned.join(', ')}`);
if (oversized.length) console.log(`Oversized (>120 KB): ${oversized.join(', ')}`);
if (dupHashes.length) console.log(`Duplicate WebP hashes: ${dupHashes.map((g) => g.join(' == ')).join(' | ')}`);

if (dupIds.length || missing.length || orphaned.length || oversized.length || dupHashes.length) {
    process.exit(1);
}
console.log('Preview audit passed cleanly (0 missing, 0 orphaned, 0 duplicates, all <= 120 KB).');
