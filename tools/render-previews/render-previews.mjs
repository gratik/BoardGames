// Renders every game's start-screen still and saves it as wwwroot/images/previews/<Game>.webp.
// Run the app first (dotnet run --project src/BoardGames.App --urls http://localhost:5199), then:
//   cd tools/render-previews && npm install && node render-previews.mjs [url]
// (ONLY=Game1,Game2 renders just those.)
// Uses the installed Chrome (or Edge: set BROWSER_CHANNEL=msedge). Re-run it when a board's look
// changes; a game added without a still is rendered in the browser until then.
//
// Most stills are the opening position, drawn off-screen. Card and tile games start on an empty
// table, so for those (DEALT below) the game is opened with the computer playing (CvC, or Watch
// for patience) and the table photographed a few moves in.

import { chromium } from 'playwright-core';
import { mkdir, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import path from 'node:path';

const url = process.argv[2] ?? 'http://localhost:5199';
const outDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../src/BoardGames.App/wwwroot/images/previews');
const WIDTH = 640, HEIGHT = 360;
const DEALT = new Set(['Kharbga', 'Firebreak', 'Hanahuda', 'Lafo', 'Tika', 'KoiKoi', 'EchoCave', 'OrchardEcho', 'Muddle', 'BlackthornManor', 'Continents', 'Landfall', 'BranchLines', 'MarketTown',
    'Picnic', 'SneezingDragons', 'Whispers', 'Wordweave', 'TileRummy', 'Okey101', 'RemiEtalat', 'Tilewright', 'Smallholding', 'Motley', 'Lapidary', 'Sueca', 'Konter', 'Botifarra', 'Kwin',
    'Mus', 'Truco', 'Tarneeb', 'Briscola', 'Zole', 'Skat', 'Marias', 'Jass', 'FiveHundred', 'Tarok', 'Scopa', 'Chkobba',
    'Casino', 'PiDeng', 'TrenteEtQuarante', 'Durak', 'Zsir', 'Murlan', 'TienLen', 'DouDizhu', 'Cornerstones', 'Highstead', 'Timberstack', 'TurnToStone',
    'Okey', 'Remi', 'YutNori', 'Sho', 'Tab', 'Dominoes', 'Klondike', 'FreeCell', 'Spider', 'Pyramid',
    'Golf', 'CrazyEights', 'GinRummy', 'Cribbage', 'Hearts', 'Whist', 'Mahjong', 'MahjongSolitaire', 'Yacht', 'Fourfold',
    'Sprouts',
    'LastMarble', 'PennyDrops', 'FaceFacts', 'Clatter', 'MindTheTeeth', 'GrumpyDonkey', 'Rattletrap',
]);
// ONLY=Yacht,Focus renders just those games, leaving the other stills as they are.
const ONLY = process.env.ONLY ? new Set(process.env.ONLY.split(',')) : null;
const wanted = game => !ONLY || ONLY.has(game);

const browser = await chromium.launch({
    channel: process.env.BROWSER_CHANNEL ?? 'chrome',
    // Software WebGL, so it works on machines and containers without a GPU.
    args: ['--enable-unsafe-swiftshader', '--use-angle=swiftshader', '--ignore-gpu-blocklist'],
});

/** Waits for the start screen to hand its games to lobbyPreviews.fill, and returns them. */
async function lobbyItems(page) {
    await page.goto(url, { waitUntil: 'networkidle' });
    await page.waitForFunction(async () => (await import('/js/board3d/lobbyPreviews.js')).items().length > 0, null, { timeout: 30000 });
    return page.evaluate(async () => (await import('/js/board3d/lobbyPreviews.js')).items());
}

/** Opens a game from a fresh start screen, lets the computer deal and play a little, and
 *  photographs the board, as WebP bytes. */
async function photographDealt(name) {
    const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    try {
        const page = await context.newPage();
        await lobbyItems(page);
        await page.getByRole('button', { name: `Play ${name}`, exact: true }).click();
        await page.locator('.start-dialog .start-choice[data-choice=Computer]').click(); // how to play it
        await page.waitForSelector('canvas.board-canvas');
        await page.waitForTimeout(2000);
        const mode = page.locator('select.select-sm').first(); // PvP / PvC / CvC, or Play / Watch
        const watch = (await mode.locator('option').evaluateAll(os => os.map(o => ({ value: o.value, text: o.textContent }))))
            .find(o => /CvC|Watch/i.test(o.text));
        if (watch) await mode.selectOption(watch.value);
        await page.waitForTimeout(10000); // the deal and a few moves
        // Only the board: hide the hints, toasts and panels drawn over it.
        await page.addStyleTag({ content: 'body *{visibility:hidden!important} canvas.board-canvas{visibility:visible!important}' });
        await page.waitForTimeout(300);
        const box = await page.locator('canvas.board-canvas').boundingBox();
        const h = Math.min(box.height, box.width * HEIGHT / WIDTH), w = h * WIDTH / HEIGHT;
        const png = await page.screenshot({ clip: { x: box.x + (box.width - w) / 2, y: box.y + (box.height - h) / 2, width: w, height: h } });
        // Scale it down and encode it as WebP in the page.
        const dataUrl = await page.evaluate(async ([b64, W, H]) => {
            const img = new Image();
            img.src = `data:image/png;base64,${b64}`;
            await img.decode();
            const c = document.createElement('canvas');
            c.width = W; c.height = H;
            const g = c.getContext('2d');
            g.imageSmoothingQuality = 'high';
            g.drawImage(img, 0, 0, W, H);
            return c.toDataURL('image/webp', 0.86);
        }, [png.toString('base64'), WIDTH, HEIGHT]);
        return Buffer.from(dataUrl.slice(dataUrl.indexOf(',') + 1), 'base64');
    } finally {
        await context.close();
    }
}

try {
    await mkdir(outDir, { recursive: true });
    const save = async (game, bytes) => {
        await writeFile(path.join(outDir, `${game}.webp`), bytes);
        console.log(`${game}.webp  ${(bytes.length / 1024).toFixed(0)} KB`);
    };

    const page = await browser.newPage({ viewport: { width: 1280, height: 800 } });
    const games = await lobbyItems(page);
    const stills = await page.evaluate(async ([W, H, only]) => (await import('/js/board3d/lobbyPreviews.js')).renderAll(W, H, only),
        [WIDTH, HEIGHT, games.map(g => g.game).filter(g => wanted(g) && !DEALT.has(g))]);
    await page.close();
    for (const { game, url: dataUrl } of stills) {
        if (!DEALT.has(game) && wanted(game)) await save(game, Buffer.from(dataUrl.slice(dataUrl.indexOf(',') + 1), 'base64'));
    }
    for (const { game, name } of games) {
        if (DEALT.has(game) && wanted(game)) await save(game, await photographDealt(name));
    }
} finally {
    await browser.close();
}
