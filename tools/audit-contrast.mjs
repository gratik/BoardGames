// Verifies WCAG AA (>= 4.5:1) contrast on dark arcade shelf chip badges (B-408).
// Usage: node tools/audit-contrast.mjs
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const css = fs.readFileSync(path.join(repoRoot, 'src/BoardGames.App/Components/Layout/ArcadeCabinet.razor.css'), 'utf8');

function lum([r, g, b]) {
    const s = [r, g, b].map((v) => {
        const c = v / 255;
        return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
    });
    return 0.2126 * s[0] + 0.7152 * s[1] + 0.0722 * s[2];
}
function hexRgb(h) {
    const x = h.replace('#', '');
    return [parseInt(x.slice(0, 2), 16), parseInt(x.slice(2, 4), 16), parseInt(x.slice(4, 6), 16)];
}
function ratio(a, b) {
    const [l1, l2] = [lum(a), lum(b)].sort((x, y) => y - x);
    return (l1 + 0.05) / (l2 + 0.05);
}

const matches = [...css.matchAll(/\.cab-chip-([a-z0-9]+)\s*\{\s*background:\s*rgba\((\d+),\s*(\d+),\s*(\d+),[^)]+\);\s*color:\s*(#[0-9a-f]{6})/gi)];
const failed = [];
for (const [, name, r, g, b, fg] of matches) {
    const cr = ratio([+r, +g, +b], hexRgb(fg));
    console.log(`${cr >= 4.5 ? 'PASS' : 'FAIL'} .cab-chip-${name}  contrast=${cr.toFixed(2)}:1`);
    if (cr < 4.5) failed.push(`${name} (${cr.toFixed(2)}:1)`);
}
if (matches.length === 0 || failed.length > 0) {
    console.error(`WCAG contrast audit failed: ${failed.join(', ') || 'no badges matched'}`);
    process.exit(1);
}
console.log(`All ${matches.length}/${matches.length} arcade chip badges meet WCAG AA (>= 4.5:1).`);
