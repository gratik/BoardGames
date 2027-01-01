// Benchmarks Babylon.js WebGL2 / WebGPU frame times across 3 heavy 3D scenes (B-021).
// Usage: node tools/benchmark-3d.mjs [baseUrl]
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

const SCENES = [
    ['electromech', 'claw-crane'],
    ['electromech', 'penny-pusher'],
    ['sky', 'orrery-planets'],
];

const browser = await chromium.launch({
    channel: process.env.BROWSER_CHANNEL ?? (process.platform === 'win32' ? 'msedge' : undefined),
    args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'],
});
try {
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
    for (const [shelf, id] of SCENES) {
        await page.goto(`${site}/${shelf}/index.html?game=${id}&embed=1`, { waitUntil: 'domcontentloaded' });
        await page.waitForTimeout(2200);
        const res = await page.evaluate(async () => {
            const gpu = typeof navigator.gpu?.requestAdapter === 'function'
                ? Boolean(await navigator.gpu.requestAdapter().catch(() => null))
                : false;
            const canvas = document.querySelector('canvas');
            const gl = canvas?.getContext('webgl2') || canvas?.getContext('webgl');
            const renderer = gl ? gl.getParameter(gl.RENDERER) : 'none';
            const frames = [];
            let last = performance.now();
            await new Promise((resolve) => {
                let count = 0;
                const tick = (now) => {
                    frames.push(now - last);
                    last = now;
                    if (++count >= 30) resolve();
                    else requestAnimationFrame(tick);
                };
                requestAnimationFrame(tick);
            });
            frames.shift();
            const avg = frames.reduce((a, b) => a + b, 0) / frames.length;
            const sorted = [...frames].sort((a, b) => a - b);
            const p95 = sorted[Math.floor(sorted.length * 0.95)];
            return { webgpu: gpu, renderer, avgMs: +avg.toFixed(1), p95Ms: +p95.toFixed(1), fps: +(1000 / avg).toFixed(1) };
        });
        console.log(`${shelf}/${id}: ${res.avgMs} ms avg (p95 ${res.p95Ms} ms, ~${res.fps} FPS) | WebGPU=${res.webgpu} | ${res.renderer}`);
    }
} finally {
    await browser.close();
    server?.close();
}
