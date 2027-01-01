import { createRequire } from 'node:module';
import { mkdir, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const repoRoot = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '../../../..');
const pwPath = path.join(repoRoot, 'tools/render-previews/node_modules/playwright-core/index.mjs');
const { chromium } = await import(pathToFileURL(pwPath).href);

const site = process.argv[2] ?? 'http://127.0.0.1:5234';
const shelf = process.argv[3] ?? 'parlour';
const selector = process.argv[4] ?? '.pl-stage canvas';
const bg = process.argv[5] ?? '#21140c';
const OUT = path.join(repoRoot, 'src/BoardGames.App/wwwroot/images/previews/handhelds');

await mkdir(OUT, { recursive: true });
const browser = await chromium.launch({
    channel: process.env.BROWSER_CHANNEL ?? 'msedge',
    args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'],
});
try {
    const page = await browser.newPage({ viewport: { width: 960, height: 900 } });
    await page.goto(`${site}/${shelf}/index.html`);
    const ids = await page.evaluate(async (s) => (await import(`/${s}/games.js`)).GAMES.map((g) => g.id), shelf);

    for (const id of ids) {
        await page.goto(`${site}/${shelf}/index.html?game=${id}&embed=1`);
        await page.waitForTimeout(['sundial-arc', 'cuneiform-clay', 'orrery-planets'].includes(id) ? 1400 : 350);
        await page.evaluate(() => document.querySelectorAll('.em3d-orbit-hud').forEach((el) => { el.style.display = 'none'; }));
        if (shelf === 'parlour') {
            const box = await page.locator(selector).boundingBox();
            if (box) {
                const x = box.x + box.width * (id === 'kubb-table' ? 0.30 : 0.48);
                const y = box.y + box.height * 0.85;
                await page.mouse.move(x, y);
                await page.mouse.down();
                await page.mouse.move(x + (id === 'crokinole' ? 28 : 0), y + 90, { steps: 5 });
                await page.mouse.up();
                await page.waitForTimeout(900);
            }
        }
        const png = (await page.locator(selector).screenshot()).toString('base64');
        const webp = await page.evaluate(async ({ data, bgCol }) => {
            const image = new Image();
            image.src = `data:image/png;base64,${data}`;
            await image.decode();
            const canvas = Object.assign(document.createElement('canvas'), { width: 640, height: 400 });
            const pen = canvas.getContext('2d');
            pen.fillStyle = bgCol;
            pen.fillRect(0, 0, 640, 400);
            pen.imageSmoothingQuality = 'high';
            const scale = Math.min(640 / image.width, 400 / image.height);
            const w = image.width * scale;
            const h = image.height * scale;
            pen.drawImage(image, (640 - w) / 2, (400 - h) / 2, w, h);
            return canvas.toDataURL('image/webp', 0.88).split(',')[1];
        }, { data: png, bgCol: bg });
        await writeFile(path.join(OUT, `${id}.webp`), Buffer.from(webp, 'base64'));
        console.log(`Captured ${shelf}/${id}.webp`);
    }
} finally {
    await browser.close();
}
