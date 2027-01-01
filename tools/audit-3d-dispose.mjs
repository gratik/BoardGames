// Static 3D dispose() leak audit: verifies every *3d.js scene module exposes dispose() cleanup (B-042).
import fs from 'node:fs';
import path from 'node:path';

const root = path.resolve('src/BoardGames.App/wwwroot');
const missing = [];
let checked = 0;

function walk(dir) {
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
        const full = path.join(dir, entry.name);
        if (entry.isDirectory()) {
            if (entry.name === 'lib') continue;
            walk(full);
        } else if (entry.name.endsWith('3d.js')) {
            const src = fs.readFileSync(full, 'utf8');
            if (!/createEMScene|BABYLON|new\s+\w+\.Engine/.test(src)) continue; // skip pure 2D helpers
            checked++;
            if (!/\bdispose\s*\(/.test(src)) missing.push(path.relative(root, full));
        }
    }
}

walk(root);
console.log(`Checked ${checked} *3d.js modules.`);
if (missing.length > 0) {
    console.error(`Missing dispose() in: ${missing.join(', ')}`);
    process.exit(1);
}
console.log('All *3d.js modules define dispose().');
