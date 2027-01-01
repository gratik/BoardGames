// Captures visual regression baseline PNG screenshots for 10 flagship 3D cabinets (B-045).
// Usage: node tools/capture-3d-baselines.mjs [baseUrl]
import http from 'node:http';
import { mkdir, writeFile } from 'node:fs/promises';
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

const MIME = {
    '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.mjs': 'text/javascript; charset=utf-8',
    '.css': 'text/css; charset=utf-8', '.json': 'application/json', '.svg': 'image/svg+xml',
    '.png': 'image/png', '.webp': 'image/webp', '.wasm': 'application/wasm',
};

let server = null;
let site = process.argv[2];
if (!site) {
    server = http.createServer((req, res) => {
        const clean = decodeURIComponent((req.url || '/').split('?')[0]);
        let fp = path.join(webRoot, clean);
        if (fs.existsSync(fp) && fs.statSync(fp).isDirectory()) fp = path.join(fp, 'index.html');
        if (!fs.existsSync(fp)) { res.writeHead(404); res.end(); return; }
        res.writeHead(200, { 'Content-Type': MIME[path.extname(fp)] || 'application/octet-stream' });
        fs.createReadStream(fp).pipe(res);
    });
    await new Promise((r) => server.listen(0, '127.0.0.1', r));
    site = `http://127.0.0.1:${server.address().port}`;
}

const outDir = path.join(repoRoot, 'tests/visual-baselines/3d');
await mkdir(outDir, { recursive: true });

const FLAGSHIP = [
    ['electromech', 'claw-crane', '.em-stage canvas'],
    ['electromech', 'penny-pusher', '.em-stage canvas'],
    ['electromech', 'pinball-mini', '.em-stage canvas'],
    ['sky', 'orrery-planets', '.sky-stage canvas'],
    ['scripts', 'cuneiform-clay', '.sc-stage canvas'],
    ['clocks', 'sundial-arc', '.ck-stage canvas'],
    ['parlour', 'crokinole', '.pl-stage canvas'],
    ['sports', 'table-golf', '.sp-stage canvas'],
    ['micro8', 'star-courier', '.m8-stage canvas'],
    ['vectrex', 'star-sapper', '#screen'],
];

const browser = await chromium.launch({
    channel: process.env.BROWSER_CHANNEL ?? (process.platform === 'win32' ? 'msedge' : undefined),
    args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'],
});
try {
    const page = await browser.newPage({ viewport: { width: 960, height: 720 } });
    for (const [shelf, id, selector] of FLAGSHIP) {
        await page.goto(`${site}/${shelf}/index.html?game=${id}&embed=1`, { waitUntil: 'domcontentloaded' });
        await page.waitForTimeout(1800);
        await page.evaluate(() => document.querySelectorAll('.em3d-orbit-hud').forEach((el) => { el.style.display = 'none'; }));
        let loc = page.locator(selector).first();
        if (await loc.count() === 0) loc = page.locator('canvas').first();
        if (await loc.count() === 0) {
            console.log(`SKIP ${shelf}/${id}: no canvas/selector found`);
            continue;
        }
        const buf = await loc.screenshot();
        await writeFile(path.join(outDir, `${id}.png`), buf);
        console.log(`SAVED ${id}.png (${(buf.length / 1024).toFixed(1)} KB)`);
    }
} finally {
    await browser.close();
    server?.close();
}
