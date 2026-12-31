// Makes the pictures on the start screen's Handhelds tab. Run the app first, then:
//   cd tools/render-previews && npm install && node render-handhelds.mjs [url] [game ...]
// Each game's `still` lists the segments to light.
import { chromium } from 'playwright-core';
import { mkdir, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';

const site = process.argv[2] ?? 'http://localhost:5199';
/** Name games after the address to make only their pictures. */
const only = process.argv.slice(3);
const wanted = (id) => !only.length || only.includes(id);
const OUT = fileURLToPath(new URL('../../src/BoardGames.App/wwwroot/images/previews/handhelds/', import.meta.url));

await mkdir(OUT, { recursive: true });
const browser = await chromium.launch({ channel: process.env.BROWSER_CHANNEL ?? 'chrome' });
const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
await page.goto(`${site}/handhelds/index.html`);
const ids = await page.evaluate(async () => (await import('/handhelds/games.js')).GAMES.map((g) => g.id));
/** Saves what is in #picture as the game's card. */
async function save(id) {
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

for (const id of ids.filter(wanted)) {
    await page.evaluate(async (wanted) => {
        const { GAMES } = await import('/handhelds/games.js');
        const { Screen } = await import('/handhelds/lcd.js');
        const game = GAMES.find((g) => g.id === wanted);
        // Two screens are taller than the picture, so they stand in the middle of the handheld's own colour.
        document.body.innerHTML = `<div id="picture" style="width:1280px;height:800px;display:grid;place-items:center;background:${game.plate}">
            <svg id="screen" style="width:auto;height:${game.screens === 2 || game.tall ? 776 : 800}px;border-radius:0"></svg></div>`;
        new Screen(document.getElementById('screen'), game).show([...(game.target ? Screen.duel(42, 38) : [...Screen.number(147), 'miss-0']), ...game.still]);
    }, id);
    await save(id);
}

// The tabletops: their glowing display, filling the picture.
await page.goto(`${site}/tabletops/index.html`);
const tables = await page.evaluate(async () => (await import('/tabletops/games.js')).GAMES.map((g) => g.id));
for (const id of tables.filter(wanted)) {
    await page.evaluate(async (wanted) => {
        const { GAMES } = await import('/tabletops/games.js');
        const { Glow } = await import('/tabletops/glow.js');
        document.body.innerHTML = '<div id="picture" style="width:1280px;height:800px;display:grid;place-items:center;background:#07090b"><canvas id="screen" style="width:1000px;height:783px"></canvas></div>';
        const game = GAMES.find((g) => g.id === wanted);
        new Glow(document.getElementById('screen'), game.places()).show([...game.number(1470), ...game.still]);
    }, id);
    await save(id);
}

// Vector games: the live canvas has a tall 3:4 phosphor screen.
await page.goto(`${site}/vectrex/index.html`);
const vectors = await page.evaluate(async () => (await import('/vectrex/games.js')).GAMES.map((g) => g.id));
for (const id of vectors.filter(wanted)) {
    await page.goto(`${site}/vectrex/index.html?game=${id}`);
    await page.waitForFunction(() => document.body.dataset.state === 'demo');
    const png = (await page.locator('.screen-bezel').screenshot()).toString('base64');
    const webp = await page.evaluate(async (data) => {
        const image = new Image();
        image.src = `data:image/png;base64,${data}`;
        await image.decode();
        const canvas = Object.assign(document.createElement('canvas'), { width: 640, height: 400 });
        const pen = canvas.getContext('2d');
        pen.fillStyle = '#101214';
        pen.fillRect(0, 0, 640, 400);
        pen.imageSmoothingQuality = 'high';
        const width = 300;
        const height = 400;
        pen.drawImage(image, 170, 0, width, height);
        return canvas.toDataURL('image/webp', 0.85).split(',')[1];
    }, png);
    await writeFile(`${OUT}${id}.webp`, Buffer.from(webp, 'base64'));
    console.log(id);
}

// Electromechanical cabinets: crisp 480x600 brass & walnut playfield framed cleanly in 640x400.
await page.goto(`${site}/electromech/index.html`);
const electrome = await page.evaluate(async () => (await import('/electromech/games.js')).GAMES.map((g) => g.id));
for (const id of electrome.filter(wanted)) {
    await page.goto(`${site}/electromech/index.html?game=${id}`);
    await page.waitForFunction(() => document.body.dataset.state === 'demo');
    await page.waitForTimeout(id === 'mole-patrol' ? 2200 : 300);
    const png = (await page.locator('.em-cabinet').screenshot()).toString('base64');
    const webp = await page.evaluate(async (data) => {
        const image = new Image();
        image.src = `data:image/png;base64,${data}`;
        await image.decode();
        const canvas = Object.assign(document.createElement('canvas'), { width: 640, height: 400 });
        const pen = canvas.getContext('2d');
        pen.fillStyle = '#1b110b';
        pen.fillRect(0, 0, 640, 400);
        pen.imageSmoothingQuality = 'high';
        const scale = Math.min(640 / image.width, 400 / image.height);
        const w = image.width * scale;
        const h = image.height * scale;
        pen.drawImage(image, (640 - w) / 2, (400 - h) / 2, w, h);
        return canvas.toDataURL('image/webp', 0.86).split(',')[1];
    }, png);
    await writeFile(`${OUT}${id}.webp`, Buffer.from(webp, 'base64'));
    console.log(id);
}
await browser.close();
