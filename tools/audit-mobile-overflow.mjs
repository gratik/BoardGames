// Audits zero horizontal overflow (scrollWidth <= innerWidth) across all 27 standalone shelves on a 375x812 phone viewport (B-422).
// Usage: node tools/audit-mobile-overflow.mjs
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const webRoot = path.join(repoRoot, 'src/BoardGames.App/wwwroot');

const pwPath = path.join(repoRoot, 'tools/render-previews/node_modules/playwright-core/index.mjs');
if (!fs.existsSync(pwPath)) {
    console.error(`playwright-core not found at ${pwPath}.`);
    process.exit(1);
}
const { chromium } = await import(pathToFileURL(pwPath).href);

const SHELVES = [
    'handhelds', 'tabletops', 'vectrex', 'electromech',
    'logic', 'parlour', 'paper', 'synth', 'classics', 'sports', 'puzzles', 'micro',
    'reflex', 'cipher', 'science', 'carnival', 'nav', 'terminal', 'studio',
    'atlas', 'theory', 'clocks', 'craft', 'scripts', 'sky', 'micro8', 'textadv',
];

const MIME = {
    '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.mjs': 'text/javascript; charset=utf-8',
    '.css': 'text/css; charset=utf-8', '.json': 'application/json', '.svg': 'image/svg+xml',
    '.png': 'image/png', '.webp': 'image/webp', '.wasm': 'application/wasm',
};

const server = http.createServer((req, res) => {
    const clean = decodeURIComponent((req.url || '/').split('?')[0]);
    let filePath = path.join(webRoot, clean);
    if (fs.existsSync(filePath) && fs.statSync(filePath).isDirectory()) filePath = path.join(filePath, 'index.html');
    if (!fs.existsSync(filePath)) { res.writeHead(404); res.end('Not found'); return; }
    res.writeHead(200, { 'Content-Type': MIME[path.extname(filePath)] || 'application/octet-stream' });
    fs.createReadStream(filePath).pipe(res);
});

await new Promise((r) => server.listen(0, '127.0.0.1', r));
const port = server.address().port;

const browser = await chromium.launch({
    channel: process.env.BROWSER_CHANNEL ?? (process.platform === 'win32' ? 'msedge' : undefined),
    headless: true,
    args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'],
});
const page = await browser.newPage({ viewport: { width: 375, height: 812 } });
const failures = [];

for (const shelf of SHELVES) {
    await page.goto(`http://127.0.0.1:${port}/${shelf}/index.html`, { waitUntil: 'domcontentloaded' });
    await page.waitForTimeout(250);
    const { scrollWidth, innerWidth } = await page.evaluate(() => ({
        scrollWidth: document.documentElement.scrollWidth,
        innerWidth: window.innerWidth,
    }));
    const ok = scrollWidth <= innerWidth + 1;
    console.log(`${ok ? 'OK  ' : 'FAIL'} /${shelf}/  scrollWidth=${scrollWidth} innerWidth=${innerWidth}`);
    if (!ok) failures.push({ shelf, scrollWidth, innerWidth });
}

await browser.close();
server.close();
if (failures.length > 0) {
    console.error(`Horizontal overflow detected on ${failures.length} shelf(s): ${failures.map((f) => f.shelf).join(', ')}`);
    process.exit(1);
}
console.log(`All ${SHELVES.length}/${SHELVES.length} standalone shelves fit 375x812 with zero horizontal overflow.`);
