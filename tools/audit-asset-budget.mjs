// Audits authored JS/CSS asset size budget across wwwroot/ (excluding vendored lib/) (B-484).
// Usage: node tools/audit-asset-budget.mjs
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const webRoot = path.join(repoRoot, 'src/BoardGames.App/wwwroot');

let jsBytes = 0;
let cssBytes = 0;
let fileCount = 0;

function walk(dir) {
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
        const full = path.join(dir, entry.name);
        if (entry.isDirectory()) {
            if (entry.name === 'lib') continue;
            walk(full);
        } else if (entry.name.endsWith('.js') || entry.name.endsWith('.mjs')) {
            jsBytes += fs.statSync(full).size;
            fileCount++;
        } else if (entry.name.endsWith('.css')) {
            cssBytes += fs.statSync(full).size;
            fileCount++;
        }
    }
}

walk(webRoot);
const jsKb = (jsBytes / 1024).toFixed(1);
const cssKb = (cssBytes / 1024).toFixed(1);
const totalKb = ((jsBytes + cssBytes) / 1024).toFixed(1);
const BUDGET_KB = 5300; // +25% ceiling above 2027-01-01 baseline (4237.2 KB across 507 files, B-484)

console.log(`Authored assets (${fileCount} files): JS=${jsKb} KB | CSS=${cssKb} KB | Total=${totalKb} KB / ${BUDGET_KB} KB budget`);
if (jsBytes + cssBytes > BUDGET_KB * 1024) {
    console.error(`Asset budget exceeded: ${totalKb} KB > ${BUDGET_KB} KB`);
    process.exit(1);
}
console.log('Asset budget check passed cleanly.');
