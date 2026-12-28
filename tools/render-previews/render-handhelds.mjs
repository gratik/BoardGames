// Makes the pictures on the start screen's Handhelds tab. Run the app first, then:
//   cd tools/render-previews && npm install && node render-handhelds.mjs [url]
// Each game's `still` lists the segments to light.
import { chromium } from 'playwright-core';
import { mkdir, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';

const site = process.argv[2] ?? 'http://localhost:5199';
const OUT = fileURLToPath(new URL('../../src/BoardGames.App/wwwroot/images/previews/handhelds/', import.meta.url));

await mkdir(OUT, { recursive: true });
const browser = await chromium.launch({ channel: process.env.BROWSER_CHANNEL ?? 'chrome' });
const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
await page.goto(`${site}/handhelds/index.html`);
const ids = await page.evaluate(async () => (await import('/handhelds/games.js')).GAMES.map((g) => g.id));
for (const id of ids) {
    await page.evaluate(async (wanted) => {
        const { GAMES } = await import('/handhelds/games.js');
        const { Screen } = await import('/handhelds/lcd.js');
        const game = GAMES.find((g) => g.id === wanted);
        // Two screens are taller than the picture, so they stand in the middle of the handheld's own colour.
        document.body.innerHTML = `<div id="picture" style="width:1280px;height:800px;display:grid;place-items:center;background:${game.plate}">
            <svg id="screen" style="width:auto;height:${game.screens === 2 ? 776 : 800}px;border-radius:0"></svg></div>`;
        new Screen(document.getElementById('screen'), game).show([...Screen.number(147), 'miss-0', ...game.still]);
    }, id);
    const png = (await page.locator('#picture').screenshot()).toString('base64');
    const webp = await page.evaluate(async (data) => {
        const image = new Image();
        image.src = `data:image/png;base64,${data}`;
        await image.decode();
        const canvas = Object.assign(document.createElement('canvas'), { width: 640, height: 400 });
        const pen = canvas.getContext('2d');
        pen.imageSmoothingQuality = 'high';
        pen.drawImage(image, 0, 0, 640, 400);
        return canvas.toDataURL('image/webp', 0.85).split(',')[1];
    }, png);
    await writeFile(`${OUT}${id}.webp`, Buffer.from(webp, 'base64'));
    console.log(id);
}
await browser.close();
