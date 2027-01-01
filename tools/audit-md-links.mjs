// Validates relative markdown links across README.md and docs/*.md (B-486).
// Usage: node tools/audit-md-links.mjs
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const files = [path.join(repoRoot, 'README.md')];
for (const entry of fs.readdirSync(path.join(repoRoot, 'docs'))) {
    if (entry.endsWith('.md')) files.push(path.join(repoRoot, 'docs', entry));
}

const broken = [];
for (const file of files) {
    const text = fs.readFileSync(file, 'utf8');
    const dir = path.dirname(file);
    for (const m of text.matchAll(/\[[^\]]+\]\(([^)#\s]+)(?:#[^)]*)?\)/g)) {
        const target = m[1];
        if (/^(?:https?:|mailto:|file:|data:)/i.test(target)) continue;
        const resolved = target.startsWith('/')
            ? path.join(repoRoot, 'src/BoardGames.App/wwwroot', target, target.endsWith('/') ? 'index.html' : '')
            : path.resolve(dir, target);
        if (!fs.existsSync(resolved)) {
            broken.push(`${path.relative(repoRoot, file)} -> ${target}`);
        }
    }
}

console.log(`Checked markdown links across ${files.length} files.`);
if (broken.length > 0) {
    console.error(`Broken internal links (${broken.length}):\n- ${broken.join('\n- ')}`);
    process.exit(1);
}
console.log('All internal markdown links resolve cleanly.');
