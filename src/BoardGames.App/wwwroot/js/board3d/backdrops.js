// Themed surroundings for each game: a painted background picture behind the board
// (panorama above the horizon, perspective floor below), a soft contact shadow, a light
// tint and a few ambient particles. Everything is drawn on canvases at runtime.

import { drawWoodGrain, drawNoise } from './materials.js';

const PANO_W = 2048, PANO_H = 1024, HORIZON = PANO_H / 2;

function rng(seed) {
    return function () {
        let t = (seed += 0x6d2b79f5);
        t = Math.imul(t ^ (t >>> 15), t | 1);
        t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
        return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
}

function vgrad(ctx, y0, y1, stops, x0 = 0, w = PANO_W) {
    const g = ctx.createLinearGradient(0, y0, 0, y1);
    stops.forEach(([o, c]) => g.addColorStop(o, c));
    ctx.fillStyle = g;
    ctx.fillRect(x0, y0, w, y1 - y0);
}

function blob(ctx, x, y, rx, ry, colour) {
    ctx.fillStyle = colour;
    ctx.beginPath();
    ctx.ellipse(x, y, rx, ry, 0, 0, Math.PI * 2);
    ctx.fill();
}

function glowDot(ctx, x, y, r, colour) {
    const g = ctx.createRadialGradient(x, y, 0, x, y, r);
    g.addColorStop(0, colour);
    g.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = g;
    ctx.fillRect(x - r, y - r, r * 2, r * 2);
}

// ── Panorama painters (equirectangular, horizon at mid-height) ───────

function paintNaval(ctx) {
    const r = rng(7);
    vgrad(ctx, 0, HORIZON, [[0, '#3f74b3'], [0.6, '#8fb6d8'], [1, '#d7e6ef']]);
    for (let i = 0; i < 70; i++) {
        const x = r() * PANO_W, y = 180 + r() * 290, w = 60 + r() * 160;
        for (let k = 0; k < 5; k++) blob(ctx, x + (r() - 0.5) * w, y + (r() - 0.5) * 18, w * (0.3 + r() * 0.3), 10 + r() * 16, `rgba(255,255,255,${0.12 + r() * 0.14})`);
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#4d7c9f'], [0.15, '#2b5878'], [1, '#0e2638']]);
    // Distant warships on the horizon
    ctx.fillStyle = '#4d5866';
    for (let i = 0; i < 9; i++) {
        const x = r() * PANO_W, s = 0.6 + r() * 0.9, y = HORIZON + 2;
        ctx.beginPath();
        ctx.moveTo(x - 70 * s, y - 8 * s); ctx.lineTo(x + 80 * s, y - 8 * s); ctx.lineTo(x + 66 * s, y); ctx.lineTo(x - 60 * s, y);
        ctx.closePath(); ctx.fill();
        ctx.fillRect(x - 25 * s, y - 20 * s, 40 * s, 12 * s);
        ctx.fillRect(x - 12 * s, y - 30 * s, 16 * s, 10 * s);
        ctx.fillRect(x + 22 * s, y - 14 * s, 26 * s, 6 * s);
        ctx.fillRect(x - 4 * s, y - 48 * s, 2.5 * s, 20 * s);
    }
    // A lighthouse on a rocky islet
    const lx = 1500;
    blob(ctx, lx, HORIZON + 4, 90, 18, '#3c4651');
    ctx.fillStyle = '#e9e5dc';
    ctx.beginPath(); ctx.moveTo(lx - 12, HORIZON - 6); ctx.lineTo(lx + 12, HORIZON - 6); ctx.lineTo(lx + 8, HORIZON - 80); ctx.lineTo(lx - 8, HORIZON - 80); ctx.fill();
    ctx.fillStyle = '#c0392b';
    ctx.fillRect(lx - 10, HORIZON - 50, 20, 10); ctx.fillRect(lx - 9, HORIZON - 28, 18, 9);
    glowDot(ctx, lx, HORIZON - 86, 26, 'rgba(255,240,180,0.9)');
    // Gulls
    ctx.strokeStyle = 'rgba(40,50,60,0.7)'; ctx.lineWidth = 2;
    for (let i = 0; i < 14; i++) {
        const x = r() * PANO_W, y = 200 + r() * 200, s = 5 + r() * 6;
        ctx.beginPath(); ctx.moveTo(x - s, y); ctx.quadraticCurveTo(x - s / 2, y - s / 2, x, y); ctx.quadraticCurveTo(x + s / 2, y - s / 2, x + s, y); ctx.stroke();
    }
}

function paintStudy(ctx) {
    const r = rng(11);
    vgrad(ctx, 0, PANO_H, [[0, '#1a0f08'], [0.45, '#3a2414'], [0.55, '#24160c'], [1, '#100904']]);
    // Bookcases with shelves of spines
    const spines = ['#6b1f1f', '#2d4a2b', '#1f3352', '#7a5a22', '#4a2a4a', '#8a3b1b', '#2e2e2e', '#5c4a32'];
    for (let bay = 0; bay < 8; bay++) {
        const bx = bay * 256;
        if (bay === 3) { // a tall window with warm evening light
            vgrad(ctx, 140, 520, [[0, '#f4c27a'], [1, '#8a4a20']], bx + 30, 196);
            ctx.fillStyle = 'rgba(244, 194, 122, 0.35)';
            ctx.fillRect(bx + 30, 140, 196, 380);
            ctx.fillStyle = '#2a170b';
            ctx.fillRect(bx, 120, 30, 420); ctx.fillRect(bx + 226, 120, 30, 420); ctx.fillRect(bx + 120, 140, 14, 380); ctx.fillRect(bx + 30, 320, 196, 12);
            continue;
        }
        ctx.fillStyle = '#2b1a0e';
        ctx.fillRect(bx + 8, 110, 240, 440);
        for (let shelf = 0; shelf < 5; shelf++) {
            const sy = 130 + shelf * 84;
            let x = bx + 18;
            while (x < bx + 236) {
                const w = 9 + r() * 14, h = 50 + r() * 26;
                ctx.fillStyle = spines[Math.floor(r() * spines.length)];
                ctx.fillRect(x, sy + 74 - h, w, h);
                ctx.fillStyle = 'rgba(230, 190, 110, 0.35)';
                ctx.fillRect(x + 2, sy + 74 - h + 8, w - 4, 3);
                x += w + 1;
            }
            ctx.fillStyle = '#4a2f1a';
            ctx.fillRect(bx + 8, sy + 74, 240, 8);
        }
    }
    for (let i = 0; i < 12; i++) glowDot(ctx, r() * PANO_W, 160 + r() * 300, 60 + r() * 60, 'rgba(255, 190, 110, 0.08)');
}

function paintParlour(ctx) {
    const r = rng(13);
    // Striped wallpaper above a wainscot
    for (let x = 0; x < PANO_W; x += 48) {
        ctx.fillStyle = (x / 48) % 2 ? '#6e1f2a' : '#7d2a35';
        ctx.fillRect(x, 0, 48, 440);
    }
    vgrad(ctx, 440, PANO_H, [[0, '#3b2216'], [0.2, '#2a170e'], [1, '#120904']]);
    ctx.fillStyle = '#c9a25c'; ctx.fillRect(0, 436, PANO_W, 8);
    // Fireplace
    const fx = 700;
    ctx.fillStyle = '#5b5148'; ctx.fillRect(fx - 170, 250, 340, 270);
    ctx.fillStyle = '#3a2c22'; ctx.fillRect(fx - 190, 235, 380, 26);
    ctx.fillStyle = '#120a06'; ctx.fillRect(fx - 110, 320, 220, 200);
    glowDot(ctx, fx, 470, 150, 'rgba(255, 140, 40, 0.75)');
    for (let i = 0; i < 18; i++) blob(ctx, fx + (r() - 0.5) * 140, 480 - r() * 70, 8 + r() * 10, 18 + r() * 26, `rgba(255, ${150 + r() * 90}, 40, 0.8)`);
    // Framed pictures
    for (const px of [250, 1150, 1500, 1850]) {
        ctx.fillStyle = '#b48a3c'; ctx.fillRect(px - 70, 150, 140, 170);
        const g = ctx.createLinearGradient(0, 165, 0, 305);
        g.addColorStop(0, '#8fa4b8'); g.addColorStop(1, '#4b5d3a');
        ctx.fillStyle = g; ctx.fillRect(px - 58, 162, 116, 146);
    }
}

/** Overboard: the deck of a sailing ship on a bright day: open sea all round, the rail, a mast and rigging, gulls. */
function paintDeck(ctx) {
    const r = rng(1403);
    vgrad(ctx, 0, HORIZON - 40, [[0, '#4f8fc8'], [1, '#a8d0ea']]);
    for (let k = 0; k < 14; k++) { // clouds
        const x = r() * PANO_W, y = 60 + r() * 220;
        for (let j = 0; j < 5; j++) blob(ctx, x + j * 26, y + (j % 2) * 8, 40 + r() * 20, 18 + r() * 8, 'rgba(255, 255, 255, 0.85)');
    }
    vgrad(ctx, HORIZON - 40, HORIZON + 10, [[0, '#2f6a94'], [1, '#1f4a6e']]); // the sea to the horizon
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.35)'; ctx.lineWidth = 2;
    for (let k = 0; k < 120; k++) { const x = r() * PANO_W, y = HORIZON - 36 + r() * 44; ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + 10 + r() * 16, y); ctx.stroke(); }
    // The mast, a furled sail and shrouds.
    ctx.fillStyle = '#5a3a1e'; ctx.fillRect(1010, 0, 28, HORIZON + 10);
    ctx.fillRect(880, 120, 290, 14);
    ctx.fillStyle = '#efe6d0'; ctx.beginPath(); ctx.ellipse(1025, 145, 150, 18, 0, 0, Math.PI * 2); ctx.fill();
    ctx.strokeStyle = 'rgba(60, 40, 20, 0.8)'; ctx.lineWidth = 3;
    for (const x of [760, 820, 1230, 1290]) { ctx.beginPath(); ctx.moveTo(1024, 40); ctx.lineTo(x, HORIZON + 10); ctx.stroke(); }
    // Gulls.
    ctx.strokeStyle = '#2a3a44'; ctx.lineWidth = 3;
    for (let k = 0; k < 7; k++) {
        const x = 200 + r() * 1600, y = 80 + r() * 160;
        ctx.beginPath(); ctx.moveTo(x - 14, y); ctx.quadraticCurveTo(x - 7, y - 9, x, y); ctx.quadraticCurveTo(x + 7, y - 9, x + 14, y); ctx.stroke();
    }
    // The ship's rail all round, then the deck.
    ctx.fillStyle = '#6a4424'; ctx.fillRect(0, HORIZON + 10, PANO_W, 16);
    for (let x = 0; x < PANO_W; x += 48) ctx.fillRect(x, HORIZON + 26, 10, 60);
    ctx.fillRect(0, HORIZON + 80, PANO_W, 12);
    vgrad(ctx, HORIZON + 92, PANO_H, [[0, '#8a6a44'], [1, '#4a321c']]);
}

/** Crazy Eights: a 1940s American kitchen: checked curtains, a window on a backyard, a radio and an icebox. */
function paintFortiesKitchen(ctx) {
    vgrad(ctx, 0, HORIZON, [[0, '#e8dcb8'], [1, '#d8c8a0']]);
    // Wainscot of white boards below a red rail.
    ctx.fillStyle = '#f4f0e6'; ctx.fillRect(0, HORIZON - 150, PANO_W, 150);
    ctx.strokeStyle = 'rgba(0, 0, 0, 0.08)'; ctx.lineWidth = 2;
    for (let x = 0; x < PANO_W; x += 28) { ctx.beginPath(); ctx.moveTo(x, HORIZON - 150); ctx.lineTo(x, HORIZON); ctx.stroke(); }
    ctx.fillStyle = '#b8282e'; ctx.fillRect(0, HORIZON - 156, PANO_W, 8);
    // A window on a sunny backyard with a picket fence, under checked curtains.
    const wx = 820, wy = 60, ww = 420, wh = 230;
    vgrad(ctx, wy, wy + wh, [[0, '#9ccbea'], [1, '#d8eef4']], wx, ww);
    ctx.fillStyle = '#6aa84a'; ctx.fillRect(wx, wy + 160, ww, wh - 160);
    ctx.fillStyle = '#ffffff'; for (let x = wx + 10; x < wx + ww; x += 26) ctx.fillRect(x, wy + 140, 12, 40);
    ctx.strokeStyle = '#f4f0e6'; ctx.lineWidth = 12; ctx.strokeRect(wx, wy, ww, wh);
    ctx.lineWidth = 6; ctx.beginPath(); ctx.moveTo(wx + ww / 2, wy); ctx.lineTo(wx + ww / 2, wy + wh); ctx.moveTo(wx, wy + wh / 2); ctx.lineTo(wx + ww, wy + wh / 2); ctx.stroke();
    for (const [cx, cw] of [[wx - 70, 110], [wx + ww - 40, 110]]) {
        for (let y = wy - 20; y < wy + wh + 30; y += 20) for (let x = cx; x < cx + cw; x += 20) {
            ctx.fillStyle = ((x - cx) / 20 + (y - wy) / 20) % 2 === 0 ? '#c83a3a' : '#f6f0e4'; ctx.fillRect(x, y, 20, 20);
        }
    }
    // A cream icebox and a wooden radio on a shelf.
    ctx.fillStyle = '#efe8d4'; ctx.beginPath(); ctx.roundRect(240, HORIZON - 330, 220, 330, 24); ctx.fill();
    ctx.fillStyle = '#b8b8b0'; ctx.fillRect(420, HORIZON - 260, 14, 60);
    ctx.fillStyle = '#6a4024'; ctx.fillRect(1500, 200, 260, 14);
    ctx.fillStyle = '#8a5a30'; ctx.beginPath(); ctx.roundRect(1560, 110, 140, 90, [40, 40, 6, 6]); ctx.fill();
    ctx.fillStyle = '#e8c890'; ctx.beginPath(); ctx.arc(1630, 155, 26, 0, Math.PI * 2); ctx.fill();
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d8d0bc'], [1, '#a89c84']]); // linoleum
}

/** Whist: a Regency gentlemen's club: panelled walls, a tall sash window, candle sconces and a portrait. */
function paintRegencyClub(ctx) {
    vgrad(ctx, 0, HORIZON, [[0, '#2e3a2a'], [1, '#22281e']]);
    // Mahogany panelling below the dado rail, with raised panels.
    ctx.fillStyle = '#4a2214'; ctx.fillRect(0, HORIZON - 200, PANO_W, 200);
    ctx.strokeStyle = 'rgba(20, 8, 4, 0.6)'; ctx.lineWidth = 4;
    for (let x = 20; x < PANO_W; x += 180) ctx.strokeRect(x, HORIZON - 180, 150, 150);
    ctx.fillStyle = '#c8a050'; ctx.fillRect(0, HORIZON - 206, PANO_W, 6);
    // Tall sash windows on a London square at dusk.
    for (const wx of [300, 1400]) {
        vgrad(ctx, 90, HORIZON - 230, [[0, '#30405e'], [1, '#8a7a7a']], wx, 200);
        ctx.strokeStyle = '#e8e0cc'; ctx.lineWidth = 5; ctx.strokeRect(wx, 90, 200, HORIZON - 320);
        for (let k = 1; k < 3; k++) { ctx.beginPath(); ctx.moveTo(wx + k * 66, 90); ctx.lineTo(wx + k * 66, HORIZON - 230); ctx.stroke(); }
        for (let k = 1; k < 4; k++) { ctx.beginPath(); ctx.moveTo(wx, 90 + k * (HORIZON - 320) / 4); ctx.lineTo(wx + 200, 90 + k * (HORIZON - 320) / 4); ctx.stroke(); }
    }
    // A full-length portrait in a gilt frame, and candle sconces.
    ctx.fillStyle = '#c8a050'; ctx.fillRect(860, 70, 200, 280);
    vgrad(ctx, 84, 336, [[0, '#3a3020'], [1, '#1a140c']], 874, 172);
    ctx.fillStyle = '#d0b090'; ctx.beginPath(); ctx.ellipse(960, 140, 20, 26, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#1a1a2a'; ctx.fillRect(930, 168, 60, 150);
    ctx.fillStyle = '#e8e0d0'; ctx.fillRect(950, 168, 20, 20);
    for (const sx of [760, 1160, 1900]) {
        ctx.fillStyle = '#c8a050'; ctx.fillRect(sx - 3, 230, 6, 40);
        ctx.fillStyle = '#f4ecd8'; ctx.fillRect(sx - 4, 206, 8, 24);
        const g = ctx.createRadialGradient(sx, 200, 1, sx, 200, 60);
        g.addColorStop(0, 'rgba(255, 230, 150, 1)'); g.addColorStop(0.25, 'rgba(255, 200, 100, 0.4)'); g.addColorStop(1, 'rgba(255, 180, 80, 0)');
        ctx.fillStyle = g; ctx.beginPath(); ctx.arc(sx, 200, 60, 0, Math.PI * 2); ctx.fill();
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#3a2418'], [1, '#1c120c']]);
}

/** Mahjong: a 1920s Shanghai salon: lacquer-red walls, a moon window on a garden, lattice screens, lanterns and a scroll. */
function paintShanghaiSalon(ctx) {
    vgrad(ctx, 0, HORIZON, [[0, '#5a1414'], [1, '#3e0e0e']]);
    // A dark rosewood dado with a gold fret along its top.
    ctx.fillStyle = '#2a1008'; ctx.fillRect(0, HORIZON - 150, PANO_W, 150);
    ctx.fillStyle = '#c8a050';
    for (let x = 0; x < PANO_W; x += 40) { ctx.fillRect(x, HORIZON - 158, 30, 4); ctx.fillRect(x + 26, HORIZON - 170, 4, 16); ctx.fillRect(x + 10, HORIZON - 170, 20, 4); }
    // A round moon window onto a dusk garden of bamboo.
    for (const mx of [420, 1620]) {
        const cy = 250, r = 140;
        ctx.save(); ctx.beginPath(); ctx.arc(mx, cy, r, 0, Math.PI * 2); ctx.clip();
        vgrad(ctx, cy - r, cy + r, [[0, '#3a4a6a'], [1, '#c89a7a']], mx - r, 2 * r);
        ctx.strokeStyle = '#1d4a2a'; ctx.lineWidth = 8;
        for (let k = -3; k <= 3; k++) { ctx.beginPath(); ctx.moveTo(mx + k * 36, cy + r); ctx.lineTo(mx + k * 36 + 10, cy - r); ctx.stroke(); }
        ctx.restore();
        ctx.strokeStyle = '#2a1008'; ctx.lineWidth = 18; ctx.beginPath(); ctx.arc(mx, cy, r, 0, Math.PI * 2); ctx.stroke();
    }
    // Lattice screens either side of a hanging scroll.
    for (const sx of [820, 1180]) {
        ctx.fillStyle = '#3a1a0c'; ctx.fillRect(sx, 110, 140, HORIZON - 270);
        ctx.strokeStyle = '#c8a050'; ctx.lineWidth = 3;
        for (let y = 130; y < HORIZON - 170; y += 34) for (let x = sx + 14; x < sx + 130; x += 34) ctx.strokeRect(x, y, 22, 22);
    }
    ctx.fillStyle = '#efe4c8'; ctx.fillRect(1010, 100, 120, 300);
    ctx.fillStyle = '#6a4a2a'; ctx.fillRect(1000, 94, 140, 10); ctx.fillRect(1000, 396, 140, 10);
    ctx.fillStyle = '#1a1a1a'; ctx.font = '700 60px "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimSun", serif';
    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    ['福', '壽', '康'].forEach((c, k) => ctx.fillText(c, 1070, 160 + k * 90));
    // Red silk lanterns with gold tassels, glowing.
    for (const lx of [200, 700, 1420, 1880]) {
        const g = ctx.createRadialGradient(lx, 120, 4, lx, 120, 110);
        g.addColorStop(0, 'rgba(255, 190, 110, 0.55)'); g.addColorStop(1, 'rgba(255, 120, 60, 0)');
        ctx.fillStyle = g; ctx.beginPath(); ctx.arc(lx, 120, 110, 0, Math.PI * 2); ctx.fill();
        ctx.fillStyle = '#c62a1e'; ctx.beginPath(); ctx.ellipse(lx, 120, 44, 54, 0, 0, Math.PI * 2); ctx.fill();
        ctx.fillStyle = '#c8a050'; ctx.fillRect(lx - 30, 64, 60, 8); ctx.fillRect(lx - 30, 168, 60, 8); ctx.fillRect(lx - 2, 30, 4, 34);
        ctx.fillRect(lx - 4, 176, 8, 40);
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#3a1a10'], [1, '#1a0c06']]);
}

/** Hearts: a Gilded Age parlour: damask wallpaper, a gilt mirror, gaslight sconces and tall windows with drapes. */
function paintGildedParlour(ctx) {
    vgrad(ctx, 0, HORIZON, [[0, '#5a2a30'], [1, '#43202a']]);
    // Damask: rows of faint lozenges.
    ctx.fillStyle = 'rgba(230, 190, 140, 0.08)';
    for (let y = 30; y < HORIZON - 120; y += 70) for (let x = ((y / 70) % 2) * 40; x < PANO_W; x += 80) {
        ctx.beginPath(); ctx.moveTo(x, y - 22); ctx.lineTo(x + 14, y); ctx.lineTo(x, y + 22); ctx.lineTo(x - 14, y); ctx.fill();
    }
    // Dark wainscot and a picture rail.
    ctx.fillStyle = '#2e1810'; ctx.fillRect(0, HORIZON - 120, PANO_W, 120);
    ctx.fillStyle = '#8a6a3a'; ctx.fillRect(0, 70, PANO_W, 6); ctx.fillRect(0, HORIZON - 124, PANO_W, 6);
    // Tall windows with drapes, the evening outside.
    for (const wx of [260, 1260]) {
        vgrad(ctx, 110, HORIZON - 140, [[0, '#2a3a5a'], [1, '#6a5a6a']], wx, 180);
        ctx.strokeStyle = '#e8dcc0'; ctx.lineWidth = 6; ctx.strokeRect(wx, 110, 180, HORIZON - 250);
        ctx.beginPath(); ctx.moveTo(wx + 90, 110); ctx.lineTo(wx + 90, HORIZON - 140); ctx.moveTo(wx, 260); ctx.lineTo(wx + 180, 260); ctx.stroke();
        for (const dx of [-70, 180]) { vgrad(ctx, 90, HORIZON - 120, [[0, '#7a1a22'], [1, '#4a0e14']], wx + dx, 70); }
        ctx.fillStyle = '#c8a050'; ctx.fillRect(wx - 90, 86, 360, 10);
    }
    // A gilt mirror over a marble mantel, with gas sconces either side.
    const mx = 760;
    ctx.fillStyle = '#c8a050'; ctx.beginPath(); ctx.roundRect(mx, 100, 240, 300, [120, 120, 6, 6]); ctx.fill();
    vgrad(ctx, 116, 384, [[0, '#9aa8b0'], [1, '#5a6870']], mx + 16, 208);
    ctx.fillStyle = '#e6e0d4'; ctx.fillRect(mx - 40, HORIZON - 150, 320, 30);
    for (const sx of [mx - 90, mx + 330]) {
        ctx.fillStyle = '#c8a050'; ctx.fillRect(sx - 4, 220, 8, 50);
        const g = ctx.createRadialGradient(sx, 210, 2, sx, 210, 70);
        g.addColorStop(0, 'rgba(255, 230, 160, 1)'); g.addColorStop(0.3, 'rgba(255, 200, 110, 0.45)'); g.addColorStop(1, 'rgba(255, 180, 80, 0)');
        ctx.fillStyle = g; ctx.beginPath(); ctx.arc(sx, 210, 70, 0, Math.PI * 2); ctx.fill();
    }
    // A portrait in a gilt frame.
    ctx.fillStyle = '#c8a050'; ctx.fillRect(1700, 120, 160, 200);
    vgrad(ctx, 134, 306, [[0, '#3a2a20'], [1, '#1e140e']], 1714, 132);
    ctx.fillStyle = '#c8a888'; ctx.beginPath(); ctx.ellipse(1780, 200, 26, 34, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#1a1210'; ctx.fillRect(1740, 236, 80, 70);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#4a2a1c'], [1, '#22140c']]); // a Turkey carpet in shadow
}

/** Cribbage: an English country pub: beams, a brick inglenook with a fire, a dartboard and pewter tankards. */
function paintCountryPub(ctx) {
    vgrad(ctx, 0, HORIZON, [[0, '#e4d2a8'], [1, '#cdb88a']]);
    // Black oak beams across the plaster.
    ctx.fillStyle = '#2e1f14';
    for (let x = 0; x < PANO_W; x += 300) ctx.fillRect(x, 0, 26, HORIZON);
    ctx.fillRect(0, 40, PANO_W, 22);
    // A brick inglenook with a fire.
    const fx = 700, fw = 420;
    ctx.fillStyle = '#8a4a32'; ctx.fillRect(fx, HORIZON - 300, fw, 300);
    ctx.strokeStyle = 'rgba(60, 30, 20, 0.5)'; ctx.lineWidth = 2;
    for (let y = HORIZON - 300; y < HORIZON; y += 18) for (let x = fx + ((y / 18) % 2) * 20; x < fx + fw; x += 40) ctx.strokeRect(x, y, 40, 18);
    ctx.fillStyle = '#1a0e08'; ctx.beginPath(); ctx.roundRect(fx + 70, HORIZON - 210, fw - 140, 210, [80, 80, 0, 0]); ctx.fill();
    const g = ctx.createRadialGradient(fx + fw / 2, HORIZON - 40, 10, fx + fw / 2, HORIZON - 40, 140);
    g.addColorStop(0, 'rgba(255, 200, 90, 1)'); g.addColorStop(0.4, 'rgba(240, 110, 30, 0.8)'); g.addColorStop(1, 'rgba(120, 30, 10, 0)');
    ctx.fillStyle = g; ctx.fillRect(fx + 70, HORIZON - 210, fw - 140, 210);
    ctx.fillStyle = '#3a2416'; ctx.fillRect(fx - 20, HORIZON - 320, fw + 40, 24); // the mantel
    for (const tx of [fx + 40, fx + 120, fx + fw - 100]) { ctx.fillStyle = '#9aa0a4'; ctx.fillRect(tx, HORIZON - 360, 34, 40); ctx.fillRect(tx + 34, HORIZON - 350, 8, 22); }
    // A dartboard and a small leaded window.
    ctx.fillStyle = '#1e1e1e'; ctx.beginPath(); ctx.arc(1500, 180, 60, 0, Math.PI * 2); ctx.fill();
    for (let k = 0; k < 20; k++) { ctx.fillStyle = k % 2 ? '#e8dcc0' : '#1e1e1e'; ctx.beginPath(); ctx.moveTo(1500, 180); ctx.arc(1500, 180, 52, k * Math.PI / 10, (k + 1) * Math.PI / 10); ctx.fill(); }
    ctx.fillStyle = '#b8282e'; ctx.beginPath(); ctx.arc(1500, 180, 8, 0, Math.PI * 2); ctx.fill();
    vgrad(ctx, 90, 260, [[0, '#a8c8d8'], [1, '#d8e4d0']], 1850, 160);
    ctx.strokeStyle = '#3a3a3a'; ctx.lineWidth = 2;
    for (let k = 0; k < 8; k++) { ctx.beginPath(); ctx.moveTo(1850 + k * 20, 90); ctx.lineTo(1850 + k * 20 + 60, 260); ctx.stroke(); ctx.beginPath(); ctx.moveTo(1850 + k * 20 + 60, 90); ctx.lineTo(1850 + k * 20, 260); ctx.stroke(); }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#5a3a24'], [1, '#2e1c10']]); // flagged floor in shadow
}

/** Gin Rummy: a 1930s railway club car at dusk: panelled walls, brass lamps and a window on the prairie going by. */
function paintClubCar(ctx) {
    vgrad(ctx, 0, HORIZON, [[0, '#4a2a18'], [1, '#2e1a0e']]);
    // Walnut panels with brass beading.
    for (let x = 0; x < PANO_W; x += 160) {
        ctx.fillStyle = 'rgba(120, 70, 36, 0.35)'; ctx.fillRect(x + 10, 40, 140, HORIZON - 80);
        ctx.strokeStyle = 'rgba(214, 170, 90, 0.5)'; ctx.lineWidth = 2; ctx.strokeRect(x + 10, 40, 140, HORIZON - 80);
    }
    // A long window on the prairie at sunset, the telegraph poles blurring by.
    for (const wx of [200, 780, 1360]) {
        const wy = 80, ww = 460, wh = 170;
        vgrad(ctx, wy, wy + wh, [[0, '#f2a65a'], [0.55, '#f6d08a'], [0.6, '#8a7a40'], [1, '#5a5226']], wx, ww);
        ctx.fillStyle = 'rgba(40, 24, 10, 0.7)';
        for (let p = wx + 40; p < wx + ww; p += 150) { ctx.fillRect(p, wy + 30, 5, wh - 30); ctx.fillRect(p - 22, wy + 40, 50, 4); }
        ctx.strokeStyle = '#c9a050'; ctx.lineWidth = 8; ctx.beginPath(); ctx.roundRect(wx, wy, ww, wh, 22); ctx.stroke();
    }
    // Brass lamps with warm glows between the windows.
    for (const lx of [720, 1300, 1880]) {
        const g = ctx.createRadialGradient(lx, 150, 4, lx, 150, 90);
        g.addColorStop(0, 'rgba(255, 220, 150, 0.85)'); g.addColorStop(1, 'rgba(255, 200, 120, 0)');
        ctx.fillStyle = g; ctx.fillRect(lx - 90, 60, 180, 180);
        ctx.fillStyle = '#d8b060'; ctx.beginPath(); ctx.arc(lx, 150, 12, 0, Math.PI * 2); ctx.fill();
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#6a1e22'], [1, '#3a0e10']]); // a red carpet
}

/** Pyramid: a hotel terrace at Giza at dusk: a balustrade, palms, and the pyramids against a violet sky. */
function paintGizaTerrace(ctx) {
    const r = rng(1869);
    vgrad(ctx, 0, HORIZON, [[0, '#3a2a5a'], [0.55, '#c86a4a'], [1, '#f0b070']]);
    glowDot(ctx, 1300, HORIZON - 40, 160, 'rgba(255, 190, 110, 0.5)'); // the sun just down
    // The three pyramids on the skyline, with their shaded faces.
    for (const [x, w, h] of [[620, 420, 230], [1000, 380, 210], [1290, 200, 110]]) {
        ctx.fillStyle = '#b07a4a'; ctx.beginPath(); ctx.moveTo(x - w / 2, HORIZON - 40); ctx.lineTo(x, HORIZON - 40 - h); ctx.lineTo(x + w / 2, HORIZON - 40); ctx.closePath(); ctx.fill();
        ctx.fillStyle = 'rgba(70, 40, 40, 0.45)'; ctx.beginPath(); ctx.moveTo(x, HORIZON - 40 - h); ctx.lineTo(x + w / 2, HORIZON - 40); ctx.lineTo(x + w / 8, HORIZON - 40); ctx.closePath(); ctx.fill();
    }
    ctx.fillStyle = '#c89a68'; ctx.fillRect(0, HORIZON - 40, PANO_W, 40); // the desert
    // Palms either side.
    for (const x of [180, 1820]) {
        ctx.strokeStyle = '#3a2a1a'; ctx.lineWidth = 12; ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.quadraticCurveTo(x + 20, HORIZON - 150, x + 5, HORIZON - 260); ctx.stroke();
        ctx.fillStyle = '#2a3a22';
        for (let k = 0; k < 8; k++) { const a = k / 8 * Math.PI * 2; ctx.beginPath(); ctx.ellipse(x + 5 + Math.cos(a) * 60, HORIZON - 260 + Math.sin(a) * 22, 70, 12, a, 0, Math.PI * 2); ctx.fill(); }
    }
    // A stone balustrade along the terrace.
    ctx.fillStyle = '#e8d8b8'; ctx.fillRect(0, HORIZON - 26, PANO_W, 10);
    for (let x = 10; x < PANO_W; x += 34) { ctx.fillStyle = r() < 0.5 ? '#dccaa4' : '#e4d2b0'; ctx.fillRect(x, HORIZON - 16, 14, 16); }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#b89870'], [1, '#7a5e40']]);
}

/** Golf: a golf clubhouse lounge: oak panelling, a window on the fairway and a flag, framed scorecards. */
function paintGolfClubhouse(ctx) {
    vgrad(ctx, 0, HORIZON, [[0, '#4a3220'], [1, '#5e4028']]);
    // A wide window on the course: sky, rolling fairway, a green with its flag.
    const wx = 640, wy = 70, ww = 760, wh = 260;
    vgrad(ctx, wy, wy + wh, [[0, '#9cc8e8'], [1, '#d8ecf4']], wx, ww);
    ctx.fillStyle = '#5a9a4a'; ctx.beginPath(); ctx.moveTo(wx, wy + 170); ctx.quadraticCurveTo(wx + 300, wy + 120, wx + ww, wy + 160); ctx.lineTo(wx + ww, wy + wh); ctx.lineTo(wx, wy + wh); ctx.closePath(); ctx.fill();
    ctx.fillStyle = '#7ab85a'; ctx.beginPath(); ctx.ellipse(wx + 520, wy + 175, 90, 18, 0, 0, Math.PI * 2); ctx.fill();
    ctx.strokeStyle = '#f4f4f4'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(wx + 530, wy + 175); ctx.lineTo(wx + 530, wy + 110); ctx.stroke();
    ctx.fillStyle = '#d83a2a'; ctx.beginPath(); ctx.moveTo(wx + 530, wy + 110); ctx.lineTo(wx + 560, wy + 120); ctx.lineTo(wx + 530, wy + 130); ctx.closePath(); ctx.fill();
    ctx.strokeStyle = '#2a1a0e'; ctx.lineWidth = 14; ctx.strokeRect(wx, wy, ww, wh);
    ctx.lineWidth = 6; ctx.beginPath(); ctx.moveTo(wx + ww / 2, wy); ctx.lineTo(wx + ww / 2, wy + wh); ctx.stroke();
    // Framed scorecards and a rack of clubs.
    for (const x of [160, 360, 1560, 1760]) { ctx.fillStyle = '#c8a060'; ctx.fillRect(x, 120, 120, 150); ctx.fillStyle = '#f4ecd8'; ctx.fillRect(x + 10, 130, 100, 130); }
    ctx.strokeStyle = '#b8b8b8'; ctx.lineWidth = 4;
    for (let k = 0; k < 6; k++) { ctx.beginPath(); ctx.moveTo(470 + k * 14, HORIZON - 30); ctx.lineTo(480 + k * 14, HORIZON - 190); ctx.stroke(); }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#2a4a2a'], [1, '#183018']]); // green carpet
}

/** Spider: a Victorian parlour at night: dark green wallpaper, gaslights, a mantel clock, and a cobweb in the corner. */
function paintSpiderParlour(ctx) {
    const r = rng(1870);
    vgrad(ctx, 0, HORIZON, [[0, '#1e3326'], [1, '#2c4632']]);
    // Damask wallpaper: rows of faint lozenges.
    ctx.fillStyle = 'rgba(200, 220, 170, 0.06)';
    for (let y = 30; y < HORIZON - 120; y += 60) for (let x = (y / 60 % 2) * 40; x < PANO_W; x += 80) {
        ctx.beginPath(); ctx.moveTo(x, y - 18); ctx.lineTo(x + 12, y); ctx.lineTo(x, y + 18); ctx.lineTo(x - 12, y); ctx.closePath(); ctx.fill();
    }
    // A dado rail and dark panelling below.
    ctx.fillStyle = '#3a2416'; ctx.fillRect(0, HORIZON - 120, PANO_W, HORIZON);
    ctx.fillStyle = '#5a3a22'; ctx.fillRect(0, HORIZON - 124, PANO_W, 8);
    // Gaslights on brass brackets, each a warm pool of light.
    for (const x of [300, 900, 1500]) {
        glowDot(ctx, x, 150, 140, 'rgba(255, 200, 120, 0.22)');
        ctx.fillStyle = '#b08a3a'; ctx.fillRect(x - 3, 160, 6, 40);
        ctx.fillStyle = 'rgba(255, 236, 190, 0.95)'; ctx.beginPath(); ctx.ellipse(x, 148, 14, 20, 0, 0, Math.PI * 2); ctx.fill();
    }
    // A marble mantel with a clock and two candlesticks.
    ctx.fillStyle = '#d8d2c4'; ctx.fillRect(1100, HORIZON - 200, 300, 18);
    ctx.fillStyle = '#2a1a10'; ctx.fillRect(1215, HORIZON - 260, 70, 60);
    ctx.fillStyle = '#efe6cc'; ctx.beginPath(); ctx.arc(1250, HORIZON - 232, 20, 0, Math.PI * 2); ctx.fill();
    for (const x of [1130, 1370]) { ctx.fillStyle = '#b08a3a'; ctx.fillRect(x, HORIZON - 250, 8, 50); glowDot(ctx, x + 4, HORIZON - 258, 22, 'rgba(255, 210, 120, 0.5)'); }
    // A cobweb in the top corner.
    ctx.strokeStyle = 'rgba(235, 235, 225, 0.35)'; ctx.lineWidth = 1.5;
    const cx = 0, cy = 0;
    for (let a = 0; a <= 6; a++) { const t = a / 6 * Math.PI / 2; ctx.beginPath(); ctx.moveTo(cx, cy); ctx.lineTo(cx + Math.cos(t) * 200, cy + Math.sin(t) * 200); ctx.stroke(); }
    for (let k = 1; k <= 5; k++) {
        ctx.beginPath();
        for (let a = 0; a <= 6; a++) { const t = a / 6 * Math.PI / 2, rr = k * 36 + r() * 6; a ? ctx.lineTo(cx + Math.cos(t) * rr, cy + Math.sin(t) * rr) : ctx.moveTo(cx + Math.cos(t) * rr, cy + Math.sin(t) * rr); }
        ctx.stroke();
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#4a2c1c'], [1, '#24140c']]);
}

/** FreeCell: a 1970s university computer room: a row of terminals with glowing orange plasma screens, a wall clock, strip lights. */
function paintTerminalRoom(ctx) {
    const r = rng(1978);
    vgrad(ctx, 0, HORIZON, [[0, '#cfc8b4'], [1, '#a8a08a']]);
    // Strip lights along the ceiling, and pinboards of printouts.
    for (let x = 60; x < PANO_W; x += 300) { ctx.fillStyle = 'rgba(255, 255, 240, 0.85)'; ctx.fillRect(x, 18, 200, 10); glowDot(ctx, x + 100, 24, 90, 'rgba(255, 255, 230, 0.25)'); }
    for (const x of [140, 1500]) {
        ctx.fillStyle = '#8a6a44'; ctx.fillRect(x, 90, 260, 150);
        for (let k = 0; k < 7; k++) { ctx.fillStyle = r() < 0.5 ? '#f4f0e0' : '#e8eef0'; ctx.fillRect(x + 12 + r() * 200, 100 + r() * 100, 40, 50); }
    }
    // A long desk of terminals: beige cases, the plasma screens glowing orange with lines of text.
    ctx.fillStyle = '#6a5a44'; ctx.fillRect(0, HORIZON - 70, PANO_W, 16);
    for (let x = 500; x < 1450; x += 190) {
        ctx.fillStyle = '#d8cfb4'; ctx.fillRect(x, HORIZON - 230, 150, 160);
        ctx.fillStyle = '#2a1408'; ctx.fillRect(x + 16, HORIZON - 214, 118, 100);
        glowDot(ctx, x + 75, HORIZON - 164, 80, 'rgba(255, 140, 40, 0.25)');
        ctx.fillStyle = 'rgba(255, 150, 50, 0.85)';
        for (let line = 0; line < 7; line++) ctx.fillRect(x + 24, HORIZON - 206 + line * 13, 30 + r() * 80, 4);
        ctx.fillStyle = '#c8bea0'; ctx.fillRect(x - 6, HORIZON - 86, 162, 16); // the keyboard
    }
    // A wall clock.
    ctx.fillStyle = '#f4f2ea'; ctx.beginPath(); ctx.arc(1024, 120, 40, 0, Math.PI * 2); ctx.fill();
    ctx.strokeStyle = '#2a2a2a'; ctx.lineWidth = 4; ctx.stroke();
    ctx.beginPath(); ctx.moveTo(1024, 120); ctx.lineTo(1024, 92); ctx.moveTo(1024, 120); ctx.lineTo(1044, 128); ctx.stroke();
    vgrad(ctx, HORIZON, PANO_H, [[0, '#7a7466'], [1, '#4a463e']]);
}

/** Echo Cave: a cavern of blue-grey rock, hung with stalactites, with crystals glowing in the walls and moonlight at the way in. */
function paintCavern(ctx) {
    const r = rng(1976);
    vgrad(ctx, 0, HORIZON, [[0, '#14161f'], [0.55, '#2b3040'], [1, '#3a3d48']]);
    // Layers of rock, each nearer one darker and rougher.
    for (const [y, rough, colour] of [[60, 50, 'rgba(70, 78, 100, 0.5)'], [150, 70, 'rgba(52, 58, 76, 0.75)'], [270, 60, 'rgba(38, 42, 56, 0.85)']]) {
        ctx.fillStyle = colour; ctx.beginPath(); ctx.moveTo(0, HORIZON);
        for (let x = 0; x <= PANO_W; x += 46) ctx.lineTo(x, y + r() * rough);
        ctx.lineTo(PANO_W, HORIZON); ctx.closePath(); ctx.fill();
    }
    // The way in, far off, with the moon in it.
    const mx = 830, my = HORIZON - 150;
    glowDot(ctx, mx, my, 330, 'rgba(150, 185, 235, 0.35)');
    ctx.fillStyle = '#7f9cc8'; ctx.beginPath(); ctx.ellipse(mx, my, 105, 130, 0.1, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#dfe9f8'; ctx.beginPath(); ctx.arc(mx + 24, my - 44, 26, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#33405c'; ctx.beginPath(); ctx.moveTo(mx - 110, my + 132); ctx.lineTo(mx - 60, my + 56); ctx.lineTo(mx, my + 92); ctx.lineTo(mx + 60, my + 46); ctx.lineTo(mx + 110, my + 132); ctx.closePath(); ctx.fill();
    // Clusters of crystal in the walls, each with its own light.
    for (const [x, y, colour, light] of [[170, 300, '#4fd8c8', '79, 216, 200'], [500, 250, '#9f86ea', '159, 134, 234'], [1180, 290, '#4fd8c8', '79, 216, 200'], [1480, 230, '#e8a24a', '232, 162, 74'], [1820, 310, '#9f86ea', '159, 134, 234']]) {
        glowDot(ctx, x, y, 150, `rgba(${light}, 0.38)`);
        for (let k = 0; k < 6; k++) {
            const lean = (k - 2.5) * 0.3, h = 46 + r() * 44, w = 9 + r() * 6;
            ctx.save(); ctx.translate(x + (k - 2.5) * 13, y + 20); ctx.rotate(lean); ctx.globalAlpha = 0.85;
            ctx.fillStyle = colour; ctx.beginPath(); ctx.moveTo(-w, 0); ctx.lineTo(-w, -h * 0.75); ctx.lineTo(0, -h); ctx.lineTo(w, -h * 0.75); ctx.lineTo(w, 0); ctx.closePath(); ctx.fill();
            ctx.fillStyle = 'rgba(255, 255, 255, 0.35)'; ctx.beginPath(); ctx.moveTo(-w, 0); ctx.lineTo(-w, -h * 0.75); ctx.lineTo(0, -h); ctx.lineTo(-w * 0.2, 0); ctx.closePath(); ctx.fill();
            ctx.restore();
        }
    }
    // Stalactites, and a few stalagmites to meet them.
    const spike = (x, y, w, h, colour) => { ctx.fillStyle = colour; ctx.beginPath(); ctx.moveTo(x - w, y); ctx.quadraticCurveTo(x - w * 0.2, y + h * 0.4, x, y + h); ctx.quadraticCurveTo(x + w * 0.2, y + h * 0.4, x + w, y); ctx.closePath(); ctx.fill(); };
    for (let x = 10; x < PANO_W; x += 34 + r() * 44) spike(x, 0, 16 + r() * 22, 50 + r() * 130, r() < 0.5 ? '#1b1e29' : '#232735');
    for (let x = 40; x < PANO_W; x += 120 + r() * 170) if (Math.abs(x - mx) > 150) spike(x, HORIZON, 24 + r() * 26, -(40 + r() * 90), '#20232f');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#33363f'], [1, '#1a1c22']]);
}

/** Klondike: a gold-rush cabin in the Yukon: log walls, a pot-bellied stove, an oil lamp, a window on snowy peaks. */
function paintYukonCabin(ctx) {
    const r = rng(1897);
    vgrad(ctx, 0, HORIZON, [[0, '#6a4426'], [1, '#4a2e18']]);
    // Log walls: rounded courses with dark chinking between them.
    for (let y = 0; y < HORIZON; y += 34) {
        vgrad(ctx, y, y + 30, [[0, '#8a5a32'], [0.5, '#9a6a3e'], [1, '#5a3a1e']]);
        ctx.fillStyle = 'rgba(30, 18, 8, 0.8)'; ctx.fillRect(0, y + 30, PANO_W, 4);
        for (let k = 0; k < 10; k++) { ctx.fillStyle = 'rgba(40, 24, 10, 0.35)'; ctx.fillRect(r() * PANO_W, y + 6 + r() * 18, 40 + r() * 80, 2); }
    }
    // The window: snowy peaks under a cold sky, four panes.
    const wx = 860, wy = 110, ww = 330, wh = 210;
    vgrad(ctx, wy, wy + wh, [[0, '#7fa6c8'], [0.6, '#c8dceb'], [1, '#e8f0f4']], wx, ww);
    ctx.fillStyle = '#eef4f8';
    for (const [x, peak, base] of [[wx + 20, wy + 70, 150], [wx + 140, wy + 40, 200], [wx + 260, wy + 90, 140]]) {
        ctx.beginPath(); ctx.moveTo(x - base / 2, wy + wh); ctx.lineTo(x + 40, peak); ctx.lineTo(x + base / 2 + 40, wy + wh); ctx.closePath(); ctx.fill();
    }
    ctx.fillStyle = '#2e4a3a'; for (let k = 0; k < 14; k++) { const x = wx + 10 + k * 24, h = 30 + r() * 30; ctx.beginPath(); ctx.moveTo(x, wy + wh); ctx.lineTo(x + 9, wy + wh - h); ctx.lineTo(x + 18, wy + wh); ctx.closePath(); ctx.fill(); }
    ctx.strokeStyle = '#3a2210'; ctx.lineWidth = 14; ctx.strokeRect(wx, wy, ww, wh);
    ctx.lineWidth = 7; ctx.beginPath(); ctx.moveTo(wx + ww / 2, wy); ctx.lineTo(wx + ww / 2, wy + wh); ctx.moveTo(wx, wy + wh / 2); ctx.lineTo(wx + ww, wy + wh / 2); ctx.stroke();
    // A pot-bellied stove glowing at the door, its pipe up the wall.
    const sx = 360;
    ctx.fillStyle = '#1e1e20'; ctx.fillRect(sx - 12, 0, 24, HORIZON - 190);
    ctx.beginPath(); ctx.ellipse(sx, HORIZON - 110, 70, 90, 0, 0, Math.PI * 2); ctx.fill();
    glowDot(ctx, sx, HORIZON - 100, 70, 'rgba(255, 120, 40, 0.5)');
    ctx.fillStyle = '#f08a30'; ctx.fillRect(sx - 26, HORIZON - 120, 52, 30);
    // An oil lamp on a shelf, a pick and a gold pan hung on the logs.
    ctx.fillStyle = '#3a2210'; ctx.fillRect(1480, 250, 220, 12);
    glowDot(ctx, 1590, 214, 120, 'rgba(255, 210, 130, 0.45)');
    blob(ctx, 1590, 222, 16, 26, '#f6d890');
    ctx.fillStyle = '#7a5a2a'; ctx.beginPath(); ctx.ellipse(1300, 190, 46, 14, 0, 0, Math.PI * 2); ctx.fill(); // the gold pan
    ctx.strokeStyle = '#4a3018'; ctx.lineWidth = 8; ctx.beginPath(); ctx.moveTo(1830, 120); ctx.lineTo(1830, 300); ctx.stroke(); // the pick's handle
    ctx.strokeStyle = '#5a5a62'; ctx.lineWidth = 10; ctx.beginPath(); ctx.moveTo(1780, 130); ctx.quadraticCurveTo(1830, 105, 1880, 130); ctx.stroke();
    vgrad(ctx, HORIZON, PANO_H, [[0, '#5a3a20'], [1, '#2a180c']]);
}

/** Pegbridge: a 1960s den: walnut panelling, a long low shelf of game boxes made to look like books, a starburst clock. */
function paintBookshelfDen(ctx) {
    const r = rng(1703);
    vgrad(ctx, 0, HORIZON, [[0, '#8a6440'], [1, '#6a4a2e']]);
    for (let x = 0; x < PANO_W; x += 36) { ctx.fillStyle = `rgba(40, 24, 10, ${0.12 + r() * 0.12})`; ctx.fillRect(x, 0, 3, HORIZON); } // panelling grooves
    // The bookshelf of games: tall spines in bold sixties colours, each with a band and a title bar.
    const spines = ['#c8402a', '#e8a030', '#2a6a8a', '#3a7a4a', '#d8c8a0', '#6a3a6a', '#1e1e22', '#b8322a'];
    for (const [x0, x1] of [[120, 760], [1290, 1930]]) {
        ctx.fillStyle = '#3a2614'; ctx.fillRect(x0 - 10, 330, x1 - x0 + 20, 16);
        for (let x = x0; x < x1;) {
            const w = 34 + r() * 16, h = 150 + r() * 30, col = spines[Math.floor(r() * spines.length)];
            ctx.fillStyle = col; ctx.fillRect(x, 330 - h, w, h);
            ctx.fillStyle = 'rgba(255, 255, 255, 0.75)'; ctx.fillRect(x + 4, 330 - h + 18, w - 8, 10);
            ctx.fillStyle = 'rgba(0, 0, 0, 0.35)'; ctx.fillRect(x + 4, 330 - h + 36, w - 8, 40);
            x += w + 3;
        }
    }
    // A starburst clock over a low sideboard, and a picture window on a lawn and a station wagon.
    const cx = 1024, cy = 150;
    ctx.strokeStyle = '#c8a050'; ctx.lineWidth = 4;
    for (let k = 0; k < 24; k++) { const a = k * Math.PI / 12, l = k % 2 ? 50 : 80; ctx.beginPath(); ctx.moveTo(cx + Math.cos(a) * 34, cy + Math.sin(a) * 34); ctx.lineTo(cx + Math.cos(a) * l, cy + Math.sin(a) * l); ctx.stroke(); }
    ctx.fillStyle = '#f2e6c8'; ctx.beginPath(); ctx.arc(cx, cy, 32, 0, Math.PI * 2); ctx.fill();
    ctx.strokeStyle = '#2a1a10'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(cx, cy); ctx.lineTo(cx + 18, cy - 10); ctx.moveTo(cx, cy); ctx.lineTo(cx - 4, cy - 24); ctx.stroke();
    vgrad(ctx, 230, 380, [[0, '#9fc8e8'], [0.6, '#cfe4f2'], [0.61, '#6aa04a'], [1, '#4a8a3a']], 860, 330);
    ctx.fillStyle = '#d8d0b8'; ctx.fillRect(990, 330, 120, 30); ctx.fillStyle = '#8a6a3a'; ctx.fillRect(990, 340, 120, 6); // the station wagon
    ctx.fillStyle = '#2a2a2a'; for (const x of [1012, 1088]) { ctx.beginPath(); ctx.arc(x, 362, 9, 0, Math.PI * 2); ctx.fill(); }
    ctx.strokeStyle = '#3a2614'; ctx.lineWidth = 10; ctx.strokeRect(860, 230, 330, 150);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#5a4026'], [1, '#2a1c10']]);
}

/** Threeways: a Dutch canal-house attic at dusk: beams, a round window on the gables and the canal, a lamp, a shelf of games. */
function paintCanalAttic(ctx) {
    const r = rng(1607);
    vgrad(ctx, 0, HORIZON, [[0, '#5a4636'], [1, '#3a2c22']]);
    // Roof beams, sloping in from both ends.
    ctx.fillStyle = '#2a1e16';
    for (let x = 0; x < PANO_W; x += 256) { ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x + 40, 0); ctx.lineTo(x + 140, HORIZON); ctx.lineTo(x + 100, HORIZON); ctx.closePath(); ctx.fill(); }
    // The round window: dusk over the canal and a row of gabled houses, lit windows doubled in the water.
    const wx = 1024, wy = 210, wr = 150;
    ctx.save(); ctx.beginPath(); ctx.arc(wx, wy, wr, 0, Math.PI * 2); ctx.clip();
    vgrad(ctx, wy - wr, wy + 10, [[0, '#3a3a6a'], [1, '#e89a6a']], wx - wr, wr * 2);
    const houses = ['#5a3a2a', '#3a2a2a', '#6a4a3a', '#4a3030', '#5a4232'];
    for (let k = 0; k < 6; k++) {
        const hx = wx - wr + k * 52, hw = 50, hh = 70 + r() * 40, top = wy + 20 - hh;
        ctx.fillStyle = houses[k % houses.length];
        ctx.beginPath(); ctx.moveTo(hx, wy + 20); ctx.lineTo(hx, top + 14); ctx.lineTo(hx + hw / 2, top - 10); ctx.lineTo(hx + hw, top + 14); ctx.lineTo(hx + hw, wy + 20); ctx.closePath(); ctx.fill();
        for (let j = 0; j < 3; j++) { ctx.fillStyle = r() < 0.6 ? '#f2c878' : '#2a2030'; ctx.fillRect(hx + 8 + (j % 2) * 20, top + 20 + Math.floor(j / 2) * 22, 10, 12); }
    }
    vgrad(ctx, wy + 20, wy + wr, [[0, '#2a3050'], [1, '#141828']], wx - wr, wr * 2);
    for (let k = 0; k < 30; k++) { ctx.fillStyle = 'rgba(242, 200, 120, 0.5)'; ctx.fillRect(wx - wr + r() * wr * 2, wy + 30 + r() * 80, 8 + r() * 10, 2); }
    ctx.restore();
    ctx.strokeStyle = '#2a1e16'; ctx.lineWidth = 14; ctx.beginPath(); ctx.arc(wx, wy, wr, 0, Math.PI * 2); ctx.stroke();
    ctx.lineWidth = 6; ctx.beginPath(); ctx.moveTo(wx - wr, wy); ctx.lineTo(wx + wr, wy); ctx.moveTo(wx, wy - wr); ctx.lineTo(wx, wy + wr); ctx.stroke();
    // A shelf of game boxes, and an oil lamp's glow.
    ctx.fillStyle = '#4a3020'; ctx.fillRect(220, 300, 420, 12);
    const boxes = ['#8a2a2a', '#2a5a8a', '#c8a050', '#3a6a3a', '#6a3a7a', '#a86a2a'];
    for (let k = 0, x = 230; k < 9; k++) { const w = 30 + r() * 30, h = 60 + r() * 50; ctx.fillStyle = boxes[k % boxes.length]; ctx.fillRect(x, 300 - h, w, h); x += w + 6; }
    glowDot(ctx, 1600, HORIZON - 140, 150, 'rgba(255, 200, 120, 0.4)');
    blob(ctx, 1600, HORIZON - 150, 22, 30, '#f2d088');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#4a3424'], [1, '#1e140c']]);
}

/** Y: a 1950s university common room: a blackboard of hexagons and proofs, tall Gothic windows, leather armchairs. */
function paintCommonRoom(ctx) {
    const r = rng(1501);
    vgrad(ctx, 0, HORIZON, [[0, '#8a7458'], [1, '#6a563e']]);
    for (let x = 0; x < PANO_W; x += 128) { // oak panelling, lower half
        ctx.strokeStyle = 'rgba(40, 26, 14, 0.5)'; ctx.lineWidth = 4;
        ctx.strokeRect(x + 10, HORIZON - 150, 108, 130);
    }
    // The blackboard: a triangle of hexagons and a scrawl of chalk.
    const bx = 660, by = 80, bw = 720, bh = 280;
    ctx.fillStyle = '#2a3a32'; ctx.fillRect(bx, by, bw, bh);
    ctx.strokeStyle = '#6a4a2a'; ctx.lineWidth = 12; ctx.strokeRect(bx, by, bw, bh);
    ctx.strokeStyle = 'rgba(240, 240, 230, 0.75)'; ctx.lineWidth = 2;
    const hex = (x, y, s) => { ctx.beginPath(); for (let k = 0; k <= 6; k++) { const a = Math.PI / 6 + k * Math.PI / 3; ctx.lineTo(x + s * Math.cos(a), y + s * Math.sin(a)); } ctx.stroke(); };
    for (let row = 0; row < 6; row++) for (let c = 0; c <= row; c++) hex(bx + 170 + (c - row / 2) * 30, by + 40 + row * 26, 15);
    ctx.font = 'italic 26px Georgia, serif'; ctx.fillStyle = 'rgba(240, 240, 230, 0.8)';
    for (const [t, y] of [['no draw: one winner', 90], ['Y \u2287 Hex', 140], ['n(n+1)/2', 190], ['\u2234 \u25b3 joined', 240]]) ctx.fillText(t, bx + 360 + r() * 40, by + y);
    // Tall Gothic windows on a grey Princeton sky.
    for (const x of [160, 420, 1540, 1800]) {
        vgrad(ctx, 70, 380, [[0, '#a8b4bc'], [1, '#d4d8d0']], x, 140);
        ctx.fillStyle = '#6a563e';
        ctx.beginPath(); ctx.moveTo(x - 6, 70); ctx.lineTo(x + 70, 20); ctx.lineTo(x + 146, 70); ctx.closePath(); ctx.fill();
        ctx.strokeStyle = '#3a2a1a'; ctx.lineWidth = 8; ctx.strokeRect(x, 70, 140, 310);
        ctx.lineWidth = 3;
        for (let k = 1; k < 4; k++) { ctx.beginPath(); ctx.moveTo(x, 70 + k * 78); ctx.lineTo(x + 140, 70 + k * 78); ctx.stroke(); }
        ctx.beginPath(); ctx.moveTo(x + 70, 70); ctx.lineTo(x + 70, 380); ctx.stroke();
    }
    // Leather armchairs and a standard lamp.
    for (const x of [300, 1660]) {
        blob(ctx, x, HORIZON - 40, 90, 50, '#6a2a1e');
        blob(ctx, x, HORIZON - 90, 80, 40, '#7a3424');
    }
    ctx.fillStyle = '#2a1a10'; ctx.fillRect(560, 150, 6, HORIZON - 150);
    glowDot(ctx, 563, 150, 120, 'rgba(255, 210, 140, 0.35)');
    blob(ctx, 563, 145, 34, 22, '#d8b878');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#5a4430'], [1, '#2a1e12']]);
}

/** L'Attaque: a staff officers' map room of about 1910: panelled walls, a great map, regimental colours, a window. */
function paintMapRoom(ctx) {
    const r = rng(1307);
    vgrad(ctx, 0, HORIZON, [[0, '#4a3526'], [1, '#2e2016']]);
    for (let x = 0; x < PANO_W; x += 128) { // panelling
        ctx.strokeStyle = 'rgba(20, 12, 6, 0.6)'; ctx.lineWidth = 4;
        ctx.strokeRect(x + 12, HORIZON - 170, 104, 150);
    }
    // The great map, with fronts drawn in red and blue.
    const mx = 700, my = 90, mw = 640, mh = 300;
    ctx.fillStyle = '#d8c89a'; ctx.fillRect(mx, my, mw, mh);
    ctx.strokeStyle = '#6a4a2a'; ctx.lineWidth = 10; ctx.strokeRect(mx, my, mw, mh);
    ctx.strokeStyle = 'rgba(90, 120, 150, 0.8)'; ctx.lineWidth = 5; // a river
    ctx.beginPath(); ctx.moveTo(mx + 20, my + 200); ctx.bezierCurveTo(mx + 200, my + 120, mx + 400, my + 260, mx + 620, my + 150); ctx.stroke();
    for (const [col, y0] of [['#b8322a', 230], ['#2c4f9a', 110]]) {
        ctx.strokeStyle = col; ctx.lineWidth = 4; ctx.setLineDash([12, 8]);
        ctx.beginPath(); ctx.moveTo(mx + 30, my + y0);
        for (let k = 1; k <= 8; k++) ctx.lineTo(mx + 30 + k * 72, my + y0 + (r() - 0.5) * 40);
        ctx.stroke(); ctx.setLineDash([]);
        for (let k = 0; k < 6; k++) { ctx.fillStyle = col; ctx.fillRect(mx + 60 + k * 95 + r() * 20, my + y0 - 12 + r() * 20, 14, 10); }
    }
    // Regimental colours on staffs either side, and a tall window.
    for (const [x, field] of [[560, '#b8322a'], [1420, '#2c4f9a']]) {
        ctx.fillStyle = '#c8a050'; ctx.fillRect(x, 60, 6, 340);
        ctx.fillStyle = field; ctx.fillRect(x + 6, 70, 110, 80);
        ctx.fillStyle = '#f2e6c8'; ctx.fillRect(x + 50, 70, 22, 80);
    }
    vgrad(ctx, 90, 380, [[0, '#9fb8c8'], [1, '#d8e0d8']], 1700, 180);
    ctx.strokeStyle = '#2a1a10'; ctx.lineWidth = 10; ctx.strokeRect(1700, 90, 180, 290);
    ctx.lineWidth = 5; ctx.beginPath(); ctx.moveTo(1790, 90); ctx.lineTo(1790, 380); ctx.moveTo(1700, 235); ctx.lineTo(1880, 235); ctx.stroke();
    // A desk lamp's glow.
    glowDot(ctx, 300, HORIZON - 120, 160, 'rgba(255, 200, 120, 0.35)');
    blob(ctx, 300, HORIZON - 130, 40, 18, '#2e5a3a');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#3a2a1a'], [1, '#140e08']]);
}

/** Outbreak: a bright laboratory: tiled walls, shelves of flasks, a microscope, and the city through the window. */
function paintLab(ctx) {
    const r = rng(1205);
    vgrad(ctx, 0, HORIZON, [[0, '#dfe8ea'], [1, '#c8d4d8']]);
    for (let y = 0; y < HORIZON; y += 32) for (let x = 0; x < PANO_W; x += 32) { // wall tiles
        ctx.strokeStyle = 'rgba(120, 140, 150, 0.25)'; ctx.strokeRect(x, y, 32, 32);
    }
    const flasks = ['#34c46a', '#9a4ad6', '#3aa0e0', '#e0a03a', '#e05a5a'];
    for (let bay = 0; bay < 8; bay++) {
        const cx = bay * 256 + 128;
        if (bay % 3 === 0) { // a window on the city
            vgrad(ctx, 120, 330, [[0, '#9fd0f0'], [1, '#d8eef8']], cx - 90, 180);
            for (let k = 0; k < 9; k++) {
                const h = 40 + r() * 110;
                ctx.fillStyle = `rgba(110, 140, 165, ${0.5 + r() * 0.3})`;
                ctx.fillRect(cx - 90 + k * 20, 330 - h, 18, h);
            }
            ctx.strokeStyle = '#8a9aa2'; ctx.lineWidth = 8; ctx.strokeRect(cx - 90, 120, 180, 210);
            ctx.lineWidth = 4; ctx.beginPath(); ctx.moveTo(cx, 120); ctx.lineTo(cx, 330); ctx.stroke();
            continue;
        }
        for (const sy of [170, 280]) { // shelves of flasks and bottles
            ctx.fillStyle = '#9aa6ab'; ctx.fillRect(cx - 110, sy, 220, 8);
            for (let k = 0; k < 6; k++) {
                const x = cx - 95 + k * 36, col = flasks[Math.floor(r() * flasks.length)];
                if (r() < 0.5) { // a conical flask
                    ctx.fillStyle = 'rgba(210, 230, 236, 0.9)';
                    ctx.beginPath(); ctx.moveTo(x - 4, sy - 56); ctx.lineTo(x + 4, sy - 56); ctx.lineTo(x + 14, sy); ctx.lineTo(x - 14, sy); ctx.closePath(); ctx.fill();
                    ctx.fillStyle = col; ctx.globalAlpha = 0.7;
                    ctx.beginPath(); ctx.moveTo(x - 9, sy - 22); ctx.lineTo(x + 9, sy - 22); ctx.lineTo(x + 14, sy); ctx.lineTo(x - 14, sy); ctx.closePath(); ctx.fill();
                    ctx.globalAlpha = 1;
                } else { // a bottle
                    ctx.fillStyle = col; ctx.globalAlpha = 0.6; ctx.fillRect(x - 10, sy - 44, 20, 44); ctx.globalAlpha = 1;
                    ctx.fillStyle = '#5a6a70'; ctx.fillRect(x - 6, sy - 54, 12, 10);
                }
            }
        }
    }
    // The bench along the wall, with a microscope.
    vgrad(ctx, HORIZON - 70, HORIZON, [[0, '#f4f6f6'], [1, '#c8d0d2']]);
    const mx = 1100;
    ctx.fillStyle = '#2a3236';
    ctx.fillRect(mx - 40, HORIZON - 86, 80, 16);
    ctx.fillRect(mx - 8, HORIZON - 200, 16, 120);
    ctx.save(); ctx.translate(mx, HORIZON - 200); ctx.rotate(-0.4); ctx.fillRect(-10, -70, 20, 80); ctx.restore();
    ctx.fillRect(mx - 30, HORIZON - 130, 60, 10);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#c8d0d2'], [1, '#8a979c']]);
}

/** Camelot: a torchlit great hall with heraldic banners, a round table and a tapestry of knights. */
function paintGreatHall(ctx) {
    const r = rng(1021);
    // Stone walls, block by block.
    vgrad(ctx, 0, HORIZON, [[0, '#2a221c'], [1, '#4a3c30']]);
    for (let y = 0; y < HORIZON; y += 40) for (let x = (y / 40) % 2 ? -30 : 0; x < PANO_W; x += 60) {
        ctx.fillStyle = `rgba(${90 + r() * 30}, ${76 + r() * 24}, ${60 + r() * 20}, 0.55)`;
        ctx.fillRect(x + 2, y + 2, 56, 36);
    }
    // Banners in heraldic colours between arched windows.
    const colours = [['#8a1c1c', '#e8c040'], ['#1c3a7a', '#f0f0e8'], ['#1c5a2a', '#e8c040'], ['#5a1c6a', '#f0f0e8']];
    for (let bay = 0; bay < 8; bay++) {
        const cx = bay * 256 + 128;
        if (bay % 2) {
            const [field, charge] = colours[(bay >> 1) % colours.length];
            ctx.fillStyle = '#3a2a1a'; ctx.fillRect(cx - 70, 70, 140, 8);
            ctx.fillStyle = field;
            ctx.beginPath(); ctx.moveTo(cx - 60, 78); ctx.lineTo(cx + 60, 78); ctx.lineTo(cx + 60, 340); ctx.lineTo(cx, 300); ctx.lineTo(cx - 60, 340); ctx.closePath(); ctx.fill();
            ctx.fillStyle = charge; // a simple cross or crown
            if (bay % 4 === 1) { ctx.fillRect(cx - 8, 110, 16, 150); ctx.fillRect(cx - 45, 160, 90, 16); }
            else { ctx.beginPath(); ctx.moveTo(cx - 36, 210); ctx.lineTo(cx - 36, 160); ctx.lineTo(cx - 18, 185); ctx.lineTo(cx, 150); ctx.lineTo(cx + 18, 185); ctx.lineTo(cx + 36, 160); ctx.lineTo(cx + 36, 210); ctx.closePath(); ctx.fill(); }
        } else {
            ctx.fillStyle = '#141018';
            ctx.beginPath(); ctx.moveTo(cx - 40, 330); ctx.lineTo(cx - 40, 160); ctx.arc(cx, 160, 40, Math.PI, 0); ctx.lineTo(cx + 40, 330); ctx.closePath(); ctx.fill();
            vgrad(ctx, 130, 330, [[0, 'rgba(60, 80, 140, 0.8)'], [1, 'rgba(30, 30, 60, 0.8)']], cx - 34, 68);
            ctx.fillStyle = '#e8eef8'; blob(ctx, cx + 12, 170, 6, 6, '#f4f2e0'); // the moon
            // Torches either side.
            for (const tx of [cx - 90, cx + 90]) {
                ctx.fillStyle = '#2a1a0c'; ctx.fillRect(tx - 4, 260, 8, 50);
                glowDot(ctx, tx, 250, 70, 'rgba(255, 160, 60, 0.55)');
                blob(ctx, tx, 248, 8, 16, '#ffcf6a');
            }
        }
    }
    // The round table, seen edge-on, with tall chairs.
    ctx.fillStyle = '#3a2412'; ctx.beginPath(); ctx.ellipse(1024, HORIZON - 40, 300, 34, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#5a3a1c'; ctx.beginPath(); ctx.ellipse(1024, HORIZON - 46, 296, 28, 0, 0, Math.PI * 2); ctx.fill();
    for (let k = 0; k < 9; k++) {
        const x = 760 + k * 66;
        ctx.fillStyle = '#2a1a0c'; ctx.fillRect(x - 12, HORIZON - 150, 24, 110);
        ctx.beginPath(); ctx.arc(x, HORIZON - 150, 12, Math.PI, 0); ctx.fill();
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#4a3c30'], [1, '#1a140e']]);
}

/** Lasca: a Berlin chess café of about 1911. Green walls with gilt whiplash lines, globe lamps, gilt mirrors, tall windows onto a gaslit street, marble tables set with boards. */
function paintKaffeehaus(ctx) {
    const r = rng(257);
    vgrad(ctx, 0, HORIZON, [[0, '#14231a'], [0.5, '#22382a'], [1, '#1a2b20']]);
    // Gilt Jugendstil whiplash lines along the frieze.
    ctx.strokeStyle = 'rgba(214, 178, 96, 0.55)'; ctx.lineWidth = 4;
    for (let x = 0; x < PANO_W; x += 128) {
        ctx.beginPath(); ctx.moveTo(x, 110);
        ctx.bezierCurveTo(x + 30, 40, x + 90, 160, x + 128, 90); ctx.stroke();
        ctx.beginPath(); ctx.arc(x + 64, 96, 9, 0, Math.PI * 2); ctx.stroke();
    }
    ctx.fillStyle = '#b8954e'; ctx.fillRect(0, 150, PANO_W, 5);
    // Tall arched windows onto a gaslit street at dusk, between gilt mirrors.
    for (let bay = 0; bay < 8; bay++) {
        const cx = bay * 256 + 128;
        if (bay % 2 === 0) {
            const wx = cx - 80, wy = 190, ww = 160, wh = 250;
            ctx.save(); ctx.beginPath();
            ctx.moveTo(wx, wy + wh); ctx.lineTo(wx, wy + 60); ctx.arc(cx, wy + 60, 80, Math.PI, 0); ctx.lineTo(wx + ww, wy + wh); ctx.closePath(); ctx.clip();
            vgrad(ctx, wy - 20, wy + wh, [[0, '#2b3460'], [0.55, '#6a5a7a'], [1, '#c88a5a']], wx, ww);
            for (let k = 0; k < 4; k++) { // the houses opposite, lit windows
                const hx = wx + k * 44 - 6, hh = 90 + r() * 70;
                ctx.fillStyle = '#1c1a26'; ctx.fillRect(hx, wy + wh - hh, 42, hh);
                for (let j = 0; j < 4; j++) if (r() < 0.6) { ctx.fillStyle = '#f2c27a'; ctx.fillRect(hx + 8 + (j % 2) * 16, wy + wh - hh + 12 + Math.floor(j / 2) * 26, 8, 12); }
            }
            ctx.fillStyle = '#111'; ctx.fillRect(cx + 40, wy + 120, 4, wh - 120); // a gas lamp
            glowDot(ctx, cx + 42, wy + 118, 34, 'rgba(255, 220, 140, 0.9)');
            ctx.restore();
            ctx.strokeStyle = '#3a2414'; ctx.lineWidth = 10;
            ctx.beginPath(); ctx.moveTo(wx, wy + wh); ctx.lineTo(wx, wy + 60); ctx.arc(cx, wy + 60, 80, Math.PI, 0); ctx.lineTo(wx + ww, wy + wh); ctx.stroke();
            ctx.lineWidth = 5; ctx.beginPath(); ctx.moveTo(cx, wy - 20); ctx.lineTo(cx, wy + wh); ctx.moveTo(wx, wy + 140); ctx.lineTo(wx + ww, wy + 140); ctx.stroke();
        } else {
            ctx.fillStyle = '#b8954e'; ctx.fillRect(cx - 74, 200, 148, 230);
            vgrad(ctx, 210, 420, [[0, '#4a5a52'], [0.5, '#6e7c70'], [1, '#3a463e']], cx - 62, 124);
            glowDot(ctx, cx - 10, 260, 50, 'rgba(255, 230, 170, 0.35)'); // a lamp seen in the glass
            ctx.fillStyle = 'rgba(255, 255, 255, 0.08)'; ctx.fillRect(cx - 50, 214, 14, 196);
        }
    }
    // Globe lamps on brass stems hanging from the ceiling.
    for (let x = 64; x < PANO_W; x += 256) {
        ctx.fillStyle = '#9c7a3a'; ctx.fillRect(x - 2, 0, 4, 120);
        glowDot(ctx, x, 132, 70, 'rgba(255, 214, 140, 0.55)');
        blob(ctx, x, 132, 20, 20, '#fff0c8');
    }
    // Dark wainscot, then marble tables set with boards, and bentwood chairs.
    vgrad(ctx, 440, HORIZON, [[0, '#3a2414'], [1, '#22140a']]);
    ctx.fillStyle = '#b8954e'; ctx.fillRect(0, 436, PANO_W, 5);
    for (let x = 60; x < PANO_W; x += 220 + r() * 60) {
        const ty = HORIZON - 34;
        ctx.fillStyle = '#e8e2d6'; ctx.beginPath(); ctx.ellipse(x, ty, 46, 10, 0, 0, Math.PI * 2); ctx.fill();
        ctx.fillStyle = '#2a1a10'; ctx.fillRect(x - 3, ty, 6, 34);
        ctx.fillStyle = '#6a4a2a'; ctx.fillRect(x - 18, ty - 6, 36, 5); // a board on the table
        ctx.strokeStyle = '#2a1a10'; ctx.lineWidth = 4; // a bentwood chair beside it
        ctx.beginPath(); ctx.arc(x + 64, ty - 14, 14, Math.PI, 0); ctx.moveTo(x + 50, ty - 14); ctx.lineTo(x + 50, ty + 34); ctx.moveTo(x + 78, ty - 14); ctx.lineTo(x + 78, ty + 34); ctx.moveTo(x + 46, ty + 8); ctx.lineTo(x + 82, ty + 8); ctx.stroke();
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#4a2c18'], [1, '#1c0f06']]);
}

function paintCastle(ctx) {
    const r = rng(17);
    vgrad(ctx, 0, HORIZON, [[0, '#5d6670'], [1, '#b8bcbf']]);
    for (let i = 0; i < 40; i++) blob(ctx, r() * PANO_W, 120 + r() * 300, 120 + r() * 140, 22 + r() * 30, 'rgba(90, 96, 104, 0.18)');
    // Rolling hills
    ctx.fillStyle = '#5d6b55';
    ctx.beginPath(); ctx.moveTo(0, HORIZON);
    for (let x = 0; x <= PANO_W; x += 32) ctx.lineTo(x, HORIZON - 30 - Math.sin(x / 170) * 18 - Math.sin(x / 61) * 6);
    ctx.lineTo(PANO_W, HORIZON); ctx.fill();
    // Castle walls, towers and banners all the way round
    const stone = '#6f6a62';
    ctx.fillStyle = stone;
    ctx.fillRect(0, HORIZON - 120, PANO_W, 120);
    for (let x = 0; x < PANO_W; x += 34) ctx.fillRect(x, HORIZON - 140, 20, 22);
    for (let i = 0; i < 7; i++) {
        const tx = 140 + i * 300 + r() * 40;
        ctx.fillStyle = '#5f5a53'; ctx.fillRect(tx - 40, HORIZON - 230, 80, 230);
        ctx.fillStyle = '#3f3a35';
        ctx.beginPath(); ctx.moveTo(tx - 50, HORIZON - 230); ctx.lineTo(tx, HORIZON - 320); ctx.lineTo(tx + 50, HORIZON - 230); ctx.fill();
        ctx.fillStyle = '#2a2623'; ctx.fillRect(tx - 8, HORIZON - 190, 16, 30);
        ctx.strokeStyle = '#2a2623'; ctx.lineWidth = 3;
        ctx.beginPath(); ctx.moveTo(tx, HORIZON - 320); ctx.lineTo(tx, HORIZON - 370); ctx.stroke();
        ctx.fillStyle = i % 2 ? '#2f5fd0' : '#c0392b';
        ctx.beginPath(); ctx.moveTo(tx, HORIZON - 370); ctx.lineTo(tx + 44, HORIZON - 358); ctx.lineTo(tx, HORIZON - 346); ctx.fill();
    }
    ctx.strokeStyle = 'rgba(40,36,32,0.35)'; ctx.lineWidth = 1;
    for (let y = HORIZON - 116; y < HORIZON; y += 14) { ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(PANO_W, y); ctx.stroke(); }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#55504a'], [1, '#2b2825']]);
}

function paintGroovy(ctx) {
    // A 1970s swirl in the original game box's orange / yellow / pink palette.
    const bands = ['#f39c12', '#f7d046', '#e8562a', '#e84393', '#fbe39a', '#d35400'];
    ctx.fillStyle = '#f7d046';
    ctx.fillRect(0, 0, PANO_W, PANO_H);
    for (const [cx, cy, turns] of [[840, 330, 1]]) {
        for (let i = 56; i >= 0; i--) {
            ctx.fillStyle = bands[i % bands.length];
            ctx.beginPath();
            for (let a = 0; a <= Math.PI * 2 + 0.01; a += 0.05) {
                const rad = i * 20 + Math.sin(a * 3 + i * 0.35 * turns) * 12;
                const x = cx + Math.cos(a + i * 0.12 * turns) * rad * 1.5;
                const y = cy + Math.sin(a + i * 0.12 * turns) * rad * 0.8;
                if (a === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
            }
            ctx.fill();
        }
    }
    // Flower-power daisies
    const r = rng(23);
    for (let i = 0; i < 22; i++) {
        const x = r() * PANO_W, y = 80 + r() * 400, s = 14 + r() * 22;
        for (let p = 0; p < 6; p++) blob(ctx, x + Math.cos(p) * s, y + Math.sin(p) * s, s * 0.7, s * 0.45, '#ffffff');
        blob(ctx, x, y, s * 0.55, s * 0.55, '#e84393');
    }
    vgrad(ctx, HORIZON + 40, PANO_H, [[0, '#9a3d10'], [1, '#4a1c06']]);
}

function paintLounge(ctx) {
    const r = rng(29);
    vgrad(ctx, 0, PANO_H, [[0, '#07110c'], [0.45, '#14261c'], [0.55, '#0c1711'], [1, '#040806']]);
    for (let i = 0; i < 90; i++) {
        const hue = r() > 0.5 ? '255, 196, 110' : '255, 150, 80';
        glowDot(ctx, r() * PANO_W, 160 + r() * 330, 10 + r() * 46, `rgba(${hue}, ${0.15 + r() * 0.35})`);
    }
    for (let i = 0; i < 8; i++) {
        const x = 128 + i * 256;
        ctx.fillStyle = '#c9a25c'; ctx.fillRect(x - 3, 250, 6, 40);
        glowDot(ctx, x, 245, 70, 'rgba(255, 214, 150, 0.55)');
    }
}

function paintTeaRoom(ctx) {
    const r = rng(31);
    vgrad(ctx, 0, PANO_H, [[0, '#d9cfb6'], [0.5, '#e8dfc6'], [0.52, '#7a6a48'], [1, '#463a24']]);
    for (let bay = 0; bay < 8; bay++) {
        const bx = bay * 256;
        if (bay === 2 || bay === 6) {
            // Open screen: a view of a snowy mountain and a maple branch
            vgrad(ctx, 120, 500, [[0, '#9cc3e4'], [1, '#e9eef2']], bx, 256);
            ctx.fillStyle = '#8b97a8';
            ctx.beginPath(); ctx.moveTo(bx, 500); ctx.lineTo(bx + 128, 280); ctx.lineTo(bx + 256, 500); ctx.fill();
            ctx.fillStyle = '#f4f6f8';
            ctx.beginPath(); ctx.moveTo(bx + 90, 345); ctx.lineTo(bx + 128, 280); ctx.lineTo(bx + 166, 345); ctx.lineTo(bx + 140, 335); ctx.lineTo(bx + 120, 350); ctx.fill();
            ctx.strokeStyle = '#4a2c1a'; ctx.lineWidth = 6;
            ctx.beginPath(); ctx.moveTo(bx + 256, 150); ctx.quadraticCurveTo(bx + 170, 170, bx + 120, 230); ctx.stroke();
            for (let i = 0; i < 26; i++) blob(ctx, bx + 120 + r() * 140, 140 + r() * 110, 9, 7, r() > 0.5 ? '#d64b2a' : '#e8883a');
        } else {
            ctx.fillStyle = '#f3ecd9';
            ctx.fillRect(bx + 10, 120, 236, 380);
        }
        ctx.fillStyle = '#5a3d22';
        ctx.fillRect(bx, 110, 12, 400); ctx.fillRect(bx + 244, 110, 12, 400);
        ctx.fillRect(bx, 110, 256, 12); ctx.fillRect(bx, 498, 256, 12);
        if (!(bay === 2 || bay === 6)) {
            for (let k = 1; k < 4; k++) ctx.fillRect(bx + k * 64 - 2, 120, 4, 380);
            for (let k = 1; k < 6; k++) ctx.fillRect(bx + 10, 120 + k * 63, 236, 4);
        }
    }
    ctx.fillStyle = '#3d2a17'; ctx.fillRect(0, 60, PANO_W, 50);
}

function paintPlayroom(ctx) {
    const r = rng(37);
    ctx.fillStyle = '#cfe6fb';
    ctx.fillRect(0, 0, PANO_W, PANO_H);
    const pops = ['#ff6b6b', '#ffd93d', '#6bcB77', '#4d96ff', '#c77dff'];
    for (let i = 0; i < 140; i++) blob(ctx, r() * PANO_W, 60 + r() * 400, 9, 9, pops[i % pops.length] + '66');
    // Shelf of toy blocks and a rainbow
    ctx.fillStyle = '#b07a4a'; ctx.fillRect(0, 360, PANO_W, 14);
    for (let x = 30; x < PANO_W; x += 70 + r() * 90) {
        const c = pops[Math.floor(r() * pops.length)], s = 40 + r() * 20;
        ctx.fillStyle = c; ctx.fillRect(x, 360 - s, s, s);
        ctx.fillStyle = 'rgba(255,255,255,0.85)';
        ctx.font = `800 ${Math.round(s * 0.7)}px "Segoe UI", sans-serif`;
        ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        ctx.fillText('ABCDEFG1234'[Math.floor(r() * 11)], x + s / 2, 360 - s / 2 + 2);
    }
    ['#ff6b6b', '#ffa94d', '#ffd93d', '#6bcB77', '#4d96ff', '#9775fa'].forEach((c, i) => {
        ctx.strokeStyle = c; ctx.lineWidth = 16;
        ctx.beginPath(); ctx.arc(1500, 330, 200 - i * 16, Math.PI, 0); ctx.stroke();
    });
    ctx.fillStyle = '#ffffff'; ctx.fillRect(0, 470, PANO_W, 40);
    vgrad(ctx, 510, PANO_H, [[0, '#d9b58a'], [1, '#8a6440']]);
}

function paintSynthwave(ctx) {
    const r = rng(41);
    vgrad(ctx, 0, HORIZON, [[0, '#07021a'], [0.55, '#3b0a5c'], [0.85, '#a3247a'], [1, '#ff8a5b']]);
    for (let i = 0; i < 260; i++) blob(ctx, r() * PANO_W, r() * 330, 1.2, 1.2, `rgba(255,255,255,${0.3 + r() * 0.7})`);
    // One big striped sun in the middle of the view
    for (const sx of [1024]) {
        const g = ctx.createLinearGradient(0, HORIZON - 240, 0, HORIZON);
        g.addColorStop(0, '#ffe66d'); g.addColorStop(1, '#ff3d7f');
        ctx.fillStyle = g;
        ctx.beginPath(); ctx.arc(sx, HORIZON - 20, 190, Math.PI, 0); ctx.fill();
        ctx.fillStyle = '#3b0a5c';
        for (let k = 0; k < 7; k++) ctx.fillRect(sx - 200, HORIZON - 120 + k * 16, 400, 3 + k * 1.6);
    }
    // Neon mountains
    ctx.fillStyle = '#12052a'; ctx.strokeStyle = '#ff4fd8'; ctx.lineWidth = 3;
    ctx.beginPath(); ctx.moveTo(0, HORIZON);
    for (let x = 0; x <= PANO_W; x += 64) ctx.lineTo(x, HORIZON - 40 - Math.abs(Math.sin(x / 210)) * 120 - (x % 128 ? 0 : 30));
    ctx.lineTo(PANO_W, HORIZON); ctx.closePath(); ctx.fill(); ctx.stroke();
    vgrad(ctx, HORIZON, PANO_H, [[0, '#1b0638'], [1, '#05010e']]);
}

function paintSpyHQ(ctx) {
    const r = rng(43);
    vgrad(ctx, 0, PANO_H, [[0, '#04080c'], [0.5, '#0b1720'], [1, '#020406']]);
    for (let i = 0; i < 8; i++) {
        const x = 40 + i * 256, y = 170, w = 200, h = 130;
        ctx.fillStyle = '#0d2a2a'; ctx.fillRect(x, y, w, h);
        ctx.strokeStyle = '#1de9b6'; ctx.lineWidth = 2; ctx.strokeRect(x, y, w, h);
        if (i % 3 === 0) {
            for (let k = 1; k < 5; k++) { ctx.beginPath(); ctx.arc(x + w / 2, y + h / 2, k * 14, 0, Math.PI * 2); ctx.stroke(); }
            ctx.beginPath(); ctx.moveTo(x + w / 2, y + h / 2); ctx.lineTo(x + w / 2 + 60, y + h / 2 - 30); ctx.stroke();
        } else if (i % 3 === 1) {
            ctx.fillStyle = '#1de9b6';
            for (let k = 0; k < 90; k++) ctx.fillRect(x + 10 + r() * (w - 20), y + 10 + r() * (h - 20), 3, 3);
        } else {
            ctx.fillStyle = '#7cf9a8';
            ctx.font = '14px Consolas, monospace';
            for (let row = 0; row < 7; row++) ctx.fillText(Array.from({ length: 18 }, () => '01ABCDEF'[Math.floor(r() * 8)]).join(''), x + 10, y + 22 + row * 16);
        }
        glowDot(ctx, x + w / 2, y + h / 2, 160, 'rgba(29, 233, 182, 0.12)');
    }
    ctx.strokeStyle = 'rgba(29, 233, 182, 0.15)'; ctx.lineWidth = 1;
    for (let x = 0; x < PANO_W; x += 32) { ctx.beginPath(); ctx.moveTo(x, 360); ctx.lineTo(x, 500); ctx.stroke(); }
}

function paintSavanna(ctx) {
    const r = rng(47);
    vgrad(ctx, 0, HORIZON, [[0, '#2a1b4d'], [0.45, '#8c3b5a'], [0.8, '#e0703a'], [1, '#f8c070']]);
    // Low sun with a soft halo
    glowDot(ctx, 1000, HORIZON - 70, 260, 'rgba(255, 200, 120, 0.55)');
    blob(ctx, 1000, HORIZON - 70, 75, 75, '#ffd98a');
    // Distant hills and plain
    ctx.fillStyle = '#7a3a2a';
    ctx.beginPath(); ctx.moveTo(0, HORIZON);
    for (let x = 0; x <= PANO_W; x += 40) ctx.lineTo(x, HORIZON - 28 - Math.sin(x / 230) * 22 - Math.sin(x / 71) * 6);
    ctx.lineTo(PANO_W, HORIZON); ctx.fill();
    vgrad(ctx, HORIZON, PANO_H, [[0, '#5a2a18'], [1, '#2a1208']]);
    // Acacia trees: thin trunks with flat, layered canopies
    ctx.fillStyle = '#1c0d08';
    for (const [x, s] of [[260, 1.3], [620, 0.8], [1420, 1.5], [1760, 0.9], [1950, 0.7]]) {
        const base = HORIZON + 4, top = base - 150 * s;
        ctx.beginPath(); ctx.moveTo(x - 5 * s, base); ctx.lineTo(x - 2 * s, top + 20 * s); ctx.lineTo(x + 3 * s, top + 20 * s); ctx.lineTo(x + 6 * s, base); ctx.fill();
        ctx.lineWidth = 4 * s; ctx.strokeStyle = '#1c0d08';
        for (const dx of [-40, 40]) { ctx.beginPath(); ctx.moveTo(x, top + 40 * s); ctx.lineTo(x + dx * s, top + 8 * s); ctx.stroke(); }
        blob(ctx, x, top, 110 * s, 18 * s, '#1c0d08');
        blob(ctx, x - 30 * s, top - 10 * s, 70 * s, 12 * s, '#1c0d08');
        blob(ctx, x + 35 * s, top - 8 * s, 60 * s, 11 * s, '#1c0d08');
    }
    // Tall grass along the horizon
    ctx.strokeStyle = 'rgba(30, 14, 6, 0.9)'; ctx.lineWidth = 2;
    for (let i = 0; i < 900; i++) {
        const x = r() * PANO_W, h = 6 + r() * 22;
        ctx.beginPath(); ctx.moveTo(x, HORIZON + 4); ctx.lineTo(x + (r() - 0.5) * 8, HORIZON + 4 - h); ctx.stroke();
    }
    // Birds
    ctx.strokeStyle = 'rgba(30, 14, 20, 0.8)'; ctx.lineWidth = 2.5;
    for (let i = 0; i < 9; i++) {
        const x = 700 + r() * 700, y = 180 + r() * 140, s = 6 + r() * 6;
        ctx.beginPath(); ctx.moveTo(x - s, y); ctx.quadraticCurveTo(x - s / 2, y - s / 2, x, y); ctx.quadraticCurveTo(x + s / 2, y - s / 2, x + s, y); ctx.stroke();
    }
}

/** A television studio: dark flats, a lighting rig, rows of empty seats and one keen member of the audience. */
function paintQuizStudio(ctx) {
    const w = ctx.canvas.width, h = ctx.canvas.height;
    const g = ctx.createLinearGradient(0, 0, 0, h);
    g.addColorStop(0, '#12080f'); g.addColorStop(0.45, '#3a1630'); g.addColorStop(1, '#1a0b16');
    ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = '#0c070b'; ctx.fillRect(0, h * 0.07, w, h * 0.012); ctx.fillRect(0, h * 0.12, w, h * 0.012);
    for (let k = 0; k < 24; k++) { // lamps on the rig, each with a soft beam
        const x = (k + 0.5) * w / 24, warm = k % 3 ? '255, 214, 150' : '240, 120, 190';
        const beam = ctx.createLinearGradient(0, h * 0.13, 0, h * 0.6);
        beam.addColorStop(0, `rgba(${warm}, 0.22)`); beam.addColorStop(1, `rgba(${warm}, 0)`);
        ctx.fillStyle = beam; ctx.beginPath();
        ctx.moveTo(x - 6, h * 0.14); ctx.lineTo(x + 6, h * 0.14); ctx.lineTo(x + w / 26, h * 0.6); ctx.lineTo(x - w / 26, h * 0.6); ctx.fill();
        ctx.fillStyle = '#1c1218'; ctx.fillRect(x - 9, h * 0.11, 18, h * 0.03);
        ctx.fillStyle = `rgb(${warm})`; ctx.beginPath(); ctx.arc(x, h * 0.143, 6, 0, 7); ctx.fill();
    }
    for (let row = 0; row < 4; row++) // seats
        for (let x = (row % 2) * 24; x < w; x += 48) {
            ctx.fillStyle = `rgb(${70 + row * 16}, ${20 + row * 5}, ${40 + row * 8})`;
            ctx.beginPath(); ctx.arc(x + 20, h * (0.47 + row * 0.03), 17, Math.PI, 0); ctx.fill();
            ctx.fillRect(x + 3, h * (0.47 + row * 0.03), 34, h * 0.03);
        }
    ctx.fillStyle = '#c99a78'; ctx.beginPath(); ctx.arc(w * 0.31, h * 0.478, 10, 0, 7); ctx.fill();
}

function paintMeadow(ctx) {
    const r = rng(53);
    vgrad(ctx, 0, HORIZON, [[0, '#5fb0f0'], [0.7, '#a9dcff'], [1, '#e8f6ff']]);
    glowDot(ctx, 1500, 160, 220, 'rgba(255, 250, 210, 0.7)');
    blob(ctx, 1500, 160, 60, 60, '#fff7c2');
    // Fluffy clouds
    for (let i = 0; i < 9; i++) {
        const x = r() * PANO_W, y = 80 + r() * 200, s = 0.6 + r() * 0.9;
        for (let k = 0; k < 5; k++) blob(ctx, x + (k - 2) * 38 * s, y + Math.sin(k * 1.7) * 10 * s, 46 * s, 30 * s, 'rgba(255,255,255,0.92)');
    }
    // Rolling hills, far to near
    [['#8fcf7a', 70, 260], ['#6fbf5f', 40, 170], ['#58a84b', 18, 110]].forEach(([c, lift, wave], k) => {
        ctx.fillStyle = c;
        ctx.beginPath(); ctx.moveTo(0, HORIZON + 2);
        for (let x = 0; x <= PANO_W; x += 20) ctx.lineTo(x, HORIZON - lift - Math.sin(x / wave + k * 2) * lift * 0.5);
        ctx.lineTo(PANO_W, HORIZON + 2); ctx.fill();
    });
    // Round trees
    for (const [x, s] of [[180, 1.2], [520, 0.8], [880, 1], [1240, 0.7], [1700, 1.3], [1960, 0.9]]) {
        ctx.fillStyle = '#6b4a2a'; ctx.fillRect(x - 6 * s, HORIZON - 70 * s, 12 * s, 70 * s);
        blob(ctx, x, HORIZON - 95 * s, 48 * s, 44 * s, '#3f8f3a');
        blob(ctx, x - 18 * s, HORIZON - 82 * s, 30 * s, 26 * s, '#4ea446');
    }
    // Flowers along the horizon
    for (let i = 0; i < 260; i++) blob(ctx, r() * PANO_W, HORIZON - 6 + r() * 8, 3, 3, ['#ffffff', '#ffd93d', '#ff8fab', '#c77dff'][i % 4]);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#5aa84c'], [1, '#2f6e2a']]);
}

/** Knockabout: a seaside pier at sunset, strung with lights, with a big wheel and a games arcade. */
function paintPierArcade(ctx) {
    const r = rng(83);
    vgrad(ctx, 0, HORIZON, [[0, '#2c3e7a'], [0.45, '#b45a8c'], [0.8, '#f59a5b'], [1, '#ffd27a']]);
    glowDot(ctx, 1300, HORIZON - 40, 260, 'rgba(255, 200, 120, 0.6)');
    blob(ctx, 1300, HORIZON - 30, 70, 70, '#ffe7a8');
    // The sea, and the pier running out over it.
    vgrad(ctx, HORIZON - 70, HORIZON, [[0, '#4a5f9a'], [1, '#2a3a6a']]);
    for (let i = 0; i < 70; i++) { ctx.fillStyle = 'rgba(255, 210, 150, 0.35)'; ctx.fillRect(1180 + r() * 240, HORIZON - 66 + r() * 60, 20 + r() * 40, 2); }
    // Big wheel.
    const wx = 520, wy = HORIZON - 250, wr = 170;
    ctx.strokeStyle = '#1b1f3a'; ctx.lineWidth = 8;
    ctx.beginPath(); ctx.arc(wx, wy, wr, 0, Math.PI * 2); ctx.stroke();
    for (let k = 0; k < 12; k++) {
        const a = k * Math.PI / 6;
        ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(wx, wy); ctx.lineTo(wx + Math.cos(a) * wr, wy + Math.sin(a) * wr); ctx.stroke();
        blob(ctx, wx + Math.cos(a) * wr, wy + Math.sin(a) * wr + 14, 16, 12, ['#e53935', '#fdd835', '#1e88e5', '#43a047'][k % 4]);
        glowDot(ctx, wx + Math.cos(a) * wr, wy + Math.sin(a) * wr, 10, 'rgba(255, 240, 180, 0.9)');
    }
    ctx.lineWidth = 10; ctx.beginPath(); ctx.moveTo(wx - 120, HORIZON - 70); ctx.lineTo(wx, wy); ctx.lineTo(wx + 120, HORIZON - 70); ctx.stroke();
    // Arcade building with a neon sign.
    ctx.fillStyle = '#20233f'; ctx.fillRect(900, HORIZON - 260, 520, 190);
    ctx.fillStyle = '#2d3156'; ctx.beginPath(); ctx.moveTo(880, HORIZON - 258); ctx.lineTo(1160, HORIZON - 340); ctx.lineTo(1440, HORIZON - 258); ctx.closePath(); ctx.fill();
    glowDot(ctx, 1160, HORIZON - 210, 120, 'rgba(255, 80, 160, 0.35)');
    ctx.font = '900 64px "Segoe UI", system-ui, sans-serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    ctx.fillStyle = '#ff6ec7'; ctx.fillText('ARCADE', 1160, HORIZON - 210);
    for (let k = 0; k < 6; k++) { ctx.fillStyle = k % 2 ? '#ffd54f' : '#4fc3f7'; ctx.fillRect(930 + k * 82, HORIZON - 150, 56, 70); }
    // Strings of bulbs across the sky.
    for (const [y0, sag] of [[HORIZON - 380, 60], [HORIZON - 330, 50]]) {
        for (let x = 0; x <= PANO_W; x += 26) {
            const u = (x % 512) / 512, y = y0 + Math.sin(u * Math.PI) * sag;
            glowDot(ctx, x, y, 7, ['rgba(255, 230, 140, 0.95)', 'rgba(255, 120, 160, 0.95)', 'rgba(140, 220, 255, 0.95)'][(x / 26) % 3]);
        }
    }
    // Railings along the pier.
    ctx.fillStyle = '#efe6d8'; ctx.fillRect(0, HORIZON - 40, PANO_W, 6); ctx.fillRect(0, HORIZON - 18, PANO_W, 5);
    for (let x = 10; x < PANO_W; x += 60) ctx.fillRect(x, HORIZON - 44, 6, 44);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#8a6a4a'], [1, '#4a3424']]);
}

/** Rainbow Trail: a cottage garden after the rain, a rainbow over the hills, a hot-air balloon and a picket fence. */
function paintRainbowGarden(ctx) {
    const r = rng(71);
    vgrad(ctx, 0, HORIZON, [[0, '#7cc4f2'], [0.65, '#bfe5fb'], [1, '#f4fbff']]);
    // The rainbow, wide behind the hills.
    ['#e53935', '#fb8c00', '#fdd835', '#43a047', '#1e88e5', '#8e24aa'].forEach((c, k) => {
        ctx.strokeStyle = c; ctx.globalAlpha = 0.55; ctx.lineWidth = 26;
        ctx.beginPath(); ctx.arc(1100, HORIZON + 40, 620 - k * 26, Math.PI, 0); ctx.stroke();
    });
    ctx.globalAlpha = 1;
    for (let i = 0; i < 7; i++) {
        const x = r() * PANO_W, y = 70 + r() * 170, s = 0.6 + r() * 0.8;
        for (let k = 0; k < 5; k++) blob(ctx, x + (k - 2) * 36 * s, y + Math.sin(k * 1.9) * 9 * s, 44 * s, 28 * s, 'rgba(255,255,255,0.94)');
    }
    // A striped hot-air balloon.
    const bx = 420, by = 190;
    ['#e53935', '#fdd835', '#1e88e5', '#fdd835', '#e53935'].forEach((c, k) => blob(ctx, bx, by, 70 - k * 14, 84, c));
    ctx.strokeStyle = '#6d4c41'; ctx.lineWidth = 3;
    ctx.beginPath(); ctx.moveTo(bx - 40, by + 66); ctx.lineTo(bx - 14, by + 120); ctx.moveTo(bx + 40, by + 66); ctx.lineTo(bx + 14, by + 120); ctx.stroke();
    ctx.fillStyle = '#8d6e63'; ctx.fillRect(bx - 16, by + 118, 32, 24);
    // Soft hills.
    [['#a5d98a', 80, 300], ['#86c96d', 46, 190], ['#69b552', 20, 120]].forEach(([c, lift, wave], k) => {
        ctx.fillStyle = c;
        ctx.beginPath(); ctx.moveTo(0, HORIZON + 2);
        for (let x = 0; x <= PANO_W; x += 20) ctx.lineTo(x, HORIZON - lift - Math.sin(x / wave + k * 3) * lift * 0.5);
        ctx.lineTo(PANO_W, HORIZON + 2); ctx.fill();
    });
    // A cottage with a red roof.
    ctx.fillStyle = '#fff3e0'; ctx.fillRect(1560, HORIZON - 150, 200, 120);
    ctx.fillStyle = '#c62828'; ctx.beginPath(); ctx.moveTo(1540, HORIZON - 148); ctx.lineTo(1660, HORIZON - 230); ctx.lineTo(1780, HORIZON - 148); ctx.closePath(); ctx.fill();
    ctx.fillStyle = '#5d4037'; ctx.fillRect(1640, HORIZON - 90, 40, 60);
    ctx.fillStyle = '#90caf9'; ctx.fillRect(1580, HORIZON - 125, 40, 34); ctx.fillRect(1700, HORIZON - 125, 40, 34);
    // White picket fence and flower beds.
    ctx.fillStyle = '#fafafa';
    ctx.fillRect(0, HORIZON - 44, PANO_W, 8); ctx.fillRect(0, HORIZON - 22, PANO_W, 8);
    for (let x = 6; x < PANO_W; x += 30) {
        ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.lineTo(x, HORIZON - 58); ctx.lineTo(x + 8, HORIZON - 68); ctx.lineTo(x + 16, HORIZON - 58); ctx.lineTo(x + 16, HORIZON); ctx.fill();
    }
    for (let i = 0; i < 420; i++) blob(ctx, r() * PANO_W, HORIZON - 4 + r() * 10, 4, 4, ['#ffffff', '#ffd93d', '#ff8fab', '#c77dff', '#ff7043'][i % 5]);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#6cbf55'], [1, '#3a7f30']]);
}

function paintFamilyDen(ctx) {
    const r = rng(61);
    // Striped wallpaper with a dado rail
    ctx.fillStyle = '#f3e3c3'; ctx.fillRect(0, 0, PANO_W, HORIZON);
    for (let x = 0; x < PANO_W; x += 48) { ctx.fillStyle = 'rgba(190, 120, 90, 0.18)'; ctx.fillRect(x, 0, 18, HORIZON); }
    ctx.fillStyle = '#7a4a2a'; ctx.fillRect(0, HORIZON - 120, PANO_W, 14);
    ctx.fillStyle = '#b98a5e'; ctx.fillRect(0, HORIZON - 106, PANO_W, 106);
    // A window onto the garden, with curtains
    const wx = 820, wy = 90, ww = 420, wh = 250;
    vgrad(ctx, wy, wy + wh, [[0, '#8fd0f7'], [0.7, '#cdebfb'], [1, '#7cc36a']], wx, ww);
    for (let i = 0; i < 6; i++) blob(ctx, wx + 40 + r() * (ww - 80), wy + wh - 30 - r() * 40, 40, 30, '#4f9d43');
    ctx.strokeStyle = '#fdfaf2'; ctx.lineWidth = 14; ctx.strokeRect(wx, wy, ww, wh);
    ctx.lineWidth = 8; ctx.beginPath(); ctx.moveTo(wx + ww / 2, wy); ctx.lineTo(wx + ww / 2, wy + wh); ctx.moveTo(wx, wy + wh / 2); ctx.lineTo(wx + ww, wy + wh / 2); ctx.stroke();
    for (const side of [-1, 1]) {
        ctx.fillStyle = '#c0392b';
        const cx = side < 0 ? wx - 40 : wx + ww + 40;
        ctx.beginPath(); ctx.moveTo(cx - 50, wy - 30); ctx.lineTo(cx + 50, wy - 30); ctx.quadraticCurveTo(cx + 10 * side, wy + wh / 2, cx + 40, wy + wh + 30); ctx.lineTo(cx - 40, wy + wh + 30); ctx.closePath(); ctx.fill();
        ctx.fillStyle = 'rgba(255, 255, 255, 0.25)';
        for (let y = wy - 20; y < wy + wh + 20; y += 26) ctx.fillRect(cx - 30, y, 60, 6);
    }
    // Bookshelf, a standard lamp and framed pictures
    ctx.fillStyle = '#6b4226'; ctx.fillRect(260, 120, 300, HORIZON - 120);
    for (let s = 0; s < 4; s++) {
        const y = 140 + s * 90;
        ctx.fillStyle = '#4a2c18'; ctx.fillRect(270, y + 70, 280, 10);
        for (let x = 278; x < 540;) {
            const bw = 14 + r() * 18, bh = 46 + r() * 22;
            ctx.fillStyle = ['#2e86de', '#e74c3c', '#27ae60', '#f39c12', '#8e44ad', '#16a085'][Math.floor(r() * 6)];
            ctx.fillRect(x, y + 70 - bh, bw, bh); x += bw + 2;
        }
    }
    ctx.fillStyle = '#3d2b1f'; ctx.fillRect(1500, 150, 8, HORIZON - 150);
    ctx.fillStyle = '#f6d58a'; ctx.beginPath(); ctx.moveTo(1450, 150); ctx.lineTo(1558, 150); ctx.lineTo(1530, 80); ctx.lineTo(1478, 80); ctx.closePath(); ctx.fill();
    glowDot(ctx, 1504, 160, 170, 'rgba(255, 220, 140, 0.45)');
    for (const [x, y, fw, fh, c] of [[1650, 120, 160, 120, '#5b8c5a'], [1860, 150, 110, 140, '#d98e48'], [80, 140, 130, 100, '#4a78b5']]) {
        ctx.fillStyle = '#8a6a3a'; ctx.fillRect(x - 10, y - 10, fw + 20, fh + 20);
        ctx.fillStyle = c; ctx.fillRect(x, y, fw, fh);
        blob(ctx, x + fw / 2, y + fh * 0.7, fw * 0.4, fh * 0.2, 'rgba(255,255,255,0.3)');
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#8f3b2e'], [1, '#4f1d16']]);
}

function paintPalaceCourtyard(ctx) {
    const r = rng(67);
    vgrad(ctx, 0, HORIZON, [[0, '#3f7fc4'], [0.6, '#9fd0f0'], [1, '#f6e3c0']]);
    // Distant domes and chhatris above the wall
    for (const [x, s] of [[240, 1], [700, 1.4], [1180, 0.9], [1620, 1.3], [1960, 0.8]]) {
        const base = HORIZON - 170;
        ctx.fillStyle = '#d9a066';
        ctx.fillRect(x - 60 * s, base - 50 * s, 120 * s, 50 * s);
        ctx.beginPath(); ctx.ellipse(x, base - 50 * s, 62 * s, 58 * s, 0, Math.PI, 0); ctx.fill();
        ctx.fillStyle = '#c8894f'; ctx.fillRect(x - 3 * s, base - 128 * s, 6 * s, 22 * s);
        blob(ctx, x, base - 128 * s, 7 * s, 7 * s, '#e8c35a');
    }
    // Red sandstone arcade
    ctx.fillStyle = '#b5563a'; ctx.fillRect(0, HORIZON - 180, PANO_W, 180);
    ctx.fillStyle = '#9a4430'; ctx.fillRect(0, HORIZON - 190, PANO_W, 16);
    for (let x = 30; x < PANO_W; x += 140) {
        ctx.fillStyle = '#4a1f16';
        ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.lineTo(x, HORIZON - 100);
        ctx.quadraticCurveTo(x, HORIZON - 150, x + 50, HORIZON - 160); ctx.quadraticCurveTo(x + 100, HORIZON - 150, x + 100, HORIZON - 100);
        ctx.lineTo(x + 100, HORIZON); ctx.closePath(); ctx.fill();
        ctx.strokeStyle = 'rgba(240, 200, 140, 0.55)'; ctx.lineWidth = 4; ctx.stroke();
        glowDot(ctx, x + 50, HORIZON - 70, 40, 'rgba(255, 190, 110, 0.25)');
    }
    // Hanging lanterns and bunting
    for (let x = 100; x < PANO_W; x += 280) blob(ctx, x, HORIZON - 120 + r() * 10, 9, 13, '#f2b33d');
    ctx.strokeStyle = 'rgba(80, 30, 20, 0.6)'; ctx.lineWidth = 2;
    ctx.beginPath(); for (let x = 0; x <= PANO_W; x += 20) ctx.lineTo(x, HORIZON - 196 + Math.sin(x / 70) * 8); ctx.stroke();
    for (let x = 10; x < PANO_W; x += 40) {
        ctx.fillStyle = ['#e63946', '#f4a261', '#2a9d8f', '#e9c46a'][Math.floor(x / 40) % 4];
        const y = HORIZON - 196 + Math.sin(x / 70) * 8;
        ctx.beginPath(); ctx.moveTo(x - 10, y); ctx.lineTo(x + 10, y); ctx.lineTo(x, y + 18); ctx.closePath(); ctx.fill();
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#c98a5c'], [1, '#8a5232']]);
}

function paintTavern(ctx) {
    const r = rng(53);
    // Plastered stone wall with timber framing
    drawNoise(ctx, PANO_W, '#5b4a3a', '#2a1f16', 59, 40000, 0.25);
    vgrad(ctx, 0, HORIZON, [[0, 'rgba(20,12,6,0.6)'], [1, 'rgba(20,12,6,0)']]);
    ctx.fillStyle = '#2b1a0d';
    ctx.fillRect(0, 120, PANO_W, 26);
    ctx.fillRect(0, HORIZON - 40, PANO_W, 30);
    for (let x = 60; x < PANO_W; x += 300) {
        ctx.fillRect(x, 0, 28, HORIZON);
        ctx.save(); ctx.translate(x + 14, 146); ctx.rotate(0.6); ctx.fillRect(0, 0, 18, 190); ctx.restore();
    }
    // Lanterns with warm glow
    for (let x = 210; x < PANO_W; x += 300) {
        glowDot(ctx, x, 250, 150, 'rgba(255, 170, 70, 0.35)');
        ctx.fillStyle = '#1a120c'; ctx.fillRect(x - 2, 146, 4, 70);
        ctx.fillStyle = '#ffcf7a'; ctx.fillRect(x - 16, 216, 32, 44);
        ctx.strokeStyle = '#1a120c'; ctx.lineWidth = 4; ctx.strokeRect(x - 16, 216, 32, 44);
    }
    // Barrels along the wall
    for (let x = 120; x < PANO_W; x += 190 + r() * 120) {
        const y = HORIZON - 40;
        ctx.fillStyle = '#5a3418';
        ctx.beginPath(); ctx.ellipse(x, y - 60, 52, 70, 0, 0, Math.PI * 2); ctx.fill();
        ctx.strokeStyle = '#2a1a0e'; ctx.lineWidth = 7;
        for (const dy of [-110, -60, -10]) { ctx.beginPath(); ctx.ellipse(x, y + dy, 50, 10, 0, 0, Math.PI); ctx.stroke(); }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#2e1d10'], [1, '#120a04']]);
}

function paintNordic(ctx) {
    const r = rng(61);
    // Pale panelled wall
    vgrad(ctx, 0, HORIZON, [[0, '#d9d4cc'], [1, '#ece8e1']]);
    for (let x = 0; x < PANO_W; x += 64) { ctx.fillStyle = 'rgba(0,0,0,0.035)'; ctx.fillRect(x, 0, 2, HORIZON); }
    // A wide window onto a snowy pine forest at blue hour
    const wx = 380, ww = 1280, wy = 110, wh = 360;
    vgrad(ctx, wy, wy + wh, [[0, '#24355a'], [0.6, '#5d7aa6'], [1, '#a9bfd8']], wx, ww);
    for (let layer = 0; layer < 3; layer++) {
        const shade = ['#3d5476', '#2c3f5d', '#1c2a40'][layer];
        for (let i = 0; i < 26; i++) {
            const x = wx + r() * ww, base = wy + wh - layer * 18, h = 60 + r() * 110 + layer * 30;
            ctx.fillStyle = shade;
            ctx.beginPath(); ctx.moveTo(x, base - h); ctx.lineTo(x - h * 0.22, base); ctx.lineTo(x + h * 0.22, base); ctx.fill();
            ctx.fillStyle = 'rgba(240,246,255,0.55)';
            ctx.beginPath(); ctx.moveTo(x, base - h); ctx.lineTo(x - h * 0.08, base - h * 0.6); ctx.lineTo(x + h * 0.08, base - h * 0.6); ctx.fill();
        }
    }
    ctx.fillStyle = '#f4f2ee'; ctx.fillRect(wx, wy + wh - 22, ww, 22);           // snow line
    ctx.strokeStyle = '#3b3b3b'; ctx.lineWidth = 14; ctx.strokeRect(wx, wy, ww, wh);
    for (let k = 1; k < 4; k++) { ctx.fillStyle = '#3b3b3b'; ctx.fillRect(wx + (ww / 4) * k - 5, wy, 10, wh); }
    // Pendant lamps
    for (const lx of [260, 1780]) {
        ctx.strokeStyle = '#2a2a2a'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(lx, 0); ctx.lineTo(lx, 170); ctx.stroke();
        ctx.fillStyle = '#e8e2d6'; ctx.beginPath(); ctx.ellipse(lx, 190, 70, 30, 0, Math.PI, 0); ctx.fill();
        glowDot(ctx, lx, 210, 160, 'rgba(255, 220, 160, 0.4)');
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#c9b393'], [1, '#8a7356']]);
}

function paintClassroom(ctx) {
    const r = rng(67);
    vgrad(ctx, 0, HORIZON, [[0, '#e9e2cf'], [1, '#f3eedf']]);
    // Big chalkboard with doodles
    const bx = 330, bw = 1380, by = 110, bh = 320;
    ctx.fillStyle = '#7a5532'; ctx.fillRect(bx - 18, by - 18, bw + 36, bh + 36);
    vgrad(ctx, by, by + bh, [[0, '#2f4b3b'], [1, '#26402f']], bx, bw);
    ctx.strokeStyle = 'rgba(240, 240, 230, 0.75)'; ctx.fillStyle = 'rgba(240, 240, 230, 0.8)'; ctx.lineWidth = 4;
    ctx.font = '42px "Comic Sans MS", "Segoe Print", cursive';
    ctx.fillText('a² + b² = c²', bx + 60, by + 90);
    ctx.fillText('Dots & Boxes', bx + 520, by + 70);
    for (let i = 0; i < 4; i++) for (let j = 0; j < 4; j++) {
        ctx.beginPath(); ctx.arc(bx + 560 + i * 60, by + 120 + j * 50, 5, 0, Math.PI * 2); ctx.fill();
    }
    ctx.beginPath(); ctx.moveTo(bx + 560, by + 120); ctx.lineTo(bx + 620, by + 120); ctx.lineTo(bx + 620, by + 170); ctx.stroke();
    ctx.fillText('3 × 7 = 21', bx + 1000, by + 110);
    ctx.beginPath(); ctx.arc(bx + 1130, by + 220, 60, 0, Math.PI * 2); ctx.stroke();
    ctx.fillStyle = '#7a5532'; ctx.fillRect(bx, by + bh + 4, bw, 14);  // chalk ledge
    // Cork board and a clock
    ctx.fillStyle = '#c49a6c'; ctx.fillRect(80, 160, 180, 230);
    for (let i = 0; i < 6; i++) { ctx.fillStyle = ['#fff7a8', '#a8e0ff', '#ffc2d1'][i % 3]; ctx.fillRect(95 + (i % 2) * 85, 175 + Math.floor(i / 2) * 70, 70, 55); }
    ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(1860, 200, 60, 0, Math.PI * 2); ctx.fill();
    ctx.strokeStyle = '#333'; ctx.lineWidth = 6; ctx.stroke();
    ctx.beginPath(); ctx.moveTo(1860, 200); ctx.lineTo(1860, 160); ctx.moveTo(1860, 200); ctx.lineTo(1890, 210); ctx.stroke();
    vgrad(ctx, HORIZON, PANO_H, [[0, '#cbbf9f'], [1, '#8f8466']]);
}

function paintLonghall(ctx) {
    const r = rng(71);
    vgrad(ctx, 0, PANO_H, [[0, '#120a05'], [0.45, '#2d1a0d'], [0.55, '#1c1008'], [1, '#0b0603']]);
    // Plank walls and carved pillars
    for (let x = 0; x < PANO_W; x += 46) {
        ctx.fillStyle = `rgba(90, 55, 28, ${0.25 + r() * 0.2})`;
        ctx.fillRect(x, 90, 44, HORIZON - 90);
    }
    for (let x = 100; x < PANO_W; x += 400) {
        ctx.fillStyle = '#24140a'; ctx.fillRect(x, 0, 46, HORIZON);
        ctx.strokeStyle = 'rgba(200, 150, 80, 0.35)'; ctx.lineWidth = 3;
        for (let y = 40; y < HORIZON; y += 36) { ctx.beginPath(); ctx.arc(x + 23, y, 12, 0, Math.PI); ctx.stroke(); }
    }
    // Round shields hung on the walls
    const colours = ['#9e2b25', '#2b4f7a', '#c9a227', '#3d6b3a'];
    for (let x = 260; x < PANO_W; x += 200) {
        const y = 230 + (x / 200 % 2) * 30, c = colours[Math.floor(x / 200) % colours.length];
        ctx.fillStyle = c; ctx.beginPath(); ctx.arc(x, y, 52, 0, Math.PI * 2); ctx.fill();
        ctx.strokeStyle = '#2a1a0e'; ctx.lineWidth = 8; ctx.stroke();
        ctx.fillStyle = '#b9bcc2'; ctx.beginPath(); ctx.arc(x, y, 13, 0, Math.PI * 2); ctx.fill();
        ctx.strokeStyle = 'rgba(0,0,0,0.25)'; ctx.lineWidth = 4;
        for (let k = 0; k < 4; k++) { ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + Math.cos(k * Math.PI / 2) * 50, y + Math.sin(k * Math.PI / 2) * 50); ctx.stroke(); }
    }
    // Hearth fire glow in the middle of the hall
    glowDot(ctx, 1000, HORIZON - 30, 380, 'rgba(255, 130, 40, 0.45)');
    for (let i = 0; i < 26; i++) blob(ctx, 1000 + (r() - 0.5) * 160, HORIZON - 20 - r() * 80, 10 + r() * 12, 24 + r() * 34, `rgba(255, ${140 + r() * 90}, 40, 0.85)`);
    ctx.fillStyle = '#3a2a1e'; ctx.fillRect(880, HORIZON - 16, 240, 26);
}

function paintZenGarden(ctx) {
    const r = rng(73);
    vgrad(ctx, 0, HORIZON, [[0, '#8fb6cf'], [0.7, '#d9e6ea'], [1, '#eef1ec']]);
    // Distant mountains and a temple roof among the trees
    ctx.fillStyle = '#9aa9b4';
    ctx.beginPath(); ctx.moveTo(0, HORIZON - 70);
    for (let x = 0; x <= PANO_W; x += 50) ctx.lineTo(x, HORIZON - 120 - Math.abs(Math.sin(x / 260)) * 120);
    ctx.lineTo(PANO_W, HORIZON); ctx.lineTo(0, HORIZON); ctx.fill();
    for (let i = 0; i < 40; i++) blob(ctx, r() * PANO_W, HORIZON - 40 - r() * 40, 60 + r() * 60, 40 + r() * 20, ['#3f5d3a', '#4e6e43', '#5d7d4e'][i % 3]);
    const tx = 1150;
    ctx.fillStyle = '#7b2d26'; ctx.fillRect(tx - 70, HORIZON - 190, 140, 120);
    ctx.fillStyle = '#2b2522';
    ctx.beginPath(); ctx.moveTo(tx - 140, HORIZON - 180); ctx.quadraticCurveTo(tx, HORIZON - 260, tx + 140, HORIZON - 180); ctx.lineTo(tx + 100, HORIZON - 200); ctx.quadraticCurveTo(tx, HORIZON - 240, tx - 100, HORIZON - 200); ctx.fill();
    ctx.beginPath(); ctx.moveTo(tx - 110, HORIZON - 250); ctx.quadraticCurveTo(tx, HORIZON - 320, tx + 110, HORIZON - 250); ctx.lineTo(tx + 70, HORIZON - 265); ctx.quadraticCurveTo(tx, HORIZON - 300, tx - 70, HORIZON - 265); ctx.fill();
    // A maple branch in autumn colour
    ctx.strokeStyle = '#3b2617'; ctx.lineWidth = 9;
    ctx.beginPath(); ctx.moveTo(0, 90); ctx.quadraticCurveTo(220, 130, 420, 230); ctx.stroke();
    for (let i = 0; i < 70; i++) blob(ctx, 60 + r() * 380, 70 + r() * 190, 10, 7, r() > 0.4 ? '#c8401f' : '#e07a2a');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d8d2c2'], [1, '#a79f8a']]);
}

function paintLanternCourtyard(ctx) {
    const r = rng(83);
    vgrad(ctx, 0, HORIZON, [[0, '#0b1230'], [0.7, '#24305e'], [1, '#3b3f6b']]);
    for (let i = 0; i < 220; i++) blob(ctx, r() * PANO_W, r() * 300, 1.3, 1.3, `rgba(255,255,255,${0.3 + r() * 0.6})`);
    glowDot(ctx, 1480, 150, 120, 'rgba(255, 244, 210, 0.5)');
    blob(ctx, 1480, 150, 46, 46, '#fff5d9');
    // Courtyard wall with a round moon gate
    ctx.fillStyle = '#d9cbb3'; ctx.fillRect(0, HORIZON - 190, PANO_W, 190);
    ctx.fillStyle = '#4a3b33'; ctx.fillRect(0, HORIZON - 210, PANO_W, 24);
    ctx.fillStyle = '#16203f'; ctx.beginPath(); ctx.arc(1000, HORIZON - 40, 130, Math.PI, 0); ctx.lineTo(1130, HORIZON); ctx.lineTo(870, HORIZON); ctx.fill();
    ctx.strokeStyle = '#6b4a2e'; ctx.lineWidth = 12; ctx.beginPath(); ctx.arc(1000, HORIZON - 40, 136, Math.PI, 0); ctx.stroke();
    // Strings of red lanterns with warm glow
    for (const [y, sag] of [[120, 50], [200, 40]]) {
        ctx.strokeStyle = 'rgba(40, 20, 10, 0.8)'; ctx.lineWidth = 2;
        ctx.beginPath(); ctx.moveTo(0, y);
        for (let x = 0; x <= PANO_W; x += 16) ctx.lineTo(x, y + Math.sin((x % 400) / 400 * Math.PI) * sag);
        ctx.stroke();
        for (let x = 100; x < PANO_W; x += 200) {
            const ly = y + Math.sin((x % 400) / 400 * Math.PI) * sag + 26;
            glowDot(ctx, x, ly, 70, 'rgba(255, 120, 60, 0.45)');
            blob(ctx, x, ly, 22, 28, '#d8342a');
            ctx.fillStyle = '#f4c15a'; ctx.fillRect(x - 12, ly - 30, 24, 5); ctx.fillRect(x - 12, ly + 25, 24, 5);
        }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#5a5048'], [1, '#2a241f']]);
}

/** Xiangqi: a park in southern China, with karst hills in the mist, a pavilion and willows. */
function paintPavilionPark(ctx) {
    const r = rng(97);
    vgrad(ctx, 0, HORIZON, [[0, '#9cc3d8'], [0.65, '#dbe8e6'], [1, '#eef0e4']]);
    // Rows of steep karst hills, paler with distance
    for (const [base, height, colour, step] of [[150, 260, '#b9c9c4', 90], [90, 200, '#93aba1', 70]]) {
        ctx.fillStyle = colour;
        ctx.beginPath(); ctx.moveTo(0, HORIZON);
        for (let x = 0; x <= PANO_W; x += step) {
            const peak = HORIZON - base - r() * height;
            ctx.quadraticCurveTo(x + step * 0.1, peak, x + step / 2, peak);
            ctx.quadraticCurveTo(x + step * 0.9, peak, x + step, HORIZON - base * 0.6);
        }
        ctx.lineTo(PANO_W, HORIZON); ctx.fill();
    }
    vgrad(ctx, HORIZON - 120, HORIZON - 30, [[0, 'rgba(238, 240, 228, 0)'], [1, 'rgba(238, 240, 228, 0.9)']]);
    // A lake edge with bushes
    for (let i = 0; i < 46; i++) blob(ctx, r() * PANO_W, HORIZON - 20 - r() * 30, 50 + r() * 70, 26 + r() * 16, ['#4d7148', '#5e8253', '#3f6340'][i % 3]);
    // The pavilion: red pillars under a roof with upturned eaves
    const px = 1000;
    ctx.fillStyle = '#8a1f17';
    for (const dx of [-90, -30, 30, 90]) ctx.fillRect(px + dx - 7, HORIZON - 150, 14, 130);
    ctx.fillStyle = '#5c4636'; ctx.fillRect(px - 120, HORIZON - 26, 240, 14);
    ctx.fillStyle = '#2f3b36';
    ctx.beginPath();
    ctx.moveTo(px - 190, HORIZON - 170); ctx.quadraticCurveTo(px - 140, HORIZON - 150, px - 100, HORIZON - 175);
    ctx.lineTo(px, HORIZON - 250); ctx.lineTo(px + 100, HORIZON - 175);
    ctx.quadraticCurveTo(px + 140, HORIZON - 150, px + 190, HORIZON - 170);
    ctx.lineTo(px + 150, HORIZON - 160); ctx.lineTo(px - 150, HORIZON - 160); ctx.fill();
    ctx.fillStyle = '#d9a441'; blob(ctx, px, HORIZON - 256, 10, 12, '#d9a441');
    // Willows: trunks with long drooping strands
    for (const wx of [260, 620, 1500, 1820]) {
        ctx.strokeStyle = '#4a3a2a'; ctx.lineWidth = 16;
        ctx.beginPath(); ctx.moveTo(wx, HORIZON); ctx.quadraticCurveTo(wx + 20, HORIZON - 120, wx - 10, HORIZON - 230); ctx.stroke();
        for (let k = 0; k < 60; k++) {
            const sx = wx - 120 + r() * 240, sy = HORIZON - 260 + r() * 40, len = 80 + r() * 140;
            ctx.strokeStyle = `rgba(${110 + r() * 40 | 0}, ${150 + r() * 30 | 0}, 70, 0.7)`; ctx.lineWidth = 3;
            ctx.beginPath(); ctx.moveTo(sx, sy); ctx.quadraticCurveTo(sx + 10, sy + len / 2, sx + 4, sy + len); ctx.stroke();
        }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#a9a596'], [1, '#6f6a5c']]);
}

/** Janggi: a Korean hanok courtyard, with tiled roofs, paper-screened doors, a pine and the mountains. */
function paintHanokCourtyard(ctx) {
    const r = rng(101);
    vgrad(ctx, 0, HORIZON, [[0, '#7fb1dd'], [0.7, '#cfe3ef'], [1, '#e9eef0']]);
    for (let i = 0; i < 10; i++) blob(ctx, r() * PANO_W, 60 + r() * 140, 100 + r() * 120, 16 + r() * 12, 'rgba(255,255,255,0.55)');
    // Rounded mountains in two layers
    for (const [lift, colour] of [[230, '#8fa5ad'], [170, '#6f8a78']]) {
        ctx.fillStyle = colour;
        ctx.beginPath(); ctx.moveTo(0, HORIZON);
        for (let x = 0; x <= PANO_W; x += 40) ctx.lineTo(x, HORIZON - lift + Math.sin(x / 210 + lift) * 50 + Math.sin(x / 77) * 14);
        ctx.lineTo(PANO_W, HORIZON); ctx.fill();
    }
    // Houses: white walls, timber frames, lattice doors with paper, and curved grey tile roofs
    for (const [hx, hw] of [[120, 620], [860, 560], [1520, 520]]) {
        const top = HORIZON - 170;
        ctx.fillStyle = '#efe8d8'; ctx.fillRect(hx, top, hw, 150);
        ctx.fillStyle = '#6b4a2f';
        for (let x = hx; x <= hx + hw; x += hw / 4) ctx.fillRect(x - 6, top, 12, 150);
        ctx.fillRect(hx, top, hw, 10);
        for (let k = 0; k < 4; k++) {
            const dx = hx + k * hw / 4 + 20, dw = hw / 4 - 40;
            ctx.fillStyle = '#f6efdc'; ctx.fillRect(dx, top + 26, dw, 110);
            ctx.strokeStyle = 'rgba(107, 74, 47, 0.8)'; ctx.lineWidth = 3;
            for (let gx = dx; gx <= dx + dw; gx += dw / 4) { ctx.beginPath(); ctx.moveTo(gx, top + 26); ctx.lineTo(gx, top + 136); ctx.stroke(); }
            for (let gy = top + 26; gy <= top + 136; gy += 22) { ctx.beginPath(); ctx.moveTo(dx, gy); ctx.lineTo(dx + dw, gy); ctx.stroke(); }
        }
        ctx.fillStyle = '#3c4047';
        ctx.beginPath();
        ctx.moveTo(hx - 70, top - 10); ctx.quadraticCurveTo(hx - 30, top - 4, hx, top - 30);
        ctx.quadraticCurveTo(hx + hw / 2, top - 90, hx + hw, top - 30);
        ctx.quadraticCurveTo(hx + hw + 30, top - 4, hx + hw + 70, top - 10);
        ctx.lineTo(hx + hw + 40, top + 6); ctx.lineTo(hx - 40, top + 6); ctx.fill();
        ctx.strokeStyle = 'rgba(25, 27, 31, 0.6)'; ctx.lineWidth = 2;
        for (let x = hx; x < hx + hw; x += 14) { ctx.beginPath(); ctx.moveTo(x, top - 30 - Math.sin((x - hx) / hw * Math.PI) * 50); ctx.lineTo(x, top + 4); ctx.stroke(); }
    }
    // A crooked pine in front
    ctx.strokeStyle = '#4b3424'; ctx.lineWidth = 22;
    ctx.beginPath(); ctx.moveTo(1420, HORIZON); ctx.bezierCurveTo(1380, HORIZON - 120, 1480, HORIZON - 180, 1440, HORIZON - 300); ctx.stroke();
    for (const [cx, cy] of [[1440, HORIZON - 310], [1370, HORIZON - 250], [1510, HORIZON - 230]])
        for (let k = 0; k < 30; k++) blob(ctx, cx + (r() - 0.5) * 140, cy + (r() - 0.5) * 50, 22, 12, r() > 0.5 ? '#2f5432' : '#3d6a3e');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d6ccb6'], [1, '#9c8f74']]);
}

function paintGorgonTemple(ctx) {
    const r = rng(131);
    // Night in the Gorgons' temple: great columns, the moon over the sea between them, torches, and the statues of those who came before.
    vgrad(ctx, 0, PANO_H, [[0, '#0b1230'], [0.35, '#24305e'], [0.5, '#4a4f7c'], [0.56, '#2a2438'], [1, '#17131f']]);
    for (let k = 0; k < 150; k++) blob(ctx, r() * PANO_W, r() * HORIZON * 0.75, 1 + r() * 1.4, 1 + r() * 1.4, `rgba(255, 255, 240, ${0.3 + r() * 0.6})`);
    glowDot(ctx, 1010, 170, 230, 'rgba(210, 225, 255, 0.4)');
    blob(ctx, 1010, 170, 48, 48, '#f3f1e2');
    // The sea, with the moon's track on it.
    ctx.fillStyle = '#1c2a55'; ctx.fillRect(0, HORIZON - 90, PANO_W, 60);
    for (let k = 0; k < 40; k++) { ctx.fillStyle = `rgba(230, 235, 255, ${0.15 + r() * 0.3})`; ctx.fillRect(1010 + (r() - 0.5) * (30 + k * 3), HORIZON - 88 + k * 1.4, 16 + r() * 34, 1.6); }
    ctx.fillStyle = '#3a3448'; ctx.fillRect(0, HORIZON - 30, PANO_W, 30);
    // A frieze above, and fluted columns to the floor.
    ctx.fillStyle = '#4d4660'; ctx.fillRect(0, 0, PANO_W, 62);
    ctx.strokeStyle = '#8b7f66'; ctx.lineWidth = 5;
    for (let x = 0; x < PANO_W; x += 58) { ctx.beginPath(); ctx.moveTo(x, 50); ctx.lineTo(x, 16); ctx.lineTo(x + 40, 16); ctx.lineTo(x + 40, 38); ctx.lineTo(x + 20, 38); ctx.lineTo(x + 20, 28); ctx.stroke(); }
    const statue = (x, h) => {
        const y = HORIZON - 6;
        ctx.fillStyle = '#77768a';
        ctx.fillRect(x - 24, y - 16, 48, 16);
        ctx.beginPath(); ctx.moveTo(x - 17, y - 16); ctx.lineTo(x - 11, y - h * 0.72); ctx.lineTo(x + 11, y - h * 0.72); ctx.lineTo(x + 17, y - 16); ctx.closePath(); ctx.fill();
        blob(ctx, x, y - h * 0.83, 11, 13, '#8a899c');
        ctx.strokeStyle = '#77768a'; ctx.lineWidth = 7; ctx.lineCap = 'round';
        for (const s of [-1, 1]) { ctx.beginPath(); ctx.moveTo(x + s * 10, y - h * 0.68); ctx.lineTo(x + s * 26, y - h * 0.8); ctx.lineTo(x + s * 20, y - h); ctx.stroke(); }
    };
    for (let x = 60; x < PANO_W; x += 230) {
        const g = ctx.createLinearGradient(x, 0, x + 74, 0);
        g.addColorStop(0, '#50485e'); g.addColorStop(0.35, '#a69a8c'); g.addColorStop(1, '#332d40');
        ctx.fillStyle = g; ctx.fillRect(x, 78, 74, HORIZON - 78);
        ctx.fillRect(x - 14, 62, 102, 18); ctx.fillRect(x - 12, HORIZON - 16, 98, 16);
        ctx.strokeStyle = 'rgba(25, 18, 34, 0.35)'; ctx.lineWidth = 3;
        for (let k = 1; k < 6; k++) { ctx.beginPath(); ctx.moveTo(x + k * 12.3, 80); ctx.lineTo(x + k * 12.3, HORIZON - 16); ctx.stroke(); }
        // A torch on every column, and somebody unlucky beside every other one.
        glowDot(ctx, x + 37, 250, 130, 'rgba(255, 150, 50, 0.5)');
        ctx.fillStyle = '#2c2018'; ctx.fillRect(x + 32, 262, 10, 46);
        blob(ctx, x + 37, 248, 10, 20, '#ff9a34'); blob(ctx, x + 37, 253, 5, 11, '#ffe9a0');
        if ((x - 60) / 230 % 2) statue(x + 150, 120 + r() * 26);
    }
}

function paintUrZiggurat(ctx) {
    const r = rng(97);
    // Evening over the Euphrates plain: a warm sky, the great ziggurat, date palms and a mud-brick wall.
    vgrad(ctx, 0, HORIZON, [[0, '#3c5a8f'], [0.55, '#e7a76a'], [1, '#f6d8a6']]);
    blob(ctx, 1500, HORIZON - 210, 46, 46, 'rgba(255, 236, 190, 0.9)');
    glowDot(ctx, 1500, HORIZON - 210, 160, 'rgba(255, 210, 150, 0.35)');
    // The ziggurat: three stepped terraces with a stair up the front and a shrine on top.
    const zx = 760;
    for (const [w, h, y] of [[620, 90, HORIZON - 130], [420, 70, HORIZON - 200], [240, 56, HORIZON - 256]]) {
        ctx.fillStyle = '#a86e45'; ctx.fillRect(zx - w / 2, y - h, w, h);
        ctx.fillStyle = 'rgba(70, 35, 15, 0.25)';
        for (let x = zx - w / 2 + 14; x < zx + w / 2; x += 28) ctx.fillRect(x, y - h, 6, h);
    }
    ctx.fillStyle = '#8f5835'; ctx.fillRect(zx - 34, HORIZON - 312, 68, 56);
    ctx.fillStyle = '#c48a5c';
    ctx.beginPath(); ctx.moveTo(zx - 40, HORIZON - 130); ctx.lineTo(zx - 16, HORIZON - 256); ctx.lineTo(zx + 16, HORIZON - 256); ctx.lineTo(zx + 40, HORIZON - 130); ctx.closePath(); ctx.fill();
    // Date palms along the river.
    const palm = (x, h) => {
        ctx.strokeStyle = '#4a3220'; ctx.lineWidth = 9;
        ctx.beginPath(); ctx.moveTo(x, HORIZON - 70); ctx.quadraticCurveTo(x + 14, HORIZON - 70 - h / 2, x + 6, HORIZON - 70 - h); ctx.stroke();
        for (let k = 0; k < 9; k++) {
            const a = -Math.PI / 2 + (k - 4) * 0.42;
            ctx.strokeStyle = k % 2 ? '#2f5a2a' : '#3b6e33'; ctx.lineWidth = 7;
            ctx.beginPath(); ctx.moveTo(x + 6, HORIZON - 70 - h);
            ctx.quadraticCurveTo(x + 6 + Math.cos(a) * 60, HORIZON - 70 - h + Math.sin(a) * 40 - 10, x + 6 + Math.cos(a) * 95, HORIZON - 70 - h + Math.sin(a) * 25 + 40);
            ctx.stroke();
        }
    };
    for (const [x, h] of [[120, 190], [300, 150], [1180, 210], [1330, 160], [1820, 200], [1960, 140]]) palm(x + r() * 20, h);
    // A mud-brick wall in front, with a reed-mat awning.
    ctx.fillStyle = '#b98457'; ctx.fillRect(0, HORIZON - 70, PANO_W, 70);
    ctx.strokeStyle = 'rgba(90, 50, 25, 0.35)'; ctx.lineWidth = 2;
    for (let y = HORIZON - 70; y < HORIZON; y += 14) {
        ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(PANO_W, y); ctx.stroke();
        for (let x = (y / 14) % 2 ? 0 : 20; x < PANO_W; x += 40) { ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x, y + 14); ctx.stroke(); }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#c99a6a'], [1, '#8a6040']]);
}

function paintNileTemple(ctx) {
    const r = rng(113);
    // Afternoon on the Nile: pyramids across the river, papyrus on the bank, and a temple colonnade.
    vgrad(ctx, 0, HORIZON, [[0, '#4a8fd0'], [0.7, '#b7dcef'], [1, '#f3e6c4']]);
    blob(ctx, 420, HORIZON - 300, 40, 40, 'rgba(255, 248, 220, 0.95)');
    glowDot(ctx, 420, HORIZON - 300, 150, 'rgba(255, 240, 190, 0.35)');
    for (const [x, s] of [[1250, 1], [1480, 0.75], [1640, 0.5]]) {
        ctx.fillStyle = '#d8b47a';
        ctx.beginPath(); ctx.moveTo(x - 230 * s, HORIZON - 120); ctx.lineTo(x, HORIZON - 120 - 230 * s); ctx.lineTo(x + 230 * s, HORIZON - 120); ctx.closePath(); ctx.fill();
        ctx.fillStyle = 'rgba(120, 80, 40, 0.3)';
        ctx.beginPath(); ctx.moveTo(x, HORIZON - 120 - 230 * s); ctx.lineTo(x + 230 * s, HORIZON - 120); ctx.lineTo(x + 40 * s, HORIZON - 120); ctx.closePath(); ctx.fill();
    }
    vgrad(ctx, HORIZON - 125, HORIZON - 95, [[0, '#3a7fa8'], [1, '#2f6c90']]);
    for (let i = 0; i < 90; i++) {
        const x = r() * PANO_W, h = 30 + r() * 50;
        ctx.strokeStyle = '#4f7a35'; ctx.lineWidth = 3;
        ctx.beginPath(); ctx.moveTo(x, HORIZON - 95); ctx.lineTo(x + 4, HORIZON - 95 - h); ctx.stroke();
        blob(ctx, x + 4, HORIZON - 95 - h, 10, 6, '#6c9a3f');
    }
    // A colonnade of papyrus-bundle columns, painted in bands.
    ctx.fillStyle = '#d9c59a'; ctx.fillRect(0, HORIZON - 230, PANO_W, 26);
    ctx.fillStyle = '#2f5aa0'; ctx.fillRect(0, HORIZON - 210, PANO_W, 8);
    for (let x = 60; x < PANO_W; x += 260) {
        ctx.fillStyle = '#e2cfa3'; ctx.fillRect(x, HORIZON - 204, 60, 204);
        ctx.fillStyle = '#c9a86a'; ctx.beginPath(); ctx.ellipse(x + 30, HORIZON - 204, 46, 18, 0, 0, Math.PI * 2); ctx.fill();
        for (const [y, c] of [[HORIZON - 150, '#a8382a'], [HORIZON - 140, '#2f5aa0'], [HORIZON - 40, '#a8382a']]) { ctx.fillStyle = c; ctx.fillRect(x, y, 60, 6); }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d8c08e'], [1, '#9c7f52']]);
}

/** Game of Goose: a flat Dutch polder under a big sky, a windmill, a canal and a flight of geese. */
function paintPolder(ctx) {
    const r = rng(63);
    vgrad(ctx, 0, HORIZON, [[0, '#7fa8cf'], [0.6, '#bcd3e6'], [1, '#eef2f0']]);
    for (let i = 0; i < 12; i++) {
        const x = r() * PANO_W, y = 70 + r() * 260, s = 0.7 + r() * 1.1;
        for (let k = 0; k < 6; k++) blob(ctx, x + (k - 2.5) * 44 * s, y + Math.sin(k * 1.3) * 14 * s, 54 * s, 32 * s, 'rgba(255,255,255,0.85)');
        blob(ctx, x, y + 18 * s, 140 * s, 14 * s, 'rgba(150,165,185,0.35)');
    }
    // Geese in a V.
    ctx.strokeStyle = 'rgba(40, 45, 55, 0.8)'; ctx.lineWidth = 3;
    for (let k = -4; k <= 4; k++) {
        const x = 1180 + k * 34, y = 190 + Math.abs(k) * 20;
        ctx.beginPath(); ctx.moveTo(x - 10, y - 4); ctx.quadraticCurveTo(x - 4, y - 8, x, y); ctx.quadraticCurveTo(x + 4, y - 8, x + 10, y - 4); ctx.stroke();
    }
    // Far, flat fields with a line of trees and farms.
    ctx.fillStyle = '#7fae5a'; ctx.fillRect(0, HORIZON - 30, PANO_W, 32);
    for (let x = 0; x < PANO_W; x += 26 + r() * 30) blob(ctx, x, HORIZON - 34, 16 + r() * 10, 14 + r() * 8, '#4f7d3c');
    for (const x of [300, 1500, 1820]) {
        ctx.fillStyle = '#9b3b2a'; ctx.beginPath(); ctx.moveTo(x - 30, HORIZON - 40); ctx.lineTo(x, HORIZON - 70); ctx.lineTo(x + 30, HORIZON - 40); ctx.fill();
        ctx.fillStyle = '#e8e0cf'; ctx.fillRect(x - 24, HORIZON - 40, 48, 30);
    }
    // The windmill.
    const mx = 760, my = HORIZON - 20;
    ctx.fillStyle = '#5a4535'; ctx.beginPath(); ctx.moveTo(mx - 55, my); ctx.lineTo(mx - 32, my - 210); ctx.lineTo(mx + 32, my - 210); ctx.lineTo(mx + 55, my); ctx.fill();
    ctx.fillStyle = '#3a2d24'; blob(ctx, mx, my - 215, 38, 26, '#3a2d24');
    ctx.fillStyle = '#e9e2d0'; ctx.fillRect(mx - 10, my - 60, 20, 60);
    ctx.save(); ctx.translate(mx, my - 220); ctx.rotate(0.35);
    for (let k = 0; k < 4; k++) {
        ctx.rotate(Math.PI / 2);
        ctx.fillStyle = '#4a3a2c'; ctx.fillRect(-3, 0, 6, 190);
        ctx.fillStyle = 'rgba(240, 232, 214, 0.92)'; ctx.fillRect(4, 40, 34, 145);
        ctx.strokeStyle = 'rgba(90, 70, 50, 0.6)'; ctx.lineWidth = 2;
        for (let y = 40; y <= 185; y += 18) { ctx.beginPath(); ctx.moveTo(4, y); ctx.lineTo(38, y); ctx.stroke(); }
    }
    ctx.restore();
    // The canal and the meadow in front.
    vgrad(ctx, HORIZON, PANO_H, [[0, '#6aa04a'], [1, '#3e6e2e']]);
    ctx.fillStyle = '#7fa8c8'; ctx.fillRect(0, HORIZON + 8, PANO_W, 18);
    ctx.fillStyle = 'rgba(255,255,255,0.35)';
    for (let i = 0; i < 60; i++) ctx.fillRect(r() * PANO_W, HORIZON + 10 + r() * 14, 20 + r() * 30, 2);
}

/** Fox and Geese: a snowy farmyard at dusk, a red barn, a fence, pines and a fox's tracks. */
function paintWinterFarm(ctx) {
    const r = rng(33);
    vgrad(ctx, 0, HORIZON, [[0, '#4a5f86'], [0.55, '#a7b4cc'], [1, '#f0d9c4']]);
    glowDot(ctx, 1300, HORIZON - 60, 260, 'rgba(255, 210, 170, 0.5)');
    // Far hills under snow, with pines.
    [['#c9d3df', 90, 300], ['#e3e8ee', 45, 190]].forEach(([c, lift, wave], k) => {
        ctx.fillStyle = c; ctx.beginPath(); ctx.moveTo(0, HORIZON + 2);
        for (let x = 0; x <= PANO_W; x += 20) ctx.lineTo(x, HORIZON - lift - Math.sin(x / wave + k * 3) * lift * 0.4);
        ctx.lineTo(PANO_W, HORIZON + 2); ctx.fill();
    });
    for (let i = 0; i < 70; i++) {
        const x = r() * PANO_W, s = 0.5 + r() * 0.9, y = HORIZON - 30 - r() * 40;
        ctx.fillStyle = '#2f4a3a';
        ctx.beginPath(); ctx.moveTo(x, y - 70 * s); ctx.lineTo(x - 22 * s, y); ctx.lineTo(x + 22 * s, y); ctx.fill();
        ctx.fillStyle = 'rgba(255,255,255,0.8)';
        ctx.beginPath(); ctx.moveTo(x, y - 70 * s); ctx.lineTo(x - 9 * s, y - 42 * s); ctx.lineTo(x + 9 * s, y - 42 * s); ctx.fill();
    }
    // The barn.
    const bx = 620, by = HORIZON - 4;
    ctx.fillStyle = '#9c2f25'; ctx.fillRect(bx - 110, by - 120, 220, 120);
    ctx.fillStyle = '#7a221b'; ctx.beginPath(); ctx.moveTo(bx - 125, by - 118); ctx.lineTo(bx, by - 200); ctx.lineTo(bx + 125, by - 118); ctx.fill();
    ctx.fillStyle = '#f7f9fb'; ctx.beginPath(); ctx.moveTo(bx - 128, by - 116); ctx.lineTo(bx, by - 204); ctx.lineTo(bx + 128, by - 116); ctx.lineTo(bx + 110, by - 112); ctx.lineTo(bx, by - 188); ctx.lineTo(bx - 110, by - 112); ctx.fill();
    ctx.strokeStyle = '#f2ece2'; ctx.lineWidth = 6; ctx.strokeRect(bx - 40, by - 90, 80, 90);
    ctx.beginPath(); ctx.moveTo(bx - 40, by - 90); ctx.lineTo(bx + 40, by); ctx.moveTo(bx + 40, by - 90); ctx.lineTo(bx - 40, by); ctx.stroke();
    ctx.fillStyle = '#ffd98a'; ctx.fillRect(bx - 14, by - 165, 28, 22);
    // Snowfield and a fence.
    vgrad(ctx, HORIZON, PANO_H, [[0, '#eef2f6'], [1, '#c8d1dc']]);
    ctx.strokeStyle = '#6b5440'; ctx.lineWidth = 5;
    for (let x = 0; x < PANO_W; x += 70) { ctx.beginPath(); ctx.moveTo(x, HORIZON - 34); ctx.lineTo(x, HORIZON + 4); ctx.stroke(); }
    for (const y of [HORIZON - 26, HORIZON - 12]) { ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(PANO_W, y); ctx.stroke(); }
}

/** Bagh Chal: a Himalayan hill village: snow peaks, terraced fields, a tiered temple roof and prayer flags. */
function paintHimalaya(ctx) {
    const r = rng(25);
    vgrad(ctx, 0, HORIZON, [[0, '#3f7fc4'], [0.6, '#9cc6ea'], [1, '#e6f0f6']]);
    // The great peaks, with snow.
    const peaks = [[200, 330], [520, 420], [820, 300], [1150, 460], [1500, 350], [1820, 400]];
    for (const [x, h] of peaks) {
        const base = HORIZON - 60;
        ctx.fillStyle = '#7d8ea3';
        ctx.beginPath(); ctx.moveTo(x - h * 0.9, base); ctx.lineTo(x, base - h); ctx.lineTo(x + h * 0.9, base); ctx.fill();
        ctx.fillStyle = '#f6f9fc';
        ctx.beginPath(); ctx.moveTo(x - h * 0.32, base - h * 0.64); ctx.lineTo(x, base - h); ctx.lineTo(x + h * 0.3, base - h * 0.66);
        ctx.lineTo(x + h * 0.12, base - h * 0.6); ctx.lineTo(x, base - h * 0.7); ctx.lineTo(x - h * 0.14, base - h * 0.58); ctx.fill();
    }
    // Green foothills with terraces.
    [['#6f9b4c', 80, 210], ['#5a8a3c', 40, 150]].forEach(([c, lift, wave], k) => {
        ctx.fillStyle = c; ctx.beginPath(); ctx.moveTo(0, HORIZON + 2);
        for (let x = 0; x <= PANO_W; x += 20) ctx.lineTo(x, HORIZON - lift - Math.sin(x / wave + k * 2) * lift * 0.45);
        ctx.lineTo(PANO_W, HORIZON + 2); ctx.fill();
        ctx.strokeStyle = 'rgba(40, 70, 25, 0.35)'; ctx.lineWidth = 2;
        for (let t = 0.2; t < 1; t += 0.2) {
            ctx.beginPath();
            for (let x = 0; x <= PANO_W; x += 30) ctx.lineTo(x, HORIZON - lift * (1 - t) - Math.sin(x / wave + k * 2) * lift * 0.45 * (1 - t));
            ctx.stroke();
        }
    });
    // A tiered temple roof.
    const tx = 1000, ty = HORIZON - 40;
    ctx.fillStyle = '#8a2f1d'; ctx.fillRect(tx - 40, ty - 70, 80, 70);
    for (let k = 0; k < 3; k++) {
        const w = 130 - k * 34, y = ty - 70 - k * 46;
        ctx.fillStyle = '#4a2a18';
        ctx.beginPath(); ctx.moveTo(tx - w / 2 - 14, y); ctx.lineTo(tx - w / 2 + 16, y - 30); ctx.lineTo(tx + w / 2 - 16, y - 30); ctx.lineTo(tx + w / 2 + 14, y); ctx.fill();
        ctx.fillStyle = '#8a2f1d'; ctx.fillRect(tx - w / 2 + 18, y - 46, w - 36, 16);
    }
    ctx.fillStyle = '#e1b23a'; ctx.beginPath(); ctx.arc(tx, ty - 230, 9, 0, Math.PI * 2); ctx.fill();
    // Strings of prayer flags.
    const colours = ['#2f6fd6', '#f4f4f4', '#d9342b', '#2e9d4f', '#f2c230'];
    for (const [x0, x1, y0] of [[600, 1000, HORIZON - 190], [1000, 1380, HORIZON - 200]]) {
        for (let k = 0; k <= 16; k++) {
            const t = k / 16, x = x0 + (x1 - x0) * t, y = y0 + Math.sin(t * Math.PI) * 60;
            ctx.fillStyle = colours[k % 5]; ctx.fillRect(x - 6, y, 12, 16);
        }
        ctx.strokeStyle = 'rgba(60,40,30,0.6)'; ctx.lineWidth = 1.5; ctx.beginPath();
        for (let k = 0; k <= 16; k++) { const t = k / 16; ctx.lineTo(x0 + (x1 - x0) * t, y0 + Math.sin(t * Math.PI) * 60); }
        ctx.stroke();
    }
    for (let i = 0; i < 40; i++) blob(ctx, r() * PANO_W, HORIZON - 20 - r() * 30, 14 + r() * 12, 12, '#3f6e2c');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#7a9a52'], [1, '#4c6a32']]);
}

/** The Landlord's Game: a Maryland town street about 1904: clapboard row houses, a To Let sign, a streetcar and telegraph wires. */
function paintBrentwood(ctx) {
    const r = rng(1904);
    vgrad(ctx, 0, HORIZON, [[0, '#9cbad4'], [0.65, '#d4dfe4'], [1, '#efe8da']]);
    for (let i = 0; i < 9; i++) {
        const x = r() * PANO_W, y = 80 + r() * 200, s = 0.6 + r() * 0.9;
        for (let k = 0; k < 5; k++) blob(ctx, x + (k - 2) * 46 * s, y + Math.sin(k * 1.7) * 12 * s, 56 * s, 30 * s, 'rgba(255,255,255,0.8)');
    }
    // Far trees, then a row of clapboard houses with porches, gables and chimneys.
    for (let x = 0; x < PANO_W; x += 30 + r() * 30) blob(ctx, x, HORIZON - 120 - r() * 40, 40 + r() * 20, 50 + r() * 20, '#6f8f5a');
    const paints = ['#e8dcc0', '#c9d6cf', '#e2c4a4', '#d8d0e0', '#f0e6c8', '#b8ccd8'];
    let x = 20, n = 0;
    while (x < PANO_W) {
        const w = 150 + r() * 70, h = 150 + r() * 60, base = HORIZON - 4;
        ctx.fillStyle = paints[n % paints.length]; ctx.fillRect(x, base - h, w, h);
        ctx.strokeStyle = 'rgba(80, 70, 60, 0.18)'; ctx.lineWidth = 2;
        for (let y = base - h + 8; y < base; y += 9) { ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + w, y); ctx.stroke(); } // clapboards
        ctx.fillStyle = '#5a4a44'; ctx.beginPath(); ctx.moveTo(x - 10, base - h); ctx.lineTo(x + w / 2, base - h - 70); ctx.lineTo(x + w + 10, base - h); ctx.fill();
        ctx.fillStyle = '#7a4434'; ctx.fillRect(x + w * 0.7, base - h - 60, 16, 46);
        for (const fx of [0.2, 0.62]) for (const fy of [0.18, 0.5]) {
            ctx.fillStyle = '#f6eed8'; ctx.fillRect(x + w * fx - 2, base - h + h * fy - 2, 34, 44);
            ctx.fillStyle = '#3c4a58'; ctx.fillRect(x + w * fx, base - h + h * fy, 30, 40);
            ctx.fillStyle = 'rgba(255,255,255,0.25)'; ctx.fillRect(x + w * fx, base - h + h * fy, 30, 6);
        }
        // The porch: a roof on posts and a door.
        ctx.fillStyle = '#efe8d8'; ctx.fillRect(x - 6, base - 60, w + 12, 8);
        ctx.fillStyle = '#f4efe2'; for (let px = x; px <= x + w; px += w / 4) ctx.fillRect(px - 3, base - 52, 6, 52);
        ctx.fillStyle = '#5c3a24'; ctx.fillRect(x + w * 0.42, base - 46, 24, 46);
        if (n === 2 || n === 7) {
            // A sign in the window: TO LET.
            ctx.fillStyle = '#fbf8ee'; ctx.fillRect(x + w * 0.18, base - h + h * 0.5 + 6, 40, 22);
            ctx.fillStyle = '#9a2a1e'; ctx.font = '800 11px Georgia, serif'; ctx.textAlign = 'center'; ctx.fillText('TO LET', x + w * 0.18 + 20, base - h + h * 0.5 + 21);
        }
        x += w + 26 + r() * 20; n++;
    }
    // Telegraph poles and wires.
    ctx.strokeStyle = '#4a3a2c'; ctx.lineWidth = 8;
    const poles = [140, 620, 1100, 1580, 2040];
    for (const px of poles) { ctx.beginPath(); ctx.moveTo(px, HORIZON + 30); ctx.lineTo(px, HORIZON - 330); ctx.stroke(); ctx.fillStyle = '#4a3a2c'; ctx.fillRect(px - 40, HORIZON - 320, 80, 7); }
    ctx.strokeStyle = 'rgba(40, 35, 30, 0.6)'; ctx.lineWidth = 2;
    for (let k = 0; k < poles.length - 1; k++) for (const dy of [-316, -300]) {
        ctx.beginPath(); ctx.moveTo(poles[k], HORIZON + dy); ctx.quadraticCurveTo((poles[k] + poles[k + 1]) / 2, HORIZON + dy + 30, poles[k + 1], HORIZON + dy); ctx.stroke();
    }
    // A streetcar in green and cream.
    const tx = 900, ty = HORIZON + 6;
    ctx.fillStyle = '#2f5a3a'; ctx.fillRect(tx, ty - 110, 300, 80);
    ctx.fillStyle = '#efe4c4'; ctx.fillRect(tx, ty - 110, 300, 34);
    ctx.fillStyle = '#3c4a58'; for (let k = 0; k < 8; k++) ctx.fillRect(tx + 14 + k * 36, ty - 104, 26, 24);
    ctx.fillStyle = '#5a3a24'; ctx.fillRect(tx - 6, ty - 118, 312, 10);
    ctx.strokeStyle = '#2a2a2a'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(tx + 150, ty - 118); ctx.lineTo(tx + 210, HORIZON - 300); ctx.stroke();
    for (const wx of [tx + 50, tx + 250]) blob(ctx, wx, ty - 26, 18, 18, '#222');
    // The street: packed earth with rails, then the near pavement.
    vgrad(ctx, HORIZON, PANO_H, [[0, '#a88f6c'], [0.4, '#8a7352'], [1, '#6a5640']]);
    ctx.fillStyle = '#5a5a5a'; ctx.fillRect(0, HORIZON + 8, PANO_W, 4); ctx.fillRect(0, HORIZON + 22, PANO_W, 4);
    ctx.fillStyle = 'rgba(60, 45, 30, 0.25)';
    for (let i = 0; i < 300; i++) ctx.fillRect(r() * PANO_W, HORIZON + 30 + r() * (PANO_H - HORIZON - 30), 3 + r() * 8, 2);
}
/** Puluc: a Maya village in the Guatemalan highlands: volcanoes, a ceiba tree, thatched houses, a milpa of corn. */
function paintMilpa(ctx) {
    const r = rng(53);
    vgrad(ctx, 0, HORIZON, [[0, '#4f8fd6'], [0.7, '#a9d0ee'], [1, '#e8f0ea']]);
    for (let i = 0; i < 9; i++) blob(ctx, r() * PANO_W, 120 + r() * 150, 70 + r() * 90, 18 + r() * 14, 'rgba(255, 255, 255, 0.7)');
    // Volcanoes, blue with distance.
    for (const [x, h, w] of [[260, 300, 420], [700, 360, 480], [1500, 320, 460]]) {
        ctx.fillStyle = '#6f87a6';
        ctx.beginPath(); ctx.moveTo(x - w / 2, HORIZON - 40); ctx.lineTo(x - 26, HORIZON - h); ctx.lineTo(x + 26, HORIZON - h); ctx.lineTo(x + w / 2, HORIZON - 40); ctx.fill();
    }
    // Green hills in front of them.
    ctx.fillStyle = '#5f8a46';
    ctx.beginPath(); ctx.moveTo(0, HORIZON - 30);
    for (let x = 0; x <= PANO_W; x += 64) ctx.lineTo(x, HORIZON - 70 - Math.sin(x / 180) * 30 - r() * 10);
    ctx.lineTo(PANO_W, HORIZON); ctx.lineTo(0, HORIZON); ctx.fill();
    // A ceiba tree: a tall trunk and a wide flat crown.
    ctx.fillStyle = '#7d7468'; ctx.fillRect(1196, HORIZON - 230, 22, 210);
    for (let k = 0; k < 7; k++) blob(ctx, 1110 + k * 30, HORIZON - 240 - (k % 2) * 16, 70, 30, k % 2 ? '#3f6e2e' : '#4b7d36');
    // Thatched houses with whitewashed walls.
    for (const [x, w] of [[860, 120], [1000, 100], [1380, 130], [1760, 110]]) {
        const y = HORIZON - 26, h = 54;
        ctx.fillStyle = '#ece2cc'; ctx.fillRect(x, y - h, w, h);
        ctx.fillStyle = '#5a3c22'; ctx.fillRect(x + w * 0.42, y - h * 0.62, w * 0.16, h * 0.62);
        ctx.fillStyle = '#b99556';
        ctx.beginPath(); ctx.moveTo(x - 14, y - h); ctx.lineTo(x + w / 2, y - h - 58); ctx.lineTo(x + w + 14, y - h); ctx.fill();
        ctx.strokeStyle = 'rgba(110, 80, 40, 0.5)'; ctx.lineWidth = 2;
        for (let k = 1; k < 6; k++) { ctx.beginPath(); ctx.moveTo(x - 14 + k * (w + 28) / 6, y - h); ctx.lineTo(x + w / 2, y - h - 58); ctx.stroke(); }
    }
    // The milpa: rows of corn, tasselled.
    for (let i = 0; i < 260; i++) {
        const x = r() * PANO_W, y = HORIZON - 4 - r() * 18;
        if (x > 840 && x < 1900 && r() < 0.6) continue; // the village clearing
        ctx.strokeStyle = r() < 0.5 ? '#4f7a2e' : '#6a8f3a'; ctx.lineWidth = 3;
        ctx.beginPath(); ctx.moveTo(x, y + 20); ctx.lineTo(x + (r() - 0.5) * 6, y - 26); ctx.stroke();
        ctx.fillStyle = '#d8c070'; ctx.fillRect(x - 2, y - 32, 4, 7);
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#8f6a44'], [1, '#6a4a2c']]);
}

/** Kolowis Awithlaknannai: a red-rock mesa over high desert, adobe houses with ladders, juniper. */
function paintMesa(ctx) {
    const r = rng(37);
    vgrad(ctx, 0, HORIZON, [[0, '#3a7fd0'], [0.7, '#9ac8ee'], [1, '#e9f0f2']]);
    // The mesa: a flat top, sheer banded sides.
    const top = HORIZON - 190;
    ctx.save();
    ctx.beginPath(); ctx.moveTo(440, HORIZON - 40); ctx.lineTo(560, top); ctx.lineTo(1080, top + 8); ctx.lineTo(1220, HORIZON - 40); ctx.closePath();
    ctx.fillStyle = '#b5563a'; ctx.fill();
    ctx.clip();
    for (let k = 0; k < 5; k++) {
        ctx.fillStyle = k % 2 ? 'rgba(240, 200, 150, 0.3)' : 'rgba(110, 36, 22, 0.25)';
        ctx.fillRect(400, top + 24 + k * 28, 860, 10);
    }
    ctx.restore();
    // Far, low mesas.
    ctx.fillStyle = '#c99476';
    for (const [x, w] of [[60, 260], [1500, 340]]) { ctx.beginPath(); ctx.moveTo(x, HORIZON - 30); ctx.lineTo(x + 40, HORIZON - 110); ctx.lineTo(x + w - 40, HORIZON - 110); ctx.lineTo(x + w, HORIZON - 30); ctx.fill(); }
    // Adobe houses, stepped, with ladders up to the roofs.
    for (const [x, w, h] of [[740, 120, 70], [850, 90, 110], [930, 130, 60], [1650, 110, 80]]) {
        const y = HORIZON - 30;
        ctx.fillStyle = '#d9a571'; ctx.fillRect(x, y - h, w, h);
        ctx.fillStyle = '#7a4a2a'; ctx.fillRect(x + w * 0.4, y - h * 0.5, w * 0.16, h * 0.5);
        ctx.fillStyle = '#5a3a22'; for (let k = 0; k < 4; k++) ctx.fillRect(x + 6 + k * (w - 12) / 3, y - h - 2, 4, 6); // roof beams
        ctx.strokeStyle = '#6a4a2a'; ctx.lineWidth = 3;
        ctx.beginPath(); ctx.moveTo(x + w - 18, y - h - 28); ctx.lineTo(x + w - 18, y - h + 20); ctx.moveTo(x + w - 6, y - h - 28); ctx.lineTo(x + w - 6, y - h + 20); ctx.stroke();
    }
    // Juniper scrub.
    for (let i = 0; i < 46; i++) blob(ctx, r() * PANO_W, HORIZON - 12 - r() * 22, 10 + r() * 10, 7, '#4f6a3a');
    vgrad(ctx, HORIZON - 30, HORIZON, [[0, '#c4946a'], [1, '#b07e56']]);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#c99a6e'], [1, '#8f6444']]);
}

/** Mak-yek: a Thai wat by the river: layered red roofs with gold trim, a golden chedi, palms. */
function paintWat(ctx) {
    const r = rng(64);
    vgrad(ctx, 0, HORIZON, [[0, '#f0a35a'], [0.55, '#f7cf8c'], [1, '#fbe6bf']]);
    // A golden chedi, far off.
    const cx = 1350, cy = HORIZON - 60;
    ctx.fillStyle = '#d9a63a';
    ctx.beginPath(); ctx.moveTo(cx - 70, cy); ctx.quadraticCurveTo(cx - 60, cy - 120, cx, cy - 300); ctx.quadraticCurveTo(cx + 60, cy - 120, cx + 70, cy); ctx.fill();
    ctx.fillStyle = '#b8862a'; for (let k = 0; k < 6; k++) ctx.fillRect(cx - 62 + k * 4, cy - 30 - k * 24, 124 - k * 8, 5);
    // The ordination hall: white walls under three layers of steep red roof, gold edging and chofa horns.
    const hx = 700, base = HORIZON - 40, hw = 360;
    ctx.fillStyle = '#f4efe6'; ctx.fillRect(hx - hw / 2, base - 110, hw, 110);
    ctx.fillStyle = '#8a3324'; for (let k = 0; k < 5; k++) ctx.fillRect(hx - hw / 2 + 30 + k * 66, base - 90, 24, 64);
    for (let k = 0; k < 3; k++) {
        const w = hw + 60 - k * 90, y = base - 110 - k * 70;
        ctx.fillStyle = k % 2 ? '#2f7a4a' : '#b8322a';
        ctx.beginPath(); ctx.moveTo(hx - w / 2, y); ctx.lineTo(hx - w / 2 + 60, y - 90); ctx.lineTo(hx + w / 2 - 60, y - 90); ctx.lineTo(hx + w / 2, y); ctx.fill();
        ctx.strokeStyle = '#e6b43c'; ctx.lineWidth = 6;
        ctx.beginPath(); ctx.moveTo(hx - w / 2, y); ctx.lineTo(hx - w / 2 + 60, y - 90); ctx.lineTo(hx + w / 2 - 60, y - 90); ctx.lineTo(hx + w / 2, y); ctx.stroke();
        for (const s of [-1, 1]) { // chofa: the hooked horn at each gable end
            const ex = hx + s * (w / 2 - 60), ey = y - 90;
            ctx.beginPath(); ctx.moveTo(ex, ey); ctx.quadraticCurveTo(ex + s * 10, ey - 40, ex + s * 26, ey - 34); ctx.stroke();
        }
    }
    // Palms.
    for (const x of [180, 330, 1080, 1700, 1860]) {
        const top = HORIZON - 260 - r() * 60;
        ctx.strokeStyle = '#6a4a2a'; ctx.lineWidth = 12;
        ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.quadraticCurveTo(x + 30, (HORIZON + top) / 2, x + 10, top); ctx.stroke();
        ctx.strokeStyle = '#2f6a2a'; ctx.lineWidth = 10;
        for (let k = 0; k < 7; k++) {
            const a = -Math.PI + (k / 6) * Math.PI;
            ctx.beginPath(); ctx.moveTo(x + 10, top); ctx.quadraticCurveTo(x + 10 + Math.cos(a) * 60, top - 30, x + 10 + Math.cos(a) * 120, top + 30 + Math.abs(Math.sin(a)) * 10); ctx.stroke();
        }
    }
    // The river.
    vgrad(ctx, HORIZON - 26, HORIZON, [[0, '#c98f52'], [1, '#9c6a3c']]);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#b08a5a'], [1, '#7a5a3a']]);
}

/** Pi Deng: evening on the Mekong in Laos, with limestone hills, a temple whose roofs sweep low, stilt houses and long boats. */
function paintMekong(ctx) {
    const r = rng(1560), shore = HORIZON - 58;
    vgrad(ctx, 0, HORIZON, [[0, '#4f6fa0'], [0.45, '#d79a86'], [0.8, '#f6c98a'], [1, '#fbe2b4']]);
    glowDot(ctx, 1240, shore - 96, 190, 'rgba(255, 226, 160, 0.85)'); blob(ctx, 1240, shore - 96, 30, 30, '#fff0c8');
    // Steep, round-topped hills, one row behind the other.
    for (const [low, high, colour] of [[120, 120, '#a88a9c'], [70, 90, '#75708a'], [34, 50, '#4a5a5c']]) {
        ctx.fillStyle = colour;
        for (let x = -60; x < PANO_W + 60; x += 70 + r() * 50) blob(ctx, x, shore, 62 + r() * 44, low + r() * high, colour);
    }
    ctx.fillStyle = '#35502f'; ctx.fillRect(0, shore - 16, PANO_W, 20);
    for (let k = 0; k < 110; k++) blob(ctx, r() * PANO_W, shore - 14 - r() * 10, 16 + r() * 16, 12 + r() * 12, k % 2 ? '#3a5c34' : '#2f4c2c');
    // The temple: three roofs, each sweeping lower than the last, with gold along the edges and a gilded front.
    const hx = 640, base = shore + 2;
    ctx.fillStyle = '#efe4d0'; ctx.fillRect(hx - 92, base - 62, 184, 62);
    ctx.fillStyle = '#c8922e'; for (const dx of [-70, -28, 14, 56]) ctx.fillRect(hx + dx, base - 54, 14, 54);
    ctx.fillStyle = '#6e2018'; ctx.fillRect(hx - 9, base - 40, 18, 40);
    for (const [half, foot, top] of [[150, 40, 128], [116, 74, 158], [82, 108, 190]]) {
        ctx.beginPath(); ctx.moveTo(hx, base - top);
        ctx.quadraticCurveTo(hx + half * 0.4, base - foot - 18, hx + half, base - foot); ctx.lineTo(hx - half, base - foot);
        ctx.quadraticCurveTo(hx - half * 0.4, base - foot - 18, hx, base - top);
        ctx.fillStyle = '#8c3a28'; ctx.fill(); ctx.strokeStyle = '#e2b045'; ctx.lineWidth = 4; ctx.stroke();
        for (const s of [-1, 1]) { ctx.beginPath(); ctx.moveTo(hx + s * half, base - foot); ctx.quadraticCurveTo(hx + s * (half + 12), base - foot, hx + s * (half + 14), base - foot - 14); ctx.stroke(); }
    }
    ctx.fillStyle = '#e2b045'; for (let k = -2; k <= 2; k++) ctx.fillRect(hx + k * 7 - 1.5, base - 206 + Math.abs(k) * 7, 3, 18);
    // A golden stupa, square below and drawn up to a point.
    const sx = 1560;
    ctx.fillStyle = '#c8922e'; ctx.fillRect(sx - 80, base - 26, 160, 26); ctx.fillStyle = '#d9a63a'; ctx.fillRect(sx - 58, base - 50, 116, 26);
    ctx.beginPath(); ctx.moveTo(sx - 42, base - 48); ctx.quadraticCurveTo(sx - 40, base - 108, sx - 9, base - 122); ctx.lineTo(sx, base - 210); ctx.lineTo(sx + 9, base - 122); ctx.quadraticCurveTo(sx + 40, base - 108, sx + 42, base - 48); ctx.fill();
    for (const dx of [-68, -50, 50, 68]) { ctx.beginPath(); ctx.moveTo(sx + dx - 6, base - 26); ctx.lineTo(sx + dx, base - 74); ctx.lineTo(sx + dx + 6, base - 26); ctx.fill(); }
    // Wooden houses on stilts, with lamps lit.
    for (const x of [110, 290, 900, 1060, 1360, 1800]) {
        const wide = 104 + r() * 22, floor = base - 32;
        ctx.fillStyle = '#4a3220'; for (let k = 0; k < 5; k++) ctx.fillRect(x + 4 + k * (wide - 12) / 4, floor, 5, 40);
        ctx.fillStyle = '#7a5232'; ctx.fillRect(x, floor - 44, wide, 48);
        ctx.fillStyle = 'rgba(40, 24, 12, 0.3)'; for (let k = 1; k < 9; k++) ctx.fillRect(x + k * wide / 9, floor - 44, 2, 48);
        ctx.fillStyle = '#ffd98a'; ctx.fillRect(x + 18, floor - 32, 16, 20); ctx.fillRect(x + wide - 36, floor - 32, 16, 20);
        ctx.fillStyle = '#5a3a28'; ctx.beginPath(); ctx.moveTo(x - 16, floor - 40); ctx.lineTo(x + wide / 2, floor - 92); ctx.lineTo(x + wide + 16, floor - 40); ctx.fill();
        glowDot(ctx, x + 26, floor - 22, 40, 'rgba(255, 206, 120, 0.35)');
    }
    for (const x of [230, 470, 830, 1210, 1700, 1980]) {
        const top = base - 130 - r() * 40;
        ctx.strokeStyle = '#4a3524'; ctx.lineWidth = 7; ctx.beginPath(); ctx.moveTo(x, base); ctx.quadraticCurveTo(x + 14, (base + top) / 2, x + 6, top); ctx.stroke();
        ctx.strokeStyle = '#2f5230'; ctx.lineWidth = 6;
        for (let k = 0; k < 8; k++) { const a = -Math.PI * 1.1 + k / 7 * Math.PI * 1.2; ctx.beginPath(); ctx.moveTo(x + 6, top); ctx.quadraticCurveTo(x + 6 + Math.cos(a) * 32, top + Math.sin(a) * 34 - 8, x + 6 + Math.cos(a) * 58, top + Math.sin(a) * 30 + 16); ctx.stroke(); }
    }
    // The river, with the evening light on it, and long boats.
    vgrad(ctx, shore + 4, HORIZON, [[0, '#d9a678'], [1, '#8f7468']]);
    for (let k = 0; k < 150; k++) { ctx.fillStyle = k % 3 ? 'rgba(255, 236, 196, 0.35)' : 'rgba(80, 60, 70, 0.25)'; ctx.fillRect(r() * PANO_W, shore + 8 + r() * 46, 20 + r() * 46, 2); }
    for (const [x, y] of [[420, 26], [980, 38], [1480, 30], [1880, 42]]) {
        ctx.fillStyle = '#3f2a1c'; ctx.beginPath(); ctx.moveTo(x - 74, shore + y - 8); ctx.quadraticCurveTo(x, shore + y + 14, x + 78, shore + y - 12); ctx.quadraticCurveTo(x, shore + y + 2, x - 74, shore + y - 8); ctx.fill();
        ctx.fillStyle = '#8a5a34'; ctx.fillRect(x - 26, shore + y - 18, 54, 4); ctx.fillStyle = '#3f2a1c'; for (const dx of [-22, 22]) ctx.fillRect(x + dx, shore + y - 16, 3, 16);
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#8a6242'], [1, '#5a3e2a']]);
}

/** Trente et quarante: Monaco at dusk from a terrace, with its harbour of yachts, the lit town climbing the hill and a domed casino. */
function paintMonaco(ctx) {
    const r = rng(1863), shore = HORIZON - 66;
    vgrad(ctx, 0, HORIZON, [[0, '#1f2850'], [0.45, '#6a4f86'], [0.78, '#e08f78'], [1, '#f8cf96']]);
    for (let k = 0; k < 60; k++) { ctx.fillStyle = `rgba(255, 246, 220, ${0.3 + r() * 0.5})`; ctx.fillRect(r() * PANO_W, r() * HORIZON * 0.35, 2, 2); }
    // The mountains that stand close behind the town, one row behind the other.
    for (const [low, high, step, colour] of [[170, 90, 150, '#544a78'], [110, 70, 120, '#3d3a62']]) {
        ctx.fillStyle = colour; ctx.beginPath(); ctx.moveTo(-40, shore);
        for (let x = -40; x < PANO_W + 160; x += step) ctx.quadraticCurveTo(x + step * 0.4, shore - low - r() * high, x + step, shore - low * 0.7 - r() * high * 0.6);
        ctx.lineTo(PANO_W + 160, shore); ctx.fill();
    }
    // The town in steps up the hill: pale blocks with lit windows.
    for (const [up, dark] of [[78, 0.42], [40, 0.22], [4, 0]]) for (let x = -20; x < PANO_W + 20;) {
        const w = 34 + r() * 44, h = 44 + r() * 52, y = shore - up - h;
        ctx.fillStyle = ['#d8b79a', '#cfa88c', '#e0c6a8', '#c99a86'][Math.floor(r() * 4)]; ctx.fillRect(x, y, w, h + up);
        ctx.fillStyle = `rgba(36, 30, 66, ${dark + 0.18})`; ctx.fillRect(x, y, w, h + up);
        ctx.fillStyle = '#8f4a3a'; ctx.fillRect(x - 2, y - 5, w + 4, 6);
        for (let wy = y + 9; wy < y + h - 8; wy += 14) for (let wx = x + 6; wx < x + w - 8; wx += 12) { ctx.fillStyle = r() < 0.55 ? '#ffd98a' : 'rgba(40, 34, 60, 0.6)'; ctx.fillRect(wx, wy, 5, 8); }
        x += w + 2 + r() * 8;
    }
    // The casino: a long pale front with arches, two little towers and green domes, all lit from below.
    const cx = 700, base = shore + 2;
    glowDot(ctx, cx, base - 70, 260, 'rgba(255, 214, 140, 0.5)');
    ctx.fillStyle = '#f3e2bd'; ctx.fillRect(cx - 190, base - 96, 380, 96); ctx.fillRect(cx - 62, base - 128, 124, 128);
    ctx.fillStyle = '#d9bd84'; ctx.fillRect(cx - 196, base - 102, 392, 8); ctx.fillRect(cx - 68, base - 134, 136, 8);
    for (let k = -6; k <= 6; k++) { const x = cx + k * 28; ctx.fillStyle = '#ffd27a'; ctx.fillRect(x - 8, base - 62, 16, 62); ctx.beginPath(); ctx.arc(x, base - 62, 8, Math.PI, 0); ctx.fill(); ctx.fillStyle = 'rgba(120, 70, 30, 0.35)'; ctx.fillRect(x - 1, base - 66, 2, 66); }
    for (const dx of [-160, 160]) { ctx.fillStyle = '#f3e2bd'; ctx.fillRect(cx + dx - 20, base - 160, 40, 64); ctx.fillStyle = '#ffd27a'; ctx.fillRect(cx + dx - 7, base - 148, 14, 30); ctx.fillStyle = '#4f8a78'; ctx.beginPath(); ctx.ellipse(cx + dx, base - 160, 24, 26, 0, Math.PI, 0); ctx.fill(); ctx.fillRect(cx + dx - 1.5, base - 206, 3, 22); }
    ctx.fillStyle = '#4f8a78'; ctx.beginPath(); ctx.ellipse(cx, base - 134, 58, 40, 0, Math.PI, 0); ctx.fill();
    ctx.fillStyle = '#fff3d0'; ctx.beginPath(); ctx.arc(cx, base - 110, 11, 0, 7); ctx.fill(); ctx.strokeStyle = '#8a6a30'; ctx.lineWidth = 2; ctx.stroke(); ctx.beginPath(); ctx.moveTo(cx, base - 110); ctx.lineTo(cx, base - 118); ctx.moveTo(cx, base - 110); ctx.lineTo(cx + 6, base - 108); ctx.stroke();
    // Palms along the quay.
    for (let x = 60; x < PANO_W; x += 118 + r() * 60) {
        if (Math.abs(x - cx) < 60) continue;
        const top = shore - 62 - r() * 24;
        ctx.strokeStyle = '#3a2a28'; ctx.lineWidth = 6; ctx.beginPath(); ctx.moveTo(x, shore + 4); ctx.lineTo(x + 3, top); ctx.stroke();
        ctx.strokeStyle = '#24483a'; ctx.lineWidth = 5;
        for (let k = 0; k < 9; k++) { const a = -Math.PI * 1.12 + k / 8 * Math.PI * 1.24; ctx.beginPath(); ctx.moveTo(x + 3, top); ctx.quadraticCurveTo(x + 3 + Math.cos(a) * 20, top + Math.sin(a) * 22 - 6, x + 3 + Math.cos(a) * 36, top + Math.sin(a) * 18 + 12); ctx.stroke(); }
    }
    // The harbour, with the lights lying on it, and yachts at their moorings.
    vgrad(ctx, shore + 4, HORIZON, [[0, '#b77a7c'], [1, '#3a3a68']]);
    for (let k = 0; k < 190; k++) { ctx.fillStyle = k % 3 ? 'rgba(255, 220, 150, 0.4)' : 'rgba(30, 28, 70, 0.3)'; ctx.fillRect(r() * PANO_W, shore + 8 + r() * 54, 12 + r() * 34, 2); }
    for (let x = 40; x < PANO_W; x += 104 + r() * 90) {
        const y = shore + 22 + r() * 30, l = 34 + r() * 26;
        ctx.fillStyle = '#f7f2ea'; ctx.beginPath(); ctx.moveTo(x - l, y - 7); ctx.lineTo(x + l + 12, y - 9); ctx.lineTo(x + l - 6, y + 5); ctx.lineTo(x - l + 5, y + 5); ctx.fill();
        if (r() < 0.5) { ctx.strokeStyle = '#efe6da'; ctx.lineWidth = 2.5; ctx.beginPath(); ctx.moveTo(x, y - 8); ctx.lineTo(x, y - 74); ctx.stroke(); ctx.lineWidth = 1; ctx.beginPath(); ctx.moveTo(x - l, y - 8); ctx.lineTo(x, y - 74); ctx.lineTo(x + l + 10, y - 9); ctx.stroke(); }
        else { ctx.fillStyle = '#e6dccd'; ctx.fillRect(x - l * 0.55, y - 20, l * 1.1, 13); ctx.fillStyle = '#ffd98a'; for (let k = 0; k < 4; k++) ctx.fillRect(x - l * 0.45 + k * l * 0.26, y - 17, 5, 5); }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#6a3a34'], [1, '#33191a']]);
}

/** Toguz Korgool: a summer pasture (jailoo) below the Tian Shan, with yurts and grazing horses. */
function paintSteppe(ctx) {
    const r = rng(81);
    vgrad(ctx, 0, HORIZON, [[0, '#3c7cc8'], [0.65, '#a5cdee'], [1, '#e8f1f6']]);
    // The Tian Shan: a long ridge of snow peaks.
    ctx.fillStyle = '#8796ad';
    ctx.beginPath(); ctx.moveTo(0, HORIZON - 90);
    for (let x = 0; x <= PANO_W; x += 40) ctx.lineTo(x, HORIZON - 230 - Math.abs(Math.sin(x / 170)) * 150 - Math.sin(x / 61) * 25);
    ctx.lineTo(PANO_W, HORIZON - 90); ctx.fill();
    ctx.fillStyle = '#f5f8fb';
    for (let x = 0; x <= PANO_W; x += 340) {
        const peak = HORIZON - 230 - Math.abs(Math.sin((x + 170) / 170)) * 150;
        ctx.beginPath(); ctx.moveTo(x + 110, peak + 70); ctx.lineTo(x + 170, peak - 10); ctx.lineTo(x + 235, peak + 64);
        ctx.lineTo(x + 200, peak + 48); ctx.lineTo(x + 170, peak + 72); ctx.lineTo(x + 140, peak + 52); ctx.fill();
    }
    // Rolling green pasture.
    [['#7fae55', 120, 260], ['#6a9a44', 60, 190]].forEach(([c, lift, wave], k) => {
        ctx.fillStyle = c; ctx.beginPath(); ctx.moveTo(0, HORIZON + 2);
        for (let x = 0; x <= PANO_W; x += 20) ctx.lineTo(x, HORIZON - lift - Math.sin(x / wave + k * 3) * lift * 0.35);
        ctx.lineTo(PANO_W, HORIZON + 2); ctx.fill();
    });
    // Yurts: white felt walls, a domed roof and a dark door.
    for (const [x, sc] of [[420, 1], [560, 0.8], [1240, 1.1], [1380, 0.85]]) {
        const y = HORIZON - 34, w = 90 * sc, h = 46 * sc;
        ctx.fillStyle = '#f1ebdf'; ctx.fillRect(x - w / 2, y - h, w, h);
        ctx.beginPath(); ctx.moveTo(x - w / 2 - 4, y - h); ctx.quadraticCurveTo(x, y - h - 52 * sc, x + w / 2 + 4, y - h); ctx.fill();
        ctx.strokeStyle = '#a2563a'; ctx.lineWidth = 4 * sc;
        ctx.beginPath(); ctx.moveTo(x - w / 2, y - h + 8 * sc); ctx.lineTo(x + w / 2, y - h + 8 * sc); ctx.stroke();
        ctx.fillStyle = '#8a3b26'; ctx.fillRect(x - 10 * sc, y - 30 * sc, 20 * sc, 30 * sc);
    }
    // Horses grazing, far off.
    for (let i = 0; i < 9; i++) {
        const x = 700 + r() * 480, y = HORIZON - 30 + r() * 20, d = r() < 0.5 ? 1 : -1;
        ctx.fillStyle = ['#5a3420', '#3a2418', '#8a5a34'][i % 3];
        ctx.fillRect(x - 12, y - 10, 24, 9);
        ctx.fillRect(x - 10, y - 1, 3, 9); ctx.fillRect(x + 7, y - 1, 3, 9);
        ctx.beginPath(); ctx.moveTo(x + d * 10, y - 8); ctx.lineTo(x + d * 20, y + 2); ctx.lineTo(x + d * 16, y + 4); ctx.lineTo(x + d * 6, y - 4); ctx.fill();
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#86ad58'], [1, '#55763a']]);
}

/** Patolli: Tenochtitlan on its lake: the twin temples of the Templo Mayor, causeways, and snow-capped volcanoes beyond. */
function paintTenochtitlan(ctx) {
    const r = rng(52);
    vgrad(ctx, 0, HORIZON, [[0, '#7fb0d8'], [0.7, '#bcd8e8'], [1, '#e2ecef']]);
    // Popocatépetl and Iztaccíhuatl, far off.
    for (const [x, w, h] of [[380, 420, 260], [820, 560, 190], [1500, 380, 230]]) {
        ctx.fillStyle = '#8a9cb0';
        ctx.beginPath(); ctx.moveTo(x - w / 2, HORIZON * 0.62); ctx.lineTo(x, HORIZON * 0.62 - h); ctx.lineTo(x + w / 2, HORIZON * 0.62); ctx.fill();
        ctx.fillStyle = '#f4f6fa';
        ctx.beginPath(); ctx.moveTo(x - w * 0.12, HORIZON * 0.62 - h * 0.76); ctx.lineTo(x, HORIZON * 0.62 - h); ctx.lineTo(x + w * 0.12, HORIZON * 0.62 - h * 0.76); ctx.fill();
    }
    ctx.fillStyle = '#5f8ea0'; ctx.fillRect(0, HORIZON * 0.62, PANO_W, HORIZON * 0.2); // Lake Texcoco
    // The Templo Mayor: a stepped pyramid with twin shrines, red for Huitzilopochtli and blue for Tlaloc.
    const tx = 1100, base = HORIZON * 0.9;
    for (let k = 0; k < 5; k++) {
        const w = 520 - k * 80, y = base - (k + 1) * 46;
        ctx.fillStyle = k % 2 ? '#d8cbb0' : '#cbbd9e'; ctx.fillRect(tx - w / 2, y, w, 46);
    }
    ctx.fillStyle = '#a89878'; ctx.fillRect(tx - 40, base - 230, 80, 230); // the stair
    for (const [dx, colour] of [[-90, '#b03a2a'], [90, '#3a6ab0']]) {
        ctx.fillStyle = colour; ctx.fillRect(tx + dx - 50, base - 330, 100, 100);
        ctx.fillStyle = '#efe6d2'; ctx.fillRect(tx + dx - 56, base - 340, 112, 14);
    }
    // Low white houses with flat roofs, and chinampa gardens along the water.
    for (let x = 0; x < PANO_W; x += 90 + r() * 60) {
        if (Math.abs(x - tx) < 300) continue;
        const h = 40 + r() * 50, w = 70 + r() * 50;
        ctx.fillStyle = r() < 0.5 ? '#ece4d4' : '#e2d6c0'; ctx.fillRect(x, base - h, w, h);
        ctx.fillStyle = 'rgba(80, 60, 40, 0.35)'; ctx.fillRect(x + w * 0.4, base - h * 0.5, w * 0.18, h * 0.5);
    }
    for (let x = 0; x < PANO_W; x += 140) blob(ctx, x + r() * 60, base + 8, 60, 10, '#5f8a48');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#9a8a6e'], [1, '#6a5c48']]);
}

/** Bao: Stone Town, Zanzibar: coral-stone walls, a carved door and a baraza bench, and the sea with a dhow at sunset. */
function paintStoneTown(ctx) {
    const r = rng(97);
    vgrad(ctx, 0, HORIZON, [[0, '#f4b37a'], [0.6, '#f7d4a0'], [1, '#e9c48e']]);
    // The sea and a dhow under its lateen sail.
    ctx.fillStyle = '#3d7d8c'; ctx.fillRect(0, HORIZON * 0.62, PANO_W, HORIZON * 0.12);
    for (const dx of [520, 1650]) {
        ctx.fillStyle = '#4a2e18';
        ctx.beginPath(); ctx.moveTo(dx - 60, HORIZON * 0.62); ctx.lineTo(dx + 70, HORIZON * 0.62); ctx.lineTo(dx + 50, HORIZON * 0.645); ctx.lineTo(dx - 40, HORIZON * 0.645); ctx.fill();
        ctx.fillStyle = '#f4ead4';
        ctx.beginPath(); ctx.moveTo(dx - 10, HORIZON * 0.615); ctx.lineTo(dx + 60, HORIZON * 0.42); ctx.lineTo(dx + 30, HORIZON * 0.615); ctx.fill();
    }
    // Coral-stone house fronts along the shore, each with a carved door.
    for (let x = 0; x < PANO_W; x += 340) {
        const h = HORIZON * (0.35 + r() * 0.1), w = 300;
        ctx.fillStyle = ['#e3d2b4', '#d9c3a0', '#eadcc2'][Math.floor(r() * 3)];
        ctx.fillRect(x + 20, HORIZON - h, w, h);
        ctx.fillStyle = 'rgba(120, 90, 60, 0.15)';
        for (let k = 0; k < 30; k++) ctx.fillRect(x + 20 + r() * w, HORIZON - h + r() * h, 6 + r() * 14, 3);
        const dx = x + 20 + w / 2 - 50, dy = HORIZON - 230;
        ctx.fillStyle = '#5a3416'; ctx.fillRect(dx - 12, dy - 12, 124, 242);
        ctx.fillStyle = '#7a4a22'; ctx.fillRect(dx, dy, 100, 230);
        ctx.fillStyle = '#c8a040'; // brass studs
        for (let sy = dy + 20; sy < dy + 220; sy += 30) for (const sx of [dx + 22, dx + 78]) { ctx.beginPath(); ctx.arc(sx, sy, 4, 0, Math.PI * 2); ctx.fill(); }
        ctx.fillStyle = '#6a3e1c'; ctx.beginPath(); ctx.arc(dx + 50, dy - 12, 62, Math.PI, 0); ctx.fill();
        ctx.fillStyle = '#9a8a70'; ctx.fillRect(x + 30, HORIZON - 40, w - 20, 26); // the baraza, a stone bench along the wall
        for (const wx of [x + 50, x + w - 60]) { ctx.fillStyle = '#2a3a44'; ctx.fillRect(wx, HORIZON - h + 40, 40, 60); }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#c8a87c'], [1, '#8a6a48']]);
}

/** Shogi: a tatami hall opening onto an autumn garden: maples, a stone lantern, and a scroll in the alcove. */
function paintMapleGarden(ctx) {
    const r = rng(83);
    // The garden beyond the open shoji: sky, a hill of red and gold maples, moss and a stone lantern.
    vgrad(ctx, 0, HORIZON, [[0, '#a9c4d8'], [0.55, '#e8d8c0'], [1, '#c8b890']]);
    // Maples: dark trunks, each crowned with many small clusters of red and gold leaves.
    for (let k = 0; k < 9; k++) {
        const tx = 120 + k * 230 + r() * 80, top = HORIZON * (0.32 + r() * 0.12);
        ctx.strokeStyle = '#3a2618'; ctx.lineWidth = 14;
        ctx.beginPath(); ctx.moveTo(tx, HORIZON * 0.82); ctx.quadraticCurveTo(tx + 20, HORIZON * 0.6, tx - 10, top + 40); ctx.stroke();
        for (let j = 0; j < 46; j++) {
            const a = r() * Math.PI * 2, d = Math.sqrt(r());
            const x = tx + Math.cos(a) * d * 130, y = top + 30 + Math.sin(a) * d * 70;
            blob(ctx, x, y, 14 + r() * 16, 10 + r() * 10, ['#c0392b', '#d35400', '#e67e22', '#b03a2e', '#d4a017'][Math.floor(r() * 5)]);
        }
    }
    ctx.fillStyle = '#5a6b3a'; ctx.fillRect(0, HORIZON * 0.8, PANO_W, HORIZON * 0.2);
    for (const lx of [620, 2300]) {
        ctx.fillStyle = '#8c8a80';
        ctx.fillRect(lx - 10, HORIZON * 0.6, 20, HORIZON * 0.2);
        ctx.fillRect(lx - 34, HORIZON * 0.56, 68, 22);
        ctx.beginPath(); ctx.moveTo(lx - 50, HORIZON * 0.53); ctx.lineTo(lx, HORIZON * 0.47); ctx.lineTo(lx + 50, HORIZON * 0.53); ctx.fill();
        glowDot(ctx, lx, HORIZON * 0.567, 18, 'rgba(255, 200, 120, 0.7)');
    }
    // The hall's frame: dark posts, a lintel, and the alcove (tokonoma) with its hanging scroll.
    ctx.fillStyle = '#3e2a18';
    ctx.fillRect(0, 0, PANO_W, HORIZON * 0.1);
    for (let x = 0; x < PANO_W; x += 640) ctx.fillRect(x, 0, 34, HORIZON);
    const ax = 1300, aw = 420;
    ctx.fillStyle = '#e8dcc0'; ctx.fillRect(ax, HORIZON * 0.1, aw, HORIZON * 0.9);
    ctx.fillStyle = '#3e2a18'; ctx.fillRect(ax - 20, HORIZON * 0.1, 20, HORIZON * 0.9); ctx.fillRect(ax + aw, HORIZON * 0.1, 20, HORIZON * 0.9);
    ctx.fillStyle = '#6a4a2a'; ctx.fillRect(ax + aw / 2 - 70, HORIZON * 0.16, 140, 10);
    ctx.fillStyle = '#f6efe0'; ctx.fillRect(ax + aw / 2 - 60, HORIZON * 0.17, 120, HORIZON * 0.55);
    ctx.fillStyle = '#1c1612';
    ctx.font = "64px 'Yu Mincho', 'MS Mincho', 'Noto Serif JP', serif";
    ctx.textAlign = 'center';
    ['王', '将'].forEach((ch, k) => ctx.fillText(ch, ax + aw / 2, HORIZON * 0.3 + k * 90));
    ctx.fillStyle = '#5a3a1e'; ctx.fillRect(ax + 10, HORIZON * 0.9, aw - 20, HORIZON * 0.1);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#c8b47a'], [1, '#8e7a48']]);
}

/** Lines of Action: a late-1960s den: teak panelling, a starburst clock, a picture window on a city at dusk and a globe lamp. */
function paintSixtiesDen(ctx) {
    const r = rng(71);
    // Teak panelling: vertical boards.
    for (let x = 0; x < PANO_W; x += 64) {
        ctx.fillStyle = (x / 64) % 2 ? '#8a5a32' : '#7e5230'; ctx.fillRect(x, 0, 64, HORIZON);
        ctx.fillStyle = 'rgba(40, 20, 8, 0.5)'; ctx.fillRect(x, 0, 2, HORIZON);
    }
    // The picture window: a city at dusk.
    const wx = 700, wy = HORIZON - 380, ww = 600, wh = 260;
    ctx.save(); ctx.beginPath(); ctx.rect(wx, wy, ww, wh); ctx.clip();
    vgrad(ctx, wy, wy + wh, [[0, '#2a3466'], [0.6, '#c86a5a'], [1, '#f0a868']]);
    for (let x = wx; x < wx + ww; x += 30 + r() * 20) {
        const h = 60 + r() * 140;
        ctx.fillStyle = '#1c1e30'; ctx.fillRect(x, wy + wh - h, 28, h);
        for (let k = 0; k < 6; k++) if (r() < 0.5) { ctx.fillStyle = '#ffd88a'; ctx.fillRect(x + 4 + (k % 2) * 12, wy + wh - h + 10 + Math.floor(k / 2) * 16, 6, 8); }
    }
    ctx.restore();
    ctx.fillStyle = '#e8dcc4'; ctx.fillRect(wx - 10, wy - 10, ww + 20, 10); ctx.fillRect(wx - 10, wy + wh, ww + 20, 10);
    for (const x of [wx - 10, wx + ww / 2 - 4, wx + ww]) ctx.fillRect(x, wy, 10, wh);
    // A starburst clock.
    const cx = 380, cy = HORIZON - 300;
    ctx.strokeStyle = '#c8a040'; ctx.lineWidth = 5;
    for (let k = 0; k < 12; k++) {
        const a = k * Math.PI / 6;
        ctx.beginPath(); ctx.moveTo(cx + Math.cos(a) * 34, cy + Math.sin(a) * 34); ctx.lineTo(cx + Math.cos(a) * 90, cy + Math.sin(a) * 90); ctx.stroke();
        ctx.fillStyle = '#e0b850'; ctx.beginPath(); ctx.arc(cx + Math.cos(a) * 92, cy + Math.sin(a) * 92, 6, 0, Math.PI * 2); ctx.fill();
    }
    ctx.fillStyle = '#f4ecd8'; ctx.beginPath(); ctx.arc(cx, cy, 32, 0, Math.PI * 2); ctx.fill();
    ctx.strokeStyle = '#3a2a1a'; ctx.lineWidth = 3;
    ctx.beginPath(); ctx.moveTo(cx, cy); ctx.lineTo(cx, cy - 22); ctx.moveTo(cx, cy); ctx.lineTo(cx + 16, cy + 6); ctx.stroke();
    // A low sideboard with a globe lamp and a record player.
    ctx.fillStyle = '#5a361c'; ctx.fillRect(1450, HORIZON - 120, 420, 110);
    ctx.fillStyle = '#3a2210'; for (const x of [1470, 1610, 1750]) ctx.fillRect(x, HORIZON - 104, 120, 80);
    ctx.fillStyle = '#c8a040'; ctx.fillRect(1520, HORIZON - 190, 6, 70);
    glowDot(ctx, 1523, HORIZON - 205, 60, 'rgba(255, 230, 170, 0.85)');
    ctx.fillStyle = '#f6ead0'; ctx.beginPath(); ctx.arc(1523, HORIZON - 205, 30, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#222'; ctx.beginPath(); ctx.ellipse(1760, HORIZON - 128, 60, 12, 0, 0, Math.PI * 2); ctx.fill();
    vgrad(ctx, HORIZON, PANO_H, [[0, '#a8743e'], [1, '#6a4422']]);
}

/** Surakarta: a pendopo (open pavilion) of the Javanese court at dawn, Mount Merapi beyond, frangipani trees. */
function paintKraton(ctx) {
    const r = rng(73);
    vgrad(ctx, 0, HORIZON, [[0, '#4a5a8a'], [0.5, '#c88a8a'], [0.85, '#f4c08a'], [1, '#fbe0b0']]);
    glowDot(ctx, 1500, HORIZON - 120, 200, 'rgba(255, 225, 170, 0.85)');
    // Merapi, smoking, with a smaller cone beside it.
    ctx.fillStyle = '#5a5470';
    ctx.beginPath(); ctx.moveTo(1150, HORIZON - 30); ctx.lineTo(1420, HORIZON - 250); ctx.lineTo(1470, HORIZON - 252); ctx.lineTo(1760, HORIZON - 30); ctx.fill();
    ctx.fillStyle = '#6a6480';
    ctx.beginPath(); ctx.moveTo(1600, HORIZON - 30); ctx.lineTo(1780, HORIZON - 150); ctx.lineTo(1960, HORIZON - 30); ctx.fill();
    for (let k = 0; k < 7; k++) blob(ctx, 1450 + k * 26, HORIZON - 275 - k * 20, 26 + k * 5, 14 + k * 2, `rgba(230, 215, 220, ${0.32 - k * 0.04})`);
    // Rice terraces in the middle distance.
    for (let k = 0; k < 5; k++) {
        ctx.fillStyle = k % 2 ? '#7a9a4a' : '#6a8a3e';
        ctx.fillRect(0, HORIZON - 34 + k * 7, PANO_W, 7);
    }
    // The pendopo: a stepped joglo roof on carved pillars, open on every side.
    const px = 300, pw = 700, base = HORIZON - 10;
    ctx.fillStyle = '#e8dcc4'; ctx.fillRect(px - 30, base - 20, pw + 60, 24); // the raised floor
    ctx.fillStyle = '#5a2e14';
    for (let k = 0; k <= 6; k++) ctx.fillRect(px + k * pw / 6 - 8, base - 230, 16, 212);
    for (let k = 0; k <= 6; k++) { ctx.fillStyle = '#c89a3a'; ctx.fillRect(px + k * pw / 6 - 11, base - 236, 22, 10); ctx.fillStyle = '#5a2e14'; }
    const roof = (y, inset, h, colour) => {
        ctx.fillStyle = colour;
        ctx.beginPath(); ctx.moveTo(px - 90 + inset, y); ctx.lineTo(px + inset + 60, y - h); ctx.lineTo(px + pw - inset - 60, y - h); ctx.lineTo(px + pw + 90 - inset, y); ctx.fill();
    };
    roof(base - 226, 0, 70, '#4a2a1e');
    roof(base - 292, 120, 90, '#3c2018');
    roof(base - 378, 250, 70, '#30180f');
    ctx.fillStyle = '#c89a3a'; ctx.fillRect(px - 90, base - 230, pw + 180, 6); // a gilded fascia
    // A gamelan under the roof: gongs hanging in their frame.
    ctx.fillStyle = '#7a1e14'; ctx.fillRect(px + 250, base - 120, 200, 10);
    for (const gx of [px + 290, px + 410]) { ctx.fillStyle = '#c8a040'; ctx.beginPath(); ctx.arc(gx, base - 80, 32, 0, Math.PI * 2); ctx.fill(); ctx.fillStyle = '#8a6a20'; ctx.beginPath(); ctx.arc(gx, base - 80, 9, 0, Math.PI * 2); ctx.fill(); }
    // Frangipani trees in flower.
    for (const [x, s] of [[120, 1], [1080, 0.8], [1950, 1.1]]) {
        ctx.strokeStyle = '#5a4a3e'; ctx.lineWidth = 12 * s;
        for (const a of [-0.6, -0.2, 0.3, 0.7]) {
            ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.quadraticCurveTo(x + a * 60 * s, HORIZON - 120 * s, x + a * 140 * s, HORIZON - 200 * s); ctx.stroke();
            blob(ctx, x + a * 140 * s, HORIZON - 215 * s, 60 * s, 34 * s, '#3e6a32');
            for (let k = 0; k < 9; k++) blob(ctx, x + a * 140 * s + (r() - 0.5) * 90 * s, HORIZON - 225 * s + (r() - 0.5) * 40 * s, 6 * s, 6 * s, r() < 0.5 ? '#fff6e8' : '#f8d888');
        }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d8c8a8'], [1, '#a08868']]);
}

/** Dominoes: a street in old Havana at sunset, pastel colonial houses with balconies, a classic car, palms. */
function paintHavana(ctx) {
    const r = rng(101);
    vgrad(ctx, 0, HORIZON, [[0, '#4a6aa8'], [0.6, '#f0a878'], [1, '#f8d0a0']]);
    const colours = ['#e8a0a0', '#a8d8c8', '#f0d890', '#a8c0e8', '#e8c0a0', '#c8e0a0', '#f0b0c8'];
    let x = 0;
    while (x < PANO_W) {
        const w = 160 + r() * 90, h = 180 + r() * 120;
        ctx.fillStyle = colours[Math.floor(r() * colours.length)];
        ctx.fillRect(x, HORIZON - h, w, h);
        ctx.fillStyle = 'rgba(255, 255, 255, 0.55)'; ctx.fillRect(x, HORIZON - h, w, 10); // cornice
        for (let fy = HORIZON - h + 30; fy < HORIZON - 70; fy += 70) {
            for (let fx = x + 20; fx < x + w - 40; fx += 55) {
                ctx.fillStyle = '#3a3040'; ctx.fillRect(fx, fy, 30, 46); // tall shuttered windows
                ctx.fillStyle = '#5a8a6a'; ctx.fillRect(fx - 4, fy, 4, 46); ctx.fillRect(fx + 30, fy, 4, 46);
                ctx.strokeStyle = '#2a2020'; ctx.lineWidth = 2; // iron balcony
                ctx.beginPath(); ctx.moveTo(fx - 6, fy + 46); ctx.lineTo(fx + 36, fy + 46); ctx.stroke();
                for (let k = 0; k < 6; k++) { ctx.beginPath(); ctx.moveTo(fx - 6 + k * 8, fy + 46); ctx.lineTo(fx - 6 + k * 8, fy + 34); ctx.stroke(); }
            }
        }
        ctx.fillStyle = '#4a2a1a'; ctx.fillRect(x + w / 2 - 20, HORIZON - 60, 40, 60); // doorway
        x += w + 4;
    }
    // A 1950s car parked in the street, turquoise and chrome.
    const cx = 1200, cy = HORIZON - 6;
    ctx.fillStyle = '#3ab0b0';
    ctx.beginPath(); ctx.moveTo(cx - 130, cy - 20); ctx.lineTo(cx - 120, cy - 48); ctx.lineTo(cx - 60, cy - 52); ctx.lineTo(cx - 30, cy - 82); ctx.lineTo(cx + 50, cy - 82); ctx.lineTo(cx + 80, cy - 52); ctx.lineTo(cx + 130, cy - 46); ctx.lineTo(cx + 135, cy - 20); ctx.fill();
    ctx.fillStyle = '#d8e8f0'; ctx.fillRect(cx - 120, cy - 24, 255, 6);
    ctx.fillStyle = '#9ad0e0'; ctx.fillRect(cx - 22, cy - 76, 30, 22); ctx.fillRect(cx + 14, cy - 76, 30, 22);
    for (const wx of [cx - 80, cx + 85]) { blob(ctx, wx, cy - 14, 18, 18, '#1a1a1a'); blob(ctx, wx, cy - 14, 8, 8, '#d0d0d0'); }
    // Royal palms.
    for (const px of [150, 900, 1750]) {
        ctx.strokeStyle = '#c8c0b0'; ctx.lineWidth = 14;
        ctx.beginPath(); ctx.moveTo(px, HORIZON); ctx.lineTo(px + 8, HORIZON - 330); ctx.stroke();
        ctx.strokeStyle = '#3a6a3a'; ctx.lineWidth = 7;
        for (let k = 0; k < 9; k++) { const a = Math.PI * (k / 8) + Math.PI; ctx.beginPath(); ctx.moveTo(px + 8, HORIZON - 330); ctx.quadraticCurveTo(px + 8 + Math.cos(a) * 60, HORIZON - 360, px + 8 + Math.cos(a) * 120, HORIZON - 320 - Math.sin(a) * 40); ctx.stroke(); }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#9a8a78'], [1, '#6a5a4a']]);
}

/** Yoté: a village in the Sahel at golden hour, with a great baobab, round huts, and a pirogue on the river. */
function paintSahel(ctx) {
    const r = rng(97);
    vgrad(ctx, 0, HORIZON, [[0, '#6a9ac8'], [0.6, '#f0c890'], [1, '#f8dcae']]);
    glowDot(ctx, 1500, HORIZON - 120, 90, 'rgba(255, 220, 150, 0.6)');
    blob(ctx, 1500, HORIZON - 120, 34, 34, '#fff0c8');
    // The river along the horizon.
    vgrad(ctx, HORIZON - 26, HORIZON, [[0, '#d8a878'], [1, '#a88a6a']], 0, PANO_W);
    ctx.fillStyle = '#3a2a1a'; // a pirogue
    ctx.beginPath(); ctx.moveTo(1650, HORIZON - 14); ctx.quadraticCurveTo(1720, HORIZON - 4, 1800, HORIZON - 16); ctx.lineTo(1790, HORIZON - 10); ctx.quadraticCurveTo(1720, HORIZON, 1660, HORIZON - 9); ctx.fill();
    ctx.fillRect(1745, HORIZON - 50, 3, 38);
    // Round huts with conical thatch.
    for (const [x, s] of [[260, 1], [430, 0.8], [600, 1.1], [1980, 0.9]]) {
        ctx.fillStyle = '#b07a4a'; ctx.fillRect(x - 50 * s, HORIZON - 70 * s, 100 * s, 70 * s);
        ctx.fillStyle = '#8a6a3a';
        ctx.beginPath(); ctx.moveTo(x - 66 * s, HORIZON - 64 * s); ctx.lineTo(x, HORIZON - 150 * s); ctx.lineTo(x + 66 * s, HORIZON - 64 * s); ctx.fill();
        ctx.fillStyle = '#3a2414'; ctx.fillRect(x - 12 * s, HORIZON - 44 * s, 24 * s, 44 * s);
    }
    // The baobab: a vast trunk and stubby branches like roots in the sky.
    const bx = 1050;
    ctx.fillStyle = '#8a7060';
    ctx.beginPath(); ctx.moveTo(bx - 90, HORIZON); ctx.quadraticCurveTo(bx - 70, HORIZON - 160, bx - 55, HORIZON - 250); ctx.lineTo(bx + 55, HORIZON - 250); ctx.quadraticCurveTo(bx + 70, HORIZON - 160, bx + 90, HORIZON); ctx.fill();
    ctx.strokeStyle = '#7a6050'; ctx.lineCap = 'round';
    for (let k = 0; k < 9; k++) {
        const a = -Math.PI / 2 + (k - 4) * 0.33, len = 90 + r() * 70;
        ctx.lineWidth = 18 - Math.abs(k - 4) * 2;
        ctx.beginPath(); ctx.moveTo(bx + (k - 4) * 12, HORIZON - 245);
        ctx.lineTo(bx + (k - 4) * 12 + Math.cos(a) * len, HORIZON - 245 + Math.sin(a) * len); ctx.stroke();
        blob(ctx, bx + (k - 4) * 12 + Math.cos(a) * len, HORIZON - 245 + Math.sin(a) * len, 26, 12, 'rgba(110, 130, 60, 0.85)');
    }
    // Acacias on the plain.
    for (const x of [150, 820, 1350, 1880]) {
        ctx.strokeStyle = '#4a3828'; ctx.lineWidth = 6;
        ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.lineTo(x + 6, HORIZON - 70); ctx.stroke();
        blob(ctx, x + 6, HORIZON - 78, 70, 14, '#5a6a32');
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d0a870'], [1, '#a8804a']]);
}

/** Kharbga: an oasis on the edge of the great sands, with a brick village, a white dome, date palms and a tethered camel. */
function paintJerid(ctx) {
    const r = rng(2207);
    vgrad(ctx, 0, HORIZON, [[0, '#4f8fc4'], [0.6, '#b8d0d4'], [1, '#f6dfb4']]);
    // Dunes, far to near, each with its shadowed side.
    for (const [base, height, light, dark, step] of [[70, 46, '#eac48a', '#d2a468', 380], [34, 40, '#dfb072', '#c08c50', 520]]) {
        for (let x = -200; x < PANO_W + 200; x += step) {
            const w = step * (0.7 + r() * 0.3), h = height * (0.7 + r() * 0.5), top = HORIZON - base - h, peak = x + w * (0.1 + r() * 0.3);
            ctx.fillStyle = light;
            ctx.beginPath(); ctx.moveTo(x - w, HORIZON); ctx.quadraticCurveTo(x - w * 0.3, HORIZON - base, peak, top); ctx.quadraticCurveTo(x + w * 0.6, HORIZON - base * 0.8, x + w * 1.1, HORIZON); ctx.fill();
            ctx.fillStyle = dark;
            ctx.beginPath(); ctx.moveTo(peak, top); ctx.quadraticCurveTo(x + w * 0.6, HORIZON - base * 0.8, x + w * 1.1, HORIZON); ctx.lineTo(peak + w * 0.12, HORIZON); ctx.quadraticCurveTo(peak + w * 0.2, HORIZON - base * 0.6, peak, top); ctx.fill();
        }
    }
    // The village: flat-roofed houses of small bricks, patterned over their doors.
    for (let x = 560, k = 0; x < 1180; k++) {
        const w = 70 + r() * 60, h = 60 + r() * 60;
        ctx.fillStyle = ['#cfa268', '#c2935a', '#d8b07a'][k % 3]; ctx.fillRect(x, HORIZON - h, w, h);
        ctx.fillStyle = 'rgba(96, 60, 28, 0.35)';
        for (let bx = x + 8; bx < x + w - 10; bx += 12) for (let row = 0; row < 3; row++) if ((row + Math.round((bx - x) / 12)) % 2) ctx.fillRect(bx, HORIZON - h + 8 + row * 7, 8, 4);
        ctx.fillStyle = k % 2 ? '#2f6c9c' : '#4a2f1a';
        ctx.fillRect(x + w / 2 - 9, HORIZON - 34, 18, 34); blob(ctx, x + w / 2, HORIZON - 34, 9, 9, ctx.fillStyle);
        x += w - 4;
    }
    // A whitewashed shrine.
    ctx.fillStyle = '#f6f0e2'; ctx.fillRect(1235, HORIZON - 66, 96, 66); blob(ctx, 1283, HORIZON - 66, 40, 40, '#f6f0e2');
    ctx.fillStyle = 'rgba(120, 130, 150, 0.25)'; ctx.fillRect(1300, HORIZON - 66, 31, 66);
    ctx.fillStyle = '#2e7a5a'; ctx.fillRect(1272, HORIZON - 38, 22, 38); blob(ctx, 1283, HORIZON - 38, 11, 11, '#2e7a5a');
    // Date palms, tall and leaning a little, with orange dates under the crown.
    ctx.lineCap = 'round';
    for (const [x, h] of [[120, 190], [215, 240], [310, 170], [470, 220], [1390, 230], [1480, 180], [1590, 250], [1700, 200], [1960, 210]]) {
        const lean = (r() - 0.5) * 40, tx = x + lean, ty = HORIZON - h;
        ctx.strokeStyle = '#7a5836'; ctx.lineWidth = 13;
        ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.quadraticCurveTo(x + lean * 0.2, HORIZON - h * 0.6, tx, ty); ctx.stroke();
        for (const dx of [-14, 0, 14]) blob(ctx, tx + dx, ty + 18, 7, 13, '#c8742a');
        for (let k = 0; k < 13; k++) {
            const a = Math.PI * (1.12 - k * 0.103) * -1, len = 66 + r() * 22, ex = tx + Math.cos(a) * len, ey = ty + Math.sin(a) * len * 0.6 + 26;
            ctx.strokeStyle = k % 2 ? '#4f7434' : '#3f622c'; ctx.lineWidth = 7;
            ctx.beginPath(); ctx.moveTo(tx, ty); ctx.quadraticCurveTo(tx + Math.cos(a) * len * 0.6, ty + Math.sin(a) * len * 0.75, ex, ey); ctx.stroke();
        }
    }
    // A camel at rest beside the palms.
    ctx.fillStyle = '#b8864e';
    blob(ctx, 1820, HORIZON - 26, 52, 24, '#b8864e'); blob(ctx, 1812, HORIZON - 50, 22, 18, '#b8864e');
    ctx.strokeStyle = '#b8864e'; ctx.lineWidth = 14;
    ctx.beginPath(); ctx.moveTo(1866, HORIZON - 26); ctx.quadraticCurveTo(1902, HORIZON - 24, 1900, HORIZON - 72); ctx.stroke();
    blob(ctx, 1910, HORIZON - 76, 18, 9, '#b8864e');
    ctx.fillStyle = '#a03a2a'; ctx.fillRect(1796, HORIZON - 58, 34, 22);
    vgrad(ctx, HORIZON, PANO_H, [[0, '#dcb072'], [1, '#b98848']]);
}

function paintTika(ctx) {
    const r = rng(341);
    vgrad(ctx, 0, HORIZON, [[0, '#72bbdc'], [0.8, '#ffe5ad'], [1, '#fff3ce']]);
    blob(ctx, 655, HORIZON - 174, 46, 46, '#fff8cd');
    // The volcano: smoke at its mouth, ridges down its sides and a lower island behind it.
    for (let i = 0; i < 16; i++) blob(ctx, 440 + i * 9, HORIZON - 238 - i * 6, 14 + i * 2.4, 9 + i * 1.6, 'rgba(255, 250, 238, 0.32)');
    ctx.fillStyle = '#86adab';
    ctx.beginPath();
    for (const [x, y] of [[1010, 70], [1130, 104], [1240, 128], [1330, 98], [1490, 70]]) ctx.lineTo(x, HORIZON - y);
    ctx.fill();
    const slope = ctx.createLinearGradient(0, HORIZON - 231, 0, HORIZON - 70);
    slope.addColorStop(0, '#6b8587'); slope.addColorStop(0.45, '#4f7f74'); slope.addColorStop(1, '#4a7c52');
    ctx.fillStyle = slope;
    ctx.beginPath();
    ctx.moveTo(40, HORIZON - 70);
    ctx.quadraticCurveTo(330, HORIZON - 112, 414, HORIZON - 231);
    ctx.quadraticCurveTo(441, HORIZON - 220, 468, HORIZON - 228);
    ctx.quadraticCurveTo(560, HORIZON - 112, 876, HORIZON - 70);
    ctx.fill();
    ctx.lineWidth = 3;
    for (let i = 0; i < 9; i++) {
        const spread = i / 4 - 1;
        ctx.strokeStyle = spread < 0 ? 'rgba(30, 62, 58, 0.22)' : 'rgba(255, 236, 184, 0.2)';
        ctx.beginPath(); ctx.moveTo(441 + 22 * spread, HORIZON - 222);
        ctx.quadraticCurveTo(441 + 95 * spread, HORIZON - 130, 441 + 300 * spread, HORIZON - 73); ctx.stroke();
    }
    ctx.fillStyle = '#329aab';
    ctx.fillRect(0, HORIZON - 72, PANO_W, 72);
    for (let i = 0; i < 410; i++) {
        ctx.fillStyle = '#ffefc788';
        ctx.fillRect(r() * PANO_W, HORIZON - 70 + r() * 65, 4 + r() * 26, 2);
    }
    for (let x = 0; x < PANO_W; x += 14)
        blob(ctx, x, HORIZON - r() * 18, 22, 23, r() < 0.5 ? '#537333' : '#71842e');
}

/** Kalik: evening in a swept yard, with ridges beyond the roofs. */
function paintKalik(ctx) {
    const r = rng(276);
    vgrad(ctx, 0, HORIZON, [[0, '#949ebc'], [0.58, '#ffc184'], [1, '#ffde99']]);
    blob(ctx, 520, HORIZON - 216, 56, 56, '#ffedb7');
    for (const [layer, colour] of ['#ae7862', '#765d52', '#555338'].entries()) {
        ctx.fillStyle = colour;
        ctx.beginPath();
        ctx.moveTo(0, HORIZON);
        for (let x = 0; x <= PANO_W + 12; x += 12)
            ctx.lineTo(x, HORIZON - 165 + 52 * layer + 44 * Math.sin(x / 134 + layer) - r() * 12);
        ctx.lineTo(PANO_W, HORIZON); ctx.fill();
    }
    for (let x = 0; x < PANO_W; x += 20) {
        const y = HORIZON - 38 - r()*44;
        blob(ctx, x, y, 42, 46, r() < 0.5 ? '#4f532c' : '#68652e');
    }
    for (const x of [180, 940, 1520]) {
        ctx.fillStyle = '#613a24'; ctx.fillRect(x-132,HORIZON-112,264,112);
        for (let j=-6; j<=6; j++) {
            ctx.fillStyle = j<0 ? '#cd8e52' : '#a06538';
            ctx.fillRect(x+j*20,HORIZON-95,18,95);
        }
        ctx.fillStyle = '#362619'; ctx.fillRect(x-23,HORIZON-79,46,79);
        ctx.beginPath(); ctx.moveTo(x-175,HORIZON-92);
        ctx.lineTo(x-76,HORIZON-204); ctx.lineTo(x+76,HORIZON-204);
        ctx.lineTo(x+175,HORIZON-92); ctx.fill();
        for (let j=-82; j<=82; j++) {
            ctx.strokeStyle = r()<0.5 ? '#b67a3c' : '#89522c';
            ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(x+j*0.93,HORIZON-205);
            ctx.lineTo(x+j*2,HORIZON-89+r()*12); ctx.stroke();
        }
    }
    ctx.fillStyle = '#bd7946'; ctx.fillRect(0,HORIZON-12,PANO_W,12);
}

/** Lafo: a village by a lagoon in Tonga, with thatched houses, palms, small green islands and the reef. */
function paintVavau(ctx) {
    const r = rng(1773);
    vgrad(ctx, 0, HORIZON, [[0, '#3f8fd0'], [0.6, '#9fd2ee'], [1, '#e6f5f6']]);
    for (let k = 0; k < 9; k++) { const x = r() * PANO_W, y = 40 + r() * 130; for (let j = 0; j < 7; j++) blob(ctx, x + j * 26, y + r() * 14, 34, 15 + r() * 9, 'rgba(255, 255, 255, 0.55)'); }
    // Low islands, overhung where the sea has eaten them, then the lagoon and the line of the reef.
    for (const [x, w, h] of [[300, 210, 46], [720, 150, 34], [1010, 260, 58], [1500, 190, 42]]) {
        ctx.fillStyle = '#3f7f4c'; ctx.beginPath(); ctx.moveTo(x - w, HORIZON - 66); ctx.quadraticCurveTo(x - w * 0.6, HORIZON - 70 - h, x, HORIZON - 68 - h); ctx.quadraticCurveTo(x + w * 0.7, HORIZON - 72 - h, x + w, HORIZON - 66); ctx.fill();
        ctx.fillStyle = '#c9bd98'; ctx.beginPath(); ctx.moveTo(x - w, HORIZON - 67); ctx.lineTo(x + w, HORIZON - 67); ctx.lineTo(x + w * 0.93, HORIZON - 56); ctx.lineTo(x - w * 0.93, HORIZON - 56); ctx.fill();
    }
    vgrad(ctx, HORIZON - 58, HORIZON, [[0, '#1f7fb4'], [0.35, '#2fb0c4'], [1, '#9fe4d8']]);
    for (let x = 0; x < PANO_W; x += 30) blob(ctx, x + r() * 20, HORIZON - 50, 20, 2.4, 'rgba(255, 255, 255, 0.85)');
    // Houses with rounded ends and deep thatch, open at the sides.
    for (const [x, s] of [[150, 1.1], [600, 0.8], [1290, 0.9], [1760, 1.15]]) {
        const w = 150 * s, top = HORIZON - 190 * s, eave = HORIZON - 82 * s;
        ctx.fillStyle = '#3a2a1c'; ctx.fillRect(x - w * 0.8, eave, w * 1.6, HORIZON - eave);
        ctx.fillStyle = '#d9b878'; for (let k = 0; k < 7; k++) ctx.fillRect(x - w * 0.8 + k * w * 0.26, eave, 7 * s, HORIZON - eave);
        ctx.fillStyle = '#a8814a'; ctx.beginPath(); ctx.moveTo(x - w, eave + 8); ctx.quadraticCurveTo(x - w * 0.8, top, x - w * 0.45, top); ctx.lineTo(x + w * 0.45, top); ctx.quadraticCurveTo(x + w * 0.8, top, x + w, eave + 8); ctx.fill();
        ctx.strokeStyle = 'rgba(80, 52, 22, 0.45)'; ctx.lineWidth = 2; for (let k = -9; k <= 9; k++) { ctx.beginPath(); ctx.moveTo(x + k * w * 0.048, top + 4); ctx.lineTo(x + k * w * 0.105, eave + 6); ctx.stroke(); }
    }
    // Coconut palms.
    for (const [x, s] of [[390, 1.1], [470, 0.85], [905, 0.95], [1450, 1.15], [1560, 0.9], [1960, 1]]) {
        const tx = x + 34 * s, ty = HORIZON - 330 * s;
        ctx.strokeStyle = '#7a6248'; ctx.lineCap = 'round'; ctx.lineWidth = 12 * s; ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.quadraticCurveTo(x - 26 * s, HORIZON - 180 * s, tx, ty); ctx.stroke();
        for (let k = 0; k < 9; k++) {
            const a = -Math.PI * 1.1 + k * Math.PI * 1.2 / 8, ex = tx + Math.cos(a) * 135 * s, ey = ty + Math.sin(a) * 50 * s + 62 * s;
            ctx.fillStyle = k % 2 ? '#2f7a3c' : '#3f9448'; ctx.beginPath(); ctx.moveTo(tx, ty); ctx.quadraticCurveTo(tx + Math.cos(a) * 80 * s, ty + Math.sin(a) * 72 * s - 14 * s, ex, ey); ctx.quadraticCurveTo(tx + Math.cos(a) * 66 * s, ty + Math.sin(a) * 44 * s + 16 * s, tx, ty); ctx.fill();
        }
        for (const [dx, dy] of [[-9, 8], [8, 10], [0, 16]]) blob(ctx, tx + dx * s, ty + dy * s, 9 * s, 10 * s, '#6a4a22');
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#ecdcb4'], [1, '#c8b088']]);
}

/** Botifarra: a village high in the Pyrenees, with snow on the peaks, slate roofs and a Romanesque church with its tall bell tower. */
function paintPyrenees(ctx) {
    const r = rng(1278);
    vgrad(ctx, 0, HORIZON, [[0, '#3f86c4'], [0.6, '#a9d0e6'], [1, '#e6eee8']]);
    for (let k = 0; k < 8; k++) { const x = r() * PANO_W, y = 50 + r() * 110; for (let b = 0; b < 5; b++) blob(ctx, x + b * 30, y - (b % 2) * 10, 36, 15, 'rgba(255, 255, 255, 0.5)'); }
    // Peaks with snow, then darker slopes of pine.
    for (let x = -60; x < PANO_W + 160; x += 170) {
        const h = 230 + r() * 110, w = 190 + r() * 60, px = x + (r() - 0.5) * 50, top = HORIZON - h;
        ctx.fillStyle = '#7c8ea0'; ctx.beginPath(); ctx.moveTo(px - w, HORIZON); ctx.lineTo(px, top); ctx.lineTo(px + w, HORIZON); ctx.fill();
        ctx.fillStyle = '#5f7084'; ctx.beginPath(); ctx.moveTo(px, top); ctx.lineTo(px + w, HORIZON); ctx.lineTo(px + w * 0.2, HORIZON); ctx.fill();
        ctx.fillStyle = '#f4f8fb'; ctx.beginPath(); ctx.moveTo(px, top); ctx.lineTo(px + w * 0.3, top + h * 0.3); ctx.lineTo(px + w * 0.14, top + h * 0.24); ctx.lineTo(px + w * 0.04, top + h * 0.36); ctx.lineTo(px - w * 0.1, top + h * 0.23); ctx.lineTo(px - w * 0.27, top + h * 0.29); ctx.fill();
    }
    ctx.fillStyle = '#4c7150'; ctx.beginPath(); ctx.moveTo(0, HORIZON);
    for (let x = 0; x <= PANO_W; x += 16) { const u = x / PANO_W * Math.PI * 2; ctx.lineTo(x, HORIZON - 88 - 26 * Math.sin(u * 3 + 1) - 12 * Math.sin(u * 8)); }
    ctx.lineTo(PANO_W, HORIZON); ctx.fill();
    for (let k = 0; k < 130; k++) {
        const x = r() * PANO_W, y = HORIZON - 30 - r() * 62, s = 0.7 + r() * 0.5;
        ctx.fillStyle = k % 2 ? '#2f5540' : '#3b6548';
        ctx.beginPath(); ctx.moveTo(x, y - 34 * s); ctx.lineTo(x + 10 * s, y); ctx.lineTo(x - 10 * s, y); ctx.fill();
    }
    /** Rough stonework, over a wall just painted. */
    const stones = (x, w, h) => { for (let k = 0; k < w * h / 110; k++) { ctx.fillStyle = k % 2 ? 'rgba(70, 56, 40, 0.2)' : 'rgba(255, 246, 224, 0.2)'; ctx.fillRect(x + r() * (w - 12), HORIZON - 5 - r() * (h - 6), 7 + r() * 6, 4); } };
    // Stone houses with slate roofs, wooden balconies and geraniums.
    for (const x0 of [70, 330, 820, 1080, 1350, 1700]) for (let k = 0; k < 2; k++) {
        const x = x0 + k * 118, w = 112, h = 78 + r() * 48;
        ctx.fillStyle = k ? '#a8957a' : '#b9a588'; ctx.fillRect(x, HORIZON - h, w, h); stones(x, w, h);
        ctx.fillStyle = '#46505a'; ctx.beginPath(); ctx.moveTo(x - 10, HORIZON - h + 5); ctx.lineTo(x + w / 2, HORIZON - h - 40); ctx.lineTo(x + w + 10, HORIZON - h + 5); ctx.fill();
        ctx.fillStyle = '#3b2a1c'; for (const dx of [18, 72]) ctx.fillRect(x + dx, HORIZON - h + 18, 20, 26);
        ctx.fillStyle = '#6b4526'; ctx.fillRect(x + 8, HORIZON - h + 46, w - 16, 6);
        for (let g = 0; g < 9; g++) blob(ctx, x + 14 + g * 10.5, HORIZON - h + 45, 5, 4, g % 3 ? '#c8323c' : '#4f8a4a');
    }
    // The church: a low nave with a round apse, and the bell tower with its pairs of arches.
    const x = 610;
    ctx.fillStyle = '#b8a78c'; ctx.fillRect(x, HORIZON - 84, 150, 84); stones(x, 150, 84);
    ctx.fillStyle = '#a89880'; ctx.fillRect(x + 150, HORIZON - 62, 40, 62); blob(ctx, x + 190, HORIZON - 31, 14, 31, '#a89880');
    ctx.fillStyle = '#46505a'; ctx.beginPath(); ctx.moveTo(x - 8, HORIZON - 80); ctx.lineTo(x + 20, HORIZON - 122); ctx.lineTo(x + 130, HORIZON - 122); ctx.lineTo(x + 158, HORIZON - 80); ctx.fill();
    ctx.beginPath(); ctx.moveTo(x + 146, HORIZON - 60); ctx.lineTo(x + 160, HORIZON - 80); ctx.lineTo(x + 208, HORIZON - 60); ctx.fill();
    ctx.fillStyle = '#bfae92'; ctx.fillRect(x - 58, HORIZON - 236, 58, 236); stones(x - 58, 58, 236);
    ctx.fillStyle = 'rgba(60, 46, 34, 0.25)'; ctx.fillRect(x - 14, HORIZON - 236, 14, 236);
    for (let f = 0; f < 3; f++) for (const dx of [-46, -24]) { const y = HORIZON - 212 + f * 52; ctx.fillStyle = '#33271d'; ctx.fillRect(x + dx, y, 13, 22); blob(ctx, x + dx + 6.5, y, 6.5, 6.5, '#33271d'); }
    ctx.fillStyle = '#46505a'; ctx.beginPath(); ctx.moveTo(x - 66, HORIZON - 234); ctx.lineTo(x - 29, HORIZON - 284); ctx.lineTo(x + 8, HORIZON - 234); ctx.fill();
    vgrad(ctx, HORIZON, PANO_H, [[0, '#9a8c78'], [1, '#6d6050']]);
}

/** Kwin: a valley in Papua New Guinea's highlands, with cloud between the ridges, round thatched houses and garden mounds. */
function paintHighlands(ctx) {
    const r = rng(1953);
    vgrad(ctx, 0, HORIZON, [[0, '#5f9ccb'], [0.6, '#bcd8e2'], [1, '#eef0e2']]);
    for (let k = 0; k < 14; k++) { const x = r() * PANO_W, y = 60 + r() * 150; for (let b = 0; b < 5; b++) blob(ctx, x + b * 34, y - (b % 2) * 14, 44, 20, 'rgba(255, 255, 255, 0.55)'); }
    // Ridge behind ridge, each greener, with cloud lying in between.
    for (const [base, rise, colour] of [[190, 90, '#7fa3b4'], [130, 80, '#5f8f86'], [74, 60, '#41764f']]) {
        ctx.fillStyle = colour; ctx.beginPath(); ctx.moveTo(0, HORIZON);
        const a = r() * 6, b = r() * 6;
        for (let x = 0; x <= PANO_W; x += 16) {
            const u = x / PANO_W * Math.PI * 2;
            ctx.lineTo(x, HORIZON - base - rise * (0.5 * Math.sin(u * 3 + a) + 0.3 * Math.sin(u * 7 + b) + 0.12 * Math.sin(u * 23 + a)));
        }
        ctx.lineTo(PANO_W, HORIZON); ctx.fill();
        for (let k = 0; k < 16; k++) blob(ctx, r() * PANO_W, HORIZON - base * 0.55, 110 + r() * 90, 12, 'rgba(240, 246, 244, 0.3)');
    }
    // Sweet potato gardens: rows of round mounds.
    ctx.fillStyle = '#5d8a45'; ctx.fillRect(0, HORIZON - 22, PANO_W, 22);
    for (let x = 0; x < PANO_W; x += 26) { blob(ctx, x, HORIZON - 14, 11, 7, '#7a5a3a'); blob(ctx, x, HORIZON - 19, 9, 5, '#4d8a3c'); }
    // Casuarinas, thin and feathery, planted in stands.
    for (const x0 of [90, 640, 1240, 1770]) for (let k = 0; k < 6; k++) {
        const x = x0 + k * 32 + r() * 14, h = 130 + r() * 80;
        ctx.strokeStyle = '#5a4632'; ctx.lineWidth = 5; ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.lineTo(x, HORIZON - h); ctx.stroke();
        for (let b = 0; b < 12; b++) blob(ctx, x + (r() - 0.5) * 24, HORIZON - h * (0.35 + b * 0.058), 19 - b * 1.1, 9, b % 2 ? '#3d6b42' : '#4f7f4d');
    }
    // Round houses: woven walls under a deep cone of grass thatch.
    for (const [x, s] of [[360, 1], [490, 0.8], [930, 1.1], [1080, 0.85], [1520, 1], [1650, 0.75]]) {
        const w = 62 * s, h = 40 * s;
        ctx.fillStyle = '#b08a56'; ctx.fillRect(x - w, HORIZON - h, w * 2, h);
        ctx.fillStyle = 'rgba(80, 52, 26, 0.4)';
        for (let bx = -w, k = 0; bx < w; bx += 10, k++) for (let row = 0; row < 4; row++) if ((row + k) % 2) ctx.fillRect(x + bx, HORIZON - h + row * 10 * s, 10, 10 * s);
        ctx.fillStyle = '#2e2016'; ctx.fillRect(x - 11 * s, HORIZON - 34 * s, 22 * s, 34 * s);
        ctx.fillStyle = '#8c7444'; ctx.beginPath(); ctx.moveTo(x - w - 18 * s, HORIZON - h + 8 * s); ctx.quadraticCurveTo(x - w * 0.5, HORIZON - h - 40 * s, x, HORIZON - h - 84 * s); ctx.quadraticCurveTo(x + w * 0.5, HORIZON - h - 40 * s, x + w + 18 * s, HORIZON - h + 8 * s); ctx.fill();
        ctx.strokeStyle = 'rgba(60, 44, 20, 0.3)'; ctx.lineWidth = 2;
        for (let k = -6; k <= 6; k++) { ctx.beginPath(); ctx.moveTo(x, HORIZON - h - 80 * s); ctx.lineTo(x + k * w / 5.6, HORIZON - h + 6 * s); ctx.stroke(); }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#5d8a45'], [1, '#3d6a30']]);
}

/** Konter a Matt: Luxembourg's old town on its sandstone cliffs, with the casemates' windows, a viaduct and the Alzette below. */
function paintLuxembourg(ctx) {
    const r = rng(1867);
    vgrad(ctx, 0, HORIZON, [[0, '#6f9cc4'], [0.6, '#b9d3e2'], [1, '#f3e6cc']]);
    for (let k = 0; k < 11; k++) { const x = r() * PANO_W, y = 50 + r() * 150; for (let j = 0; j < 7; j++) blob(ctx, x + j * 28, y + r() * 12, 36, 12 + r() * 9, 'rgba(255, 252, 244, 0.55)'); }
    for (let k = 0; k < 70; k++) blob(ctx, r() * PANO_W, HORIZON - 46 - r() * 26, 60 + r() * 60, 26, ['#8ea88c', '#7f9d80', '#9ab394'][k % 3]);
    const wall = ['#ecdcb8', '#e3cfa4', '#f3ead4', '#dcc3a0', '#e9d2c0'], slate = ['#4a5260', '#56606e', '#3f4754'];
    const house = (x, base, w, h) => {
        ctx.fillStyle = wall[Math.floor(r() * 5)]; ctx.fillRect(x, base - h, w, h + 4);
        ctx.fillStyle = slate[Math.floor(r() * 3)];
        ctx.beginPath(); ctx.moveTo(x - 3, base - h); ctx.lineTo(x + w * 0.22, base - h - w * 0.5); ctx.lineTo(x + w * 0.78, base - h - w * 0.5); ctx.lineTo(x + w + 3, base - h); ctx.fill();
        ctx.fillStyle = '#5b6672';
        for (let u = x + 6; u < x + w - 7; u += 12) for (let v = base - h + 9; v < base - 9; v += 17) ctx.fillRect(u, v, 5, 9);
    };
    const spire = (x, base, w, h) => {
        ctx.fillStyle = '#d9c7a0'; ctx.fillRect(x - w / 2, base - h * 0.45, w, h * 0.45);
        ctx.fillStyle = '#414a58'; ctx.beginPath(); ctx.moveTo(x - w * 0.62, base - h * 0.45); ctx.quadraticCurveTo(x - w * 0.16, base - h * 0.6, x, base - h); ctx.quadraticCurveTo(x + w * 0.16, base - h * 0.6, x + w * 0.62, base - h * 0.45); ctx.fill();
    };
    // Two stretches of cliff with the upper town on them, and a viaduct over each gap.
    const cliffs = [[120, 900], [1240, 1880]];
    for (const [from, to] of [[900, 1240], [1880, 2168]]) for (const shift of [0, -PANO_W]) {
        const y = HORIZON - 132, step = (to - from) / 5;
        ctx.fillStyle = '#c4ab7e'; ctx.fillRect(from + shift - 20, y, to - from + 40, 132);
        ctx.fillStyle = '#a9c0a4';
        for (let k = 0; k < 5; k++) { const x = from + shift + (k + 0.5) * step, w = step * 0.36; ctx.beginPath(); ctx.moveTo(x - w, HORIZON); ctx.lineTo(x - w, y + 18 + w); ctx.arc(x, y + 18 + w, w, Math.PI, 0); ctx.lineTo(x + w, HORIZON); ctx.fill(); }
        ctx.fillStyle = '#dcc79c'; ctx.fillRect(from + shift - 20, y - 5, to - from + 40, 8);
    }
    for (const [from, to] of cliffs) {
        const top = HORIZON - 138;
        for (let x = from + 26; x < to - 60;) { const w = 34 + r() * 26; house(x, top, w, 34 + r() * 40); x += w + 1; }
        const c = (from + to) / 2;
        for (const [dx, h] of [[-38, 190], [0, 214], [40, 190]]) spire(c + dx, top, 24, h);
        ctx.save();
        ctx.beginPath(); ctx.moveTo(from - 40, HORIZON);
        for (let x = from; x <= to; x += 34) ctx.lineTo(x, top - 2 + r() * 8);
        ctx.lineTo(to + 40, HORIZON); ctx.closePath(); ctx.clip();
        vgrad(ctx, top - 8, HORIZON, [[0, '#d8bd8a'], [0.55, '#c0a070'], [1, '#97805a']]);
        for (let k = 0; k < 46; k++) { ctx.fillStyle = k % 2 ? 'rgba(110, 84, 50, 0.28)' : 'rgba(255, 238, 200, 0.22)'; ctx.fillRect(from - 40 + r() * (to - from + 80), top + r() * 138, 40 + r() * 110, 2.5); }
        for (let row = 0; row < 2; row++) for (let x = from + 40 + row * 24; x < to - 30; x += 58) { const y = top + 34 + row * 30; ctx.fillStyle = '#4a3a28'; ctx.beginPath(); ctx.arc(x, y, 7, Math.PI, 0); ctx.lineTo(x + 7, y + 10); ctx.lineTo(x - 7, y + 10); ctx.fill(); }
        for (let k = 0; k < 40; k++) blob(ctx, from - 20 + r() * (to - from + 40), HORIZON - 34 - r() * r() * 70, 14 + r() * 16, 8 + r() * 8, ['#4f7a48', '#5f8b52', '#3f6a40'][k % 3]);
        ctx.restore();
    }
    // The lower town along the river.
    for (let x = 0; x < PANO_W;) { const w = 32 + r() * 24; if (r() < 0.72) house(x, HORIZON - 12, w, 24 + r() * 20); else for (let j = 0; j < 5; j++) blob(ctx, x + w * r(), HORIZON - 22 - r() * 20, 17, 14, ['#467243', '#5a874e'][j % 2]); x += w + 2; }
    vgrad(ctx, HORIZON - 14, HORIZON + 4, [[0, '#6f98a8'], [1, '#9dbcc0']]);
    for (let k = 0; k < 90; k++) { ctx.fillStyle = 'rgba(255, 255, 255, 0.3)'; ctx.fillRect(r() * PANO_W, HORIZON - 12 + r() * 12, 14 + r() * 34, 1.4); }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#b7a37c'], [1, '#84704e']]);
}

/** Hanahuda: Palau's rock islands, green mushrooms on a turquoise lagoon, and a bai, the painted meeting house. */
function paintRockIslands(ctx) {
    const r = rng(680);
    vgrad(ctx, 0, HORIZON, [[0, '#2f86c8'], [0.6, '#8accea'], [1, '#e2f4f2']]);
    for (let k = 0; k < 10; k++) { const x = r() * PANO_W, y = 40 + r() * 140; for (let j = 0; j < 7; j++) blob(ctx, x + j * 26, y + r() * 14, 34, 14 + r() * 10, 'rgba(255, 255, 255, 0.6)'); }
    vgrad(ctx, HORIZON - 74, HORIZON, [[0, '#1c6fa6'], [0.4, '#22a7b8'], [1, '#7fe0d0']]);
    for (let i = 0; i < 90; i++) { ctx.fillStyle = 'rgba(255, 255, 255, 0.3)'; ctx.fillRect(r() * PANO_W, HORIZON - 60 + r() * 56, 16 + r() * 40, 1.6); }
    // The islands: a dome of forest over a rock foot that the sea has cut in under.
    const islands = [];
    for (let k = 0; k < 17; k++) islands.push([r() * PANO_W, 40 + r() * 90, 60 + r() * 100, HORIZON - 58 + r() * 44]);
    for (const [x, w, h, y] of islands.sort((a, b) => a[3] - b[3])) {
        ctx.fillStyle = 'rgba(10, 60, 70, 0.35)'; ctx.beginPath(); ctx.ellipse(x, y + 4, w * 0.95, 5, 0, 0, 7); ctx.fill();
        ctx.fillStyle = '#8d8a78'; ctx.beginPath(); ctx.moveTo(x - w * 0.95, y - 15); ctx.quadraticCurveTo(x - w * 0.7, y - 4, x - w * 0.72, y + 3); ctx.lineTo(x + w * 0.72, y + 3); ctx.quadraticCurveTo(x + w * 0.7, y - 4, x + w * 0.95, y - 15); ctx.fill();
        ctx.fillStyle = '#2c6b3a'; ctx.beginPath(); ctx.moveTo(x - w, y - 12); ctx.bezierCurveTo(x - w, y - h, x - w * 0.4, y - h * 1.15, x, y - h); ctx.bezierCurveTo(x + w * 0.5, y - h * 1.1, x + w, y - h * 0.8, x + w, y - 12); ctx.fill();
        for (let j = 0; j < 46; j++) { const a = r() * Math.PI, q = Math.sqrt(r()) * 0.86; blob(ctx, x + Math.cos(a) * w * q, y - 16 - Math.sin(a) * h * 0.82 * q, 9 + r() * 9, 6 + r() * 6, ['#245c31', '#37803f', '#4a9648', '#2f7038'][j % 4]); }
    }
    // The bai on its stone platform: a steep roof, and a gable painted in bands.
    for (const [x, s] of [[560, 1], [1560, 0.86]]) {
        const base = HORIZON - 16 * s, eave = base - 78 * s, top = base - 330 * s, w = 150 * s;
        ctx.fillStyle = '#8b8678'; ctx.fillRect(x - w * 1.1, base, w * 2.2, 18 * s);
        ctx.fillStyle = '#6a4426'; ctx.fillRect(x - w * 0.62, eave, w * 1.24, base - eave);
        ctx.fillStyle = '#2a180e'; ctx.fillRect(x - w * 0.16, eave + 14 * s, w * 0.32, base - eave - 14 * s);
        ctx.fillStyle = '#8a6a3c'; ctx.beginPath(); ctx.moveTo(x - w, eave + 12 * s); ctx.quadraticCurveTo(x - w * 0.5, top + 90 * s, x, top - 14 * s); ctx.quadraticCurveTo(x + w * 0.5, top + 90 * s, x + w, eave + 12 * s); ctx.fill();
        ctx.save(); ctx.beginPath(); ctx.moveTo(x - w * 0.76, eave); ctx.quadraticCurveTo(x - w * 0.38, top + 110 * s, x, top + 24 * s); ctx.quadraticCurveTo(x + w * 0.38, top + 110 * s, x + w * 0.76, eave); ctx.clip();
        ctx.fillStyle = '#e9d8b0'; ctx.fillRect(x - w, top, w * 2, eave - top);
        for (let b = 0; b < 12; b++) {
            const y = eave - (b + 1) * 21 * s;
            ctx.fillStyle = ['#a8372a', '#2a1c16', '#c98f2f'][b % 3]; ctx.fillRect(x - w, y, w * 2, 5 * s);
            for (let q = -7; q <= 7; q++) { const u = x + q * 20 * s; if (b % 2) { ctx.beginPath(); ctx.moveTo(u - 7 * s, y + 18 * s); ctx.lineTo(u, y + 8 * s); ctx.lineTo(u + 7 * s, y + 18 * s); ctx.fill(); } else { ctx.beginPath(); ctx.ellipse(u, y + 13 * s, 7 * s, 3 * s, 0, 0, 7); ctx.fill(); } }
        }
        ctx.restore();
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d9cfa8'], [1, '#a89468']]);
}

/** Koi-Koi: an evening under the cherry trees by a river, with paper lanterns, the moon and a far mountain. */
function paintBlossomViewing(ctx) {
    const r = rng(1889);
    vgrad(ctx, 0, HORIZON, [[0, '#2b2a55'], [0.5, '#6f5588'], [0.82, '#d98f9c'], [1, '#f3c3a4']]);
    glowDot(ctx, 1330, 110, 170, 'rgba(255, 246, 214, 0.5)');
    ctx.fillStyle = '#fff6dc'; ctx.beginPath(); ctx.arc(1330, 110, 40, 0, Math.PI * 2); ctx.fill();
    // The mountain, with snow, and lower hills in the haze.
    ctx.fillStyle = '#5b5283'; ctx.beginPath(); ctx.moveTo(480, HORIZON); ctx.quadraticCurveTo(740, HORIZON - 90, 850, HORIZON - 250); ctx.lineTo(930, HORIZON - 250); ctx.quadraticCurveTo(1040, HORIZON - 90, 1300, HORIZON); ctx.fill();
    ctx.fillStyle = '#efe6f2'; ctx.beginPath(); ctx.moveTo(812, HORIZON - 186); ctx.lineTo(850, HORIZON - 250); ctx.lineTo(930, HORIZON - 250); ctx.lineTo(970, HORIZON - 184); ctx.lineTo(936, HORIZON - 206); ctx.lineTo(908, HORIZON - 172); ctx.lineTo(880, HORIZON - 210); ctx.lineTo(848, HORIZON - 170); ctx.fill();
    ctx.fillStyle = 'rgba(86, 70, 112, 0.85)'; ctx.beginPath(); ctx.moveTo(0, HORIZON);
    for (let x = 0; x <= PANO_W; x += 40) ctx.lineTo(x, HORIZON - 52 - Math.sin(x / 170) * 22 - Math.sin(x / 61) * 8);
    ctx.lineTo(PANO_W, HORIZON); ctx.fill();
    // The river, holding the last of the light.
    vgrad(ctx, HORIZON - 34, HORIZON, [[0, '#e8b0a4'], [1, '#8c7098']]);
    for (let k = 0; k < 60; k++) { ctx.fillStyle = 'rgba(255, 236, 214, 0.35)'; ctx.fillRect(r() * PANO_W, HORIZON - 32 + r() * 28, 24 + r() * 50, 1.6); }
    // Cherry trees: a dark bent trunk under clouds of blossom.
    for (const [x, s] of [[120, 1.15], [430, 0.85], [1180, 0.8], [1560, 1.1], [1890, 0.95]]) {
        ctx.strokeStyle = '#33232c'; ctx.lineCap = 'round';
        for (const [w, dx, dy] of [[22, 14, -170], [12, -80, -200], [12, 100, -210]]) { ctx.lineWidth = w * s; ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.quadraticCurveTo(x - 12 * s, HORIZON - 90 * s, x + dx * s, HORIZON + dy * s); ctx.stroke(); }
        for (let k = 0; k < 120; k++) {
            const a = r() * Math.PI * 2, q = Math.sqrt(r());
            ctx.globalAlpha = 0.75; ctx.fillStyle = ['#f6c3d2', '#eea3bb', '#fbdde6', '#d98aa8'][k % 4];
            ctx.beginPath(); ctx.arc(x + Math.cos(a) * q * 165 * s, HORIZON - 235 * s + Math.sin(a) * q * 92 * s, (14 + r() * 16) * s, 0, Math.PI * 2); ctx.fill();
        }
        ctx.globalAlpha = 1;
    }
    // Lanterns on a string between the trees, and petals on the air.
    for (const [x0, x1] of [[130, 440], [1190, 1550], [1570, 1880]]) {
        const sag = t => HORIZON - 150 + 4 * 34 * t * (1 - t);
        ctx.strokeStyle = 'rgba(40, 24, 30, 0.8)'; ctx.lineWidth = 2; ctx.beginPath(); for (let k = 0; k <= 20; k++) ctx.lineTo(x0 + (x1 - x0) * k / 20, sag(k / 20)); ctx.stroke();
        for (let k = 1; k < 6; k++) { const x = x0 + (x1 - x0) * k / 6, y = sag(k / 6) + 18; glowDot(ctx, x, y, 44, 'rgba(255, 180, 90, 0.45)'); blob(ctx, x, y, 13, 17, k % 2 ? '#f4e6c8' : '#e8604a'); }
    }
    for (let k = 0; k < 160; k++) { ctx.fillStyle = 'rgba(255, 220, 230, 0.8)'; ctx.beginPath(); ctx.ellipse(r() * PANO_W, r() * HORIZON, 4, 2.4, r() * 3, 0, Math.PI * 2); ctx.fill(); }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#6b5a48'], [1, '#3c3028']]);
}

/** Hasami Shogi: a summer festival evening at a shrine, with paper lanterns, a torii and yatai stalls. */
function paintMatsuri(ctx) {
    const r = rng(89);
    vgrad(ctx, 0, HORIZON, [[0, '#1a1a3a'], [0.55, '#4a3a6a'], [0.85, '#c87a6a'], [1, '#e8a878']]);
    for (let k = 0; k < 80; k++) glowDot(ctx, r() * PANO_W, r() * HORIZON * 0.45, 1.5, 'rgba(255, 255, 240, 0.8)');
    // Wooded hills behind the shrine.
    ctx.fillStyle = '#1e2430';
    ctx.beginPath(); ctx.moveTo(0, HORIZON - 60);
    for (let x = 0; x <= PANO_W; x += 48) ctx.lineTo(x, HORIZON - 90 - Math.sin(x / 210) * 40 - r() * 14);
    ctx.lineTo(PANO_W, HORIZON); ctx.lineTo(0, HORIZON); ctx.fill();
    // The torii, vermilion.
    const tx = 1020, base = HORIZON - 4;
    ctx.fillStyle = '#c8321e';
    ctx.fillRect(tx - 150, base - 300, 26, 300); ctx.fillRect(tx + 124, base - 300, 26, 300);
    ctx.fillRect(tx - 180, base - 250, 360, 22);
    ctx.fillStyle = '#1a1210';
    ctx.beginPath(); ctx.moveTo(tx - 220, base - 318); ctx.quadraticCurveTo(tx, base - 290, tx + 220, base - 318); ctx.lineTo(tx + 205, base - 296); ctx.quadraticCurveTo(tx, base - 272, tx - 205, base - 296); ctx.fill();
    // Yatai stalls along both sides, lit from inside.
    for (const x of [140, 420, 1420, 1700]) {
        ctx.fillStyle = '#3a2a1e'; ctx.fillRect(x, base - 120, 200, 120);
        ctx.fillStyle = '#ffd890'; ctx.fillRect(x + 12, base - 90, 176, 60);
        ctx.fillStyle = r() < 0.5 ? '#c82a2a' : '#2a5ac8';
        for (let k = 0; k < 8; k++) ctx.fillRect(x - 10 + k * 27, base - 140, 22, 24 + (k % 2) * 6);
    }
    // Strings of paper lanterns, glowing.
    for (const [x0, x1, y] of [[0, 860, 150], [1180, PANO_W, 150], [200, 1900, 110]]) {
        ctx.strokeStyle = 'rgba(20, 14, 10, 0.8)'; ctx.lineWidth = 2;
        ctx.beginPath(); ctx.moveTo(x0, HORIZON - y - 60);
        ctx.quadraticCurveTo((x0 + x1) / 2, HORIZON - y + 10, x1, HORIZON - y - 60); ctx.stroke();
        for (let k = 1; k < 14; k++) {
            const t = k / 14, x = x0 + (x1 - x0) * t, yy = HORIZON - y - 60 + 4 * (70 / 1) * t * (1 - t) * 0.86;
            glowDot(ctx, x, yy + 18, 34, 'rgba(255, 170, 70, 0.35)');
            blob(ctx, x, yy + 18, 13, 17, k % 3 === 0 ? '#f0e8d0' : '#f08a3a');
        }
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#4a3a2a'], [1, '#2a2018']]);
}

/** Mū Tōrere: a marae on the East Coast of Aotearoa, with a carved wharenui, pōhutukawa in flower, the sea and Hikurangi. */
function paintMarae(ctx) {
    const r = rng(83);
    vgrad(ctx, 0, HORIZON, [[0, '#5a8ac8'], [0.65, '#a8cce8'], [1, '#e4eef0']]);
    for (let k = 0; k < 6; k++) blob(ctx, 200 + k * 340 + r() * 80, 120 + r() * 90, 120 + r() * 60, 26 + r() * 12, 'rgba(255, 255, 255, 0.7)');
    // Hikurangi, the first mountain to greet the sun, and the hills running down to the coast.
    ctx.fillStyle = '#5a6a7a';
    ctx.beginPath(); ctx.moveTo(1250, HORIZON - 40); ctx.lineTo(1520, HORIZON - 270); ctx.lineTo(1580, HORIZON - 262); ctx.lineTo(1900, HORIZON - 40); ctx.fill();
    blob(ctx, 1545, HORIZON - 255, 40, 12, 'rgba(250, 250, 255, 0.85)');
    ctx.fillStyle = '#4e6a3e';
    ctx.beginPath(); ctx.moveTo(0, HORIZON - 40);
    for (let x = 0; x <= PANO_W; x += 64) ctx.lineTo(x, HORIZON - 50 - Math.sin(x / 300) * 30 - r() * 10);
    ctx.lineTo(PANO_W, HORIZON); ctx.lineTo(0, HORIZON); ctx.fill();
    // The sea along the left, with white surf.
    vgrad(ctx, HORIZON - 40, HORIZON, [[0, '#2e6a8a'], [1, '#4a8aa8']], 0, 900);
    for (let k = 0; k < 30; k++) blob(ctx, r() * 900, HORIZON - 30 + r() * 26, 20 + r() * 30, 3, 'rgba(255, 255, 255, 0.6)');
    // The wharenui (meeting house): a steep gable with red carved bargeboards (maihi), a tekoteko at the peak,
    // carved posts and a porch.
    const cx = 1050, base = HORIZON - 8, half = 260, peak = base - 300;
    ctx.fillStyle = '#6a2a1a'; ctx.fillRect(cx - half + 40, base - 170, 2 * half - 80, 170); // the front wall, in shadow under the porch
    ctx.fillStyle = '#3a1a10'; ctx.fillRect(cx - 40, base - 130, 80, 130); // the doorway
    ctx.fillStyle = '#5a2a1a'; ctx.fillRect(cx + 110, base - 110, 60, 50); // the window
    ctx.fillStyle = '#b0301c';
    for (const sgn of [-1, 1]) {
        ctx.beginPath(); ctx.moveTo(cx, peak); ctx.lineTo(cx + sgn * (half + 20), base - 150); ctx.lineTo(cx + sgn * (half - 10), base - 150); ctx.lineTo(cx, peak + 34); ctx.fill();
        // The amo (front posts), carved in red with white paua eyes.
        ctx.fillRect(cx + sgn * (half - 22) - 16, base - 160, 32, 160);
        for (let k = 0; k < 4; k++) blob(ctx, cx + sgn * (half - 22), base - 140 + k * 36, 5, 5, '#e8f0f0');
    }
    ctx.strokeStyle = '#f0e8d8'; ctx.lineWidth = 3; // white koru scrolls painted along the maihi
    for (const sgn of [-1, 1]) for (let k = 1; k < 9; k++) {
        const t = k / 9, x = cx + sgn * t * (half + 5), y = peak + 17 + t * (base - 150 - peak - 17);
        ctx.beginPath(); ctx.arc(x, y, 7, 0, Math.PI * 1.5); ctx.stroke();
    }
    ctx.fillStyle = '#8a2414'; ctx.fillRect(cx - 14, peak - 50, 28, 54); blob(ctx, cx, peak - 56, 16, 14, '#8a2414'); // the tekoteko
    ctx.fillStyle = '#4a3a2e'; // the roof running back
    ctx.beginPath(); ctx.moveTo(cx, peak + 4); ctx.lineTo(cx + 420, peak + 60); ctx.lineTo(cx + 420 + half - 30, base - 160); ctx.lineTo(cx + half + 10, base - 152); ctx.fill();
    // Pōhutukawa, the New Zealand Christmas tree, crimson with flowers.
    for (const [x, s] of [[300, 1.2], [1650, 0.9], [1950, 1.1]]) {
        ctx.strokeStyle = '#4a3a30'; ctx.lineWidth = 14 * s;
        for (const a of [-0.7, -0.25, 0.25, 0.7]) { ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.quadraticCurveTo(x + a * 70 * s, HORIZON - 90 * s, x + a * 150 * s, HORIZON - 150 * s); ctx.stroke(); }
        for (let k = 0; k < 26; k++) blob(ctx, x + (r() - 0.5) * 340 * s, HORIZON - 170 * s + (r() - 0.5) * 110 * s, 40 * s, 26 * s, r() < 0.6 ? '#2e5230' : '#3a6238');
        for (let k = 0; k < 60; k++) blob(ctx, x + (r() - 0.5) * 340 * s, HORIZON - 170 * s + (r() - 0.5) * 120 * s, 6 * s, 5 * s, r() < 0.7 ? '#c8202a' : '#e83a3a');
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#6a8a44'], [1, '#3e5a2a']]);
}

/** Game of the Amazons: the Iguazú falls in the rainforest, with mist, a rainbow and a toucan. */
function paintIguazu(ctx) {
    const r = rng(79);
    vgrad(ctx, 0, HORIZON, [[0, '#6a9ec8'], [0.7, '#b8d8e8'], [1, '#dcecf0']]);
    // The far cliffs, the curtain of falls and the mist rising from the gorge.
    ctx.fillStyle = '#3e5a3a';
    ctx.beginPath(); ctx.moveTo(0, HORIZON - 160);
    for (let x = 0; x <= PANO_W; x += 64) ctx.lineTo(x, HORIZON - 170 - Math.sin(x / 210) * 18 - r() * 16);
    ctx.lineTo(PANO_W, HORIZON); ctx.lineTo(0, HORIZON); ctx.fill();
    // The falls: a broad horseshoe of white water, broken by a few green islands, streaked as it drops.
    const lip = x => HORIZON - 175 - Math.sin((x - 380) / 1320 * Math.PI) * 40;
    for (let x = 380; x < 1700; x += 4) {
        if ((x > 700 && x < 760) || (x > 1180 && x < 1230)) continue; // islands of forest between the falls
        const top = lip(x);
        const g = ctx.createLinearGradient(0, top, 0, HORIZON - 30);
        g.addColorStop(0, '#ffffff'); g.addColorStop(0.6, '#e6eef2'); g.addColorStop(1, '#f4f8fa');
        ctx.fillStyle = g; ctx.fillRect(x, top, 4, HORIZON - 30 - top);
    }
    for (let k = 0; k < 260; k++) {
        const x = 380 + r() * 1320, y = lip(x) + r() * 90;
        ctx.strokeStyle = `rgba(150, 175, 190, ${0.25 + r() * 0.3})`; ctx.lineWidth = 1 + r() * 2;
        ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + (r() - 0.5) * 3, y + 20 + r() * 50); ctx.stroke();
    }
    for (let x = 380; x < 1700; x += 18) blob(ctx, x, lip(x) - 4, 16, 8, '#3e6a34'); // the green lip above the drop
    for (let k = 0; k < 40; k++) blob(ctx, 350 + r() * 1400, HORIZON - 40 - r() * 60, 60 + r() * 80, 20 + r() * 20, 'rgba(255, 255, 255, 0.35)');
    // A rainbow in the spray.
    ctx.lineWidth = 7;
    ['#e05a5a', '#f0a050', '#f0e070', '#70c070', '#6090e0', '#9070c0'].forEach((c, k) => {
        ctx.strokeStyle = c; ctx.globalAlpha = 0.35;
        ctx.beginPath(); ctx.arc(1100, HORIZON + 40, 300 - k * 7, Math.PI * 1.08, Math.PI * 1.62); ctx.stroke();
    });
    ctx.globalAlpha = 1;
    // Rainforest in front: layered canopy and palms.
    for (let x = 0; x < PANO_W; x += 26) blob(ctx, x + r() * 20, HORIZON - 26 - r() * 24, 40 + r() * 30, 26 + r() * 16, r() < 0.5 ? '#2e5a2a' : '#3a6a30');
    for (const [x, s] of [[150, 1.1], [1850, 1], [1990, 0.8]]) {
        ctx.strokeStyle = '#3a2e22'; ctx.lineWidth = 9 * s;
        ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.quadraticCurveTo(x + 30 * s, HORIZON - 200 * s, x + 10 * s, HORIZON - 340 * s); ctx.stroke();
        for (let k = 0; k < 8; k++) {
            const a = -Math.PI + k * Math.PI / 7;
            ctx.strokeStyle = '#2a4a22'; ctx.lineWidth = 8 * s;
            ctx.beginPath(); ctx.moveTo(x + 10 * s, HORIZON - 340 * s);
            ctx.quadraticCurveTo(x + 10 * s + Math.cos(a) * 80 * s, HORIZON - 370 * s + Math.sin(a) * 30 * s, x + 10 * s + Math.cos(a) * 140 * s, HORIZON - 300 * s + Math.abs(Math.cos(a)) * 50 * s);
            ctx.stroke();
        }
    }
    // A toucan on a branch.
    ctx.strokeStyle = '#3a2e22'; ctx.lineWidth = 6; ctx.beginPath(); ctx.moveTo(1880, HORIZON - 230); ctx.lineTo(2030, HORIZON - 245); ctx.stroke();
    blob(ctx, 1950, HORIZON - 262, 16, 22, '#151515');
    blob(ctx, 1956, HORIZON - 270, 9, 9, '#f8f0d8');
    ctx.fillStyle = '#f08a20'; ctx.beginPath(); ctx.moveTo(1962, HORIZON - 276); ctx.quadraticCurveTo(2000, HORIZON - 280, 2008, HORIZON - 266); ctx.lineTo(1962, HORIZON - 266); ctx.fill();
    vgrad(ctx, HORIZON, PANO_H, [[0, '#8a7a5a'], [1, '#5a4a32']]);
}

/** Fanorona: Madagascar's avenue of baobabs at sunset, red earth and rice paddies. */
function paintBaobabs(ctx) {
    const r = rng(67);
    vgrad(ctx, 0, HORIZON, [[0, '#5a6fa8'], [0.5, '#e8936a'], [0.85, '#f7c27a'], [1, '#fbe0a8']]);
    glowDot(ctx, 1000, HORIZON - 60, 150, 'rgba(255, 210, 140, 0.9)');
    // Distant scrub and paddies.
    ctx.fillStyle = '#6b6a3a'; ctx.fillRect(0, HORIZON - 40, PANO_W, 40);
    for (let x = 0; x < PANO_W; x += 90) { ctx.fillStyle = 'rgba(200, 170, 120, 0.5)'; ctx.fillRect(x + r() * 20, HORIZON - 20 + r() * 10, 70, 4); }
    // The baobabs: fat bottle trunks with a little crown of stubby branches.
    for (const [x, s] of [[160, 1.2], [470, 0.9], [760, 1.05], [1280, 1], [1560, 1.25], [1880, 0.95]]) {
        const base = HORIZON - 30, h = 330 * s, w = 50 * s;
        ctx.fillStyle = '#5a3b30';
        ctx.beginPath(); ctx.moveTo(x - w, base);
        ctx.bezierCurveTo(x - w * 1.15, base - h * 0.5, x - w * 0.7, base - h * 0.9, x - w * 0.6, base - h);
        ctx.lineTo(x + w * 0.6, base - h);
        ctx.bezierCurveTo(x + w * 0.7, base - h * 0.9, x + w * 1.15, base - h * 0.5, x + w, base); ctx.fill();
        ctx.strokeStyle = '#4a2e26'; ctx.lineWidth = 8 * s; ctx.lineCap = 'round';
        for (let k = 0; k < 6; k++) {
            const bx = x + (k - 2.5) * 16 * s;
            ctx.beginPath(); ctx.moveTo(bx, base - h + 4); ctx.lineTo(bx + (k - 2.5) * 14 * s, base - h - 40 * s - r() * 20 * s); ctx.stroke();
        }
        for (let k = 0; k < 5; k++) blob(ctx, x + (k - 2) * 26 * s, base - h - 48 * s, 22 * s, 12 * s, '#3f5a2a');
    }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#b0593a'], [1, '#7a3a22']]);
}

/** Kōnane: a Hawaiian shore at sunset: a volcano on the skyline, palms and the surf on black rocks. */
function paintHawaii(ctx) {
    const r = rng(61);
    vgrad(ctx, 0, HORIZON, [[0, '#3a4f8f'], [0.45, '#d9708a'], [0.8, '#f8b56a'], [1, '#fde3a8']]);
    glowDot(ctx, 1150, HORIZON - 70, 160, 'rgba(255, 220, 150, 0.9)');
    // The volcano, with a wisp of smoke.
    ctx.fillStyle = '#4b3a4c';
    ctx.beginPath(); ctx.moveTo(300, HORIZON - 40); ctx.lineTo(620, HORIZON - 260); ctx.lineTo(700, HORIZON - 262); ctx.lineTo(1050, HORIZON - 40); ctx.fill();
    for (let k = 0; k < 8; k++) blob(ctx, 660 + k * 22, HORIZON - 290 - k * 24, 30 + k * 4, 16 + k * 2, `rgba(220, 200, 210, ${0.35 - k * 0.035})`);
    // The sea, catching the sun.
    vgrad(ctx, HORIZON - 40, HORIZON, [[0, '#6a6f9a'], [1, '#e8a878']]);
    for (let i = 0; i < 60; i++) { ctx.fillStyle = 'rgba(255, 230, 170, 0.5)'; ctx.fillRect(1080 + (r() - 0.5) * 240, HORIZON - 36 + r() * 34, 20 + r() * 30, 2); }
    // Palms against the sky.
    for (const [x, s] of [[120, 1.2], [1700, 1.1], [1930, 0.9]]) {
        ctx.strokeStyle = '#2a1e22'; ctx.lineWidth = 10 * s;
        ctx.beginPath(); ctx.moveTo(x, HORIZON); ctx.quadraticCurveTo(x - 40 * s, HORIZON - 200 * s, x + 20 * s, HORIZON - 360 * s); ctx.stroke();
        for (let k = 0; k < 7; k++) {
            const a = -Math.PI + k * Math.PI / 6;
            ctx.strokeStyle = '#2a1e22'; ctx.lineWidth = 8 * s;
            ctx.beginPath(); ctx.moveTo(x + 20 * s, HORIZON - 360 * s);
            ctx.quadraticCurveTo(x + 20 * s + Math.cos(a) * 80 * s, HORIZON - 390 * s + Math.sin(a) * 30 * s, x + 20 * s + Math.cos(a) * 130 * s, HORIZON - 320 * s + Math.abs(Math.cos(a)) * 50 * s);
            ctx.stroke();
        }
    }
    // Black lava rocks along the shore, with surf.
    for (let x = 0; x < PANO_W; x += 50) blob(ctx, x + r() * 30, HORIZON - 4, 40 + r() * 30, 14 + r() * 10, '#1c1718');
    for (let x = 0; x < PANO_W; x += 34) blob(ctx, x + r() * 20, HORIZON - 14, 16, 4, 'rgba(255, 250, 240, 0.7)');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d8b88a'], [1, '#a88a62']]);
}

/** Alquerque: an Andalusian courtyard: horseshoe arches over a zellige dado, orange trees and a fountain. */
function paintAndalusia(ctx) {
    const r = rng(53);
    vgrad(ctx, 0, HORIZON, [[0, '#3f86cf'], [0.8, '#a9d0ef'], [1, '#f2e6d2']]);
    // The arcade: a wall of horseshoe arches on slim columns.
    const top = HORIZON - 330, base = HORIZON - 20;
    ctx.fillStyle = '#efe2c8'; ctx.fillRect(0, top, PANO_W, base - top);
    ctx.fillStyle = '#c9a77a'; ctx.fillRect(0, top, PANO_W, 18);
    for (let x = 0; x < PANO_W; x += 150) {
        const cx = x + 75, archTop = top + 70, archR = 52;
        ctx.fillStyle = '#5a3a24';
        ctx.beginPath(); ctx.moveTo(cx - archR * 0.85, base - 70);
        ctx.lineTo(cx - archR * 0.85, archTop + archR);
        ctx.arc(cx, archTop + archR, archR, Math.PI * 0.82, Math.PI * 0.18, false);
        ctx.lineTo(cx + archR * 0.85, base - 70); ctx.fill();
        // Alternating red and white voussoirs round the arch.
        for (let a = 0; a < 10; a++) {
            const t0 = Math.PI * 0.82 + a * (Math.PI * 1.36) / 10;
            ctx.strokeStyle = a % 2 ? '#e9dcc0' : '#b5452e'; ctx.lineWidth = 12;
            ctx.beginPath(); ctx.arc(cx, archTop + archR, archR + 7, t0, t0 + (Math.PI * 1.36) / 10); ctx.stroke();
        }
        ctx.fillStyle = '#d9c7a4'; ctx.fillRect(x - 5, archTop + 30, 10, base - 70 - archTop - 30);
    }
    // A zellige dado along the wall's foot.
    const zc = ['#1f6f8b', '#2f7a4c', '#c2562f', '#e9e1cf', '#e0b43a'];
    for (let x = 0; x < PANO_W; x += 20) for (let y = base - 70; y < base; y += 20) { ctx.fillStyle = zc[Math.floor(r() * zc.length)]; ctx.fillRect(x + 1, y + 1, 18, 18); }
    // Orange trees in front, and a fountain.
    for (const x of [220, 640, 1380, 1820]) {
        ctx.fillStyle = '#5a3a20'; ctx.fillRect(x - 8, base - 120, 16, 120);
        for (let k = 0; k < 6; k++) blob(ctx, x + (r() - 0.5) * 110, base - 170 - r() * 60, 52, 42, k % 2 ? '#2f6a2c' : '#3f7d34');
        for (let k = 0; k < 12; k++) glowDot(ctx, x + (r() - 0.5) * 150, base - 150 - r() * 100, 7, '#f08a1c');
    }
    const fx = 1000;
    ctx.fillStyle = '#d6c6a8'; ctx.beginPath(); ctx.ellipse(fx, base, 150, 26, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#6fb1d6'; ctx.beginPath(); ctx.ellipse(fx, base - 4, 130, 18, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#d6c6a8'; ctx.fillRect(fx - 10, base - 90, 20, 86);
    ctx.strokeStyle = 'rgba(200, 230, 255, 0.8)'; ctx.lineWidth = 3;
    for (const dx of [-1, 1]) { ctx.beginPath(); ctx.moveTo(fx, base - 92); ctx.quadraticCurveTo(fx + dx * 40, base - 130, fx + dx * 70, base - 10); ctx.stroke(); }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d2b48e'], [1, '#9a7454']]);
}

/** Baloot: a majlis at dusk, with low cushions along the walls, lattice windows, a brass lantern and a coffee pot. */
function paintMajlis(ctx) {
    const r = rng(77);
    ctx.fillStyle = '#e8d6b4'; ctx.fillRect(0, 0, PANO_W, HORIZON);
    // A frieze of carved plaster under the ceiling.
    ctx.fillStyle = '#c9ab7c'; ctx.fillRect(0, 40, PANO_W, 26);
    for (let x = 0; x < PANO_W; x += 32) { ctx.fillStyle = '#a8864f'; ctx.beginPath(); ctx.moveTo(x, 66); ctx.lineTo(x + 16, 80); ctx.lineTo(x + 32, 66); ctx.fill(); }
    // Pointed-arch windows with lattice screens and the dusk beyond.
    for (const cx of [260, 780, 1300, 1820]) {
        const w = 190, top = 120, base = HORIZON - 150;
        ctx.save();
        ctx.beginPath(); ctx.moveTo(cx - w / 2, base); ctx.lineTo(cx - w / 2, top + 90);
        ctx.quadraticCurveTo(cx - w / 2, top, cx, top - 20); ctx.quadraticCurveTo(cx + w / 2, top, cx + w / 2, top + 90);
        ctx.lineTo(cx + w / 2, base); ctx.closePath(); ctx.clip();
        vgrad(ctx, top - 20, base, [[0, '#2b2a5e'], [0.55, '#c8664a'], [1, '#f0b060']], cx - w / 2, w);
        ctx.fillStyle = 'rgba(70, 40, 20, 0.85)';
        for (let x = cx - w / 2; x < cx + w / 2; x += 22) for (let y = top - 20; y < base; y += 22) {
            ctx.fillRect(x, y, 22, 5); ctx.fillRect(x, y, 5, 22);
        }
        ctx.restore();
        ctx.strokeStyle = '#8a5a2e'; ctx.lineWidth = 12;
        ctx.beginPath(); ctx.moveTo(cx - w / 2, base); ctx.lineTo(cx - w / 2, top + 90);
        ctx.quadraticCurveTo(cx - w / 2, top, cx, top - 20); ctx.quadraticCurveTo(cx + w / 2, top, cx + w / 2, top + 90);
        ctx.lineTo(cx + w / 2, base); ctx.stroke();
    }
    // Low cushions along the wall, woven in Sadu stripes.
    const seatTop = HORIZON - 140;
    ctx.fillStyle = '#8c1f1a'; ctx.fillRect(0, seatTop + 60, PANO_W, 80);
    for (let x = 0; x < PANO_W; x += 160) {
        ctx.fillStyle = '#a3261f'; ctx.beginPath(); ctx.roundRect(x + 8, seatTop, 144, 72, 16); ctx.fill();
        for (let k = 0; k < 3; k++) { ctx.fillStyle = k % 2 ? '#efe4cf' : '#1b1210'; ctx.fillRect(x + 8, seatTop + 20 + k * 12, 144, 6); }
    }
    // A brass lantern hanging in the middle, glowing.
    const lx = 1040;
    ctx.strokeStyle = '#6b4a1e'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(lx, 0); ctx.lineTo(lx, 150); ctx.stroke();
    glowDot(ctx, lx, 200, 190, 'rgba(255, 200, 110, 0.4)');
    ctx.fillStyle = '#c99a3a'; ctx.beginPath(); ctx.moveTo(lx - 34, 170); ctx.lineTo(lx + 34, 170); ctx.lineTo(lx + 24, 240); ctx.lineTo(lx - 24, 240); ctx.closePath(); ctx.fill();
    ctx.fillStyle = '#ffe6a6'; for (let k = -1; k <= 1; k++) ctx.fillRect(lx + k * 16 - 5, 180, 10, 48);
    ctx.fillStyle = '#c99a3a'; ctx.beginPath(); ctx.moveTo(lx - 14, 170); ctx.lineTo(lx, 145); ctx.lineTo(lx + 14, 170); ctx.fill();
    // A dallah (Arabic coffee pot) and small cups on a tray.
    const dx = 1560, dy = seatTop + 50;
    ctx.fillStyle = '#b8863a'; ctx.beginPath(); ctx.ellipse(dx, dy + 18, 90, 14, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#d8a94c';
    ctx.beginPath(); ctx.moveTo(dx - 26, dy + 12); ctx.quadraticCurveTo(dx - 34, dy - 30, dx - 12, dy - 44); ctx.lineTo(dx + 12, dy - 44);
    ctx.quadraticCurveTo(dx + 34, dy - 30, dx + 26, dy + 12); ctx.closePath(); ctx.fill();
    ctx.beginPath(); ctx.moveTo(dx - 10, dy - 44); ctx.lineTo(dx - 4, dy - 72); ctx.lineTo(dx + 4, dy - 72); ctx.lineTo(dx + 10, dy - 44); ctx.fill();
    ctx.strokeStyle = '#d8a94c'; ctx.lineWidth = 6; ctx.beginPath(); ctx.moveTo(dx - 24, dy - 20); ctx.quadraticCurveTo(dx - 60, dy - 50, dx - 70, dy - 64); ctx.stroke();
    for (const k of [40, 62]) { ctx.fillStyle = '#f2ead8'; ctx.fillRect(dx + k, dy + 4, 14, 12); }
    for (let k = 0; k < 40; k++) { ctx.fillStyle = 'rgba(120, 80, 40, 0.06)'; ctx.fillRect(r() * PANO_W, r() * (HORIZON - 160), 3, 3); }
    vgrad(ctx, HORIZON, PANO_H, [[0, '#7a2a1e'], [1, '#3a140e']]);
}

/** Hare and Hounds: an autumn meadow at the edge of a wood, hedgerows and a château on the hill. */
function paintAutumnWood(ctx) {
    const r = rng(41);
    vgrad(ctx, 0, HORIZON, [[0, '#7fa8d4'], [0.7, '#d9e2e6'], [1, '#f1e2c6']]);
    // Rolling hills, the château on the far one.
    ctx.fillStyle = '#9aa86a';
    ctx.beginPath(); ctx.moveTo(0, HORIZON);
    for (let x = 0; x <= PANO_W; x += 40) ctx.lineTo(x, HORIZON - 120 - Math.sin(x / 260) * 50 - Math.sin(x / 90) * 10);
    ctx.lineTo(PANO_W, HORIZON); ctx.fill();
    const cx = 1300, cy = HORIZON - 175;
    ctx.fillStyle = '#e8dcc4'; ctx.fillRect(cx - 70, cy - 50, 140, 50);
    ctx.fillStyle = '#5a6a80';
    for (const tx of [cx - 70, cx + 50]) {
        ctx.fillStyle = '#e8dcc4'; ctx.fillRect(tx, cy - 80, 20, 80);
        ctx.fillStyle = '#5a6a80'; ctx.beginPath(); ctx.moveTo(tx - 4, cy - 80); ctx.lineTo(tx + 10, cy - 110); ctx.lineTo(tx + 24, cy - 80); ctx.fill();
    }
    ctx.beginPath(); ctx.moveTo(cx - 74, cy - 50); ctx.lineTo(cx, cy - 78); ctx.lineTo(cx + 74, cy - 50); ctx.fill();
    // The wood: autumn trees in russet, gold and the last greens.
    const leaves = ['#b5542a', '#d08a2c', '#e0b43a', '#8a3a1e', '#6f7a30'];
    for (let i = 0; i < 70; i++) {
        const x = r() * PANO_W, s = 0.6 + r() * 0.8, y = HORIZON - 30 - r() * 40;
        if (Math.abs(x - cx) < 140 && r() < 0.8) continue;
        ctx.fillStyle = '#4a3020'; ctx.fillRect(x - 4 * s, y - 60 * s, 8 * s, 60 * s);
        for (let k = 0; k < 4; k++) blob(ctx, x + (r() - 0.5) * 60 * s, y - 80 * s - r() * 50 * s, 40 * s, 32 * s, leaves[Math.floor(r() * leaves.length)]);
    }
    // A hedgerow along the meadow's edge.
    for (let x = 0; x < PANO_W; x += 26) blob(ctx, x, HORIZON - 12, 22, 16, r() < 0.5 ? '#5a6a2a' : '#7a5a24');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#8a9446'], [1, '#4f5a24']]);
}

/** Aadu Puli Aattam: a South Indian temple courtyard: a tiered gopuram tower, a pillared hall and coconut palms. */
function paintGopuram(ctx) {
    const r = rng(23);
    vgrad(ctx, 0, HORIZON, [[0, '#4f9be0'], [0.7, '#b8dcf5'], [1, '#f4ead8']]);
    // Coconut palms behind the wall.
    for (const [x, s] of [[150, 1.1], [420, 0.9], [1500, 1], [1760, 1.2], [1980, 0.85]]) {
        ctx.strokeStyle = '#6b5236'; ctx.lineWidth = 10 * s;
        ctx.beginPath(); ctx.moveTo(x, HORIZON - 40); ctx.quadraticCurveTo(x + 30 * s, HORIZON - 200 * s, x + 10 * s, HORIZON - 330 * s); ctx.stroke();
        for (let k = 0; k < 7; k++) {
            const a = -Math.PI + k * Math.PI / 6;
            ctx.strokeStyle = '#2f7a35'; ctx.lineWidth = 9 * s;
            ctx.beginPath(); ctx.moveTo(x + 10 * s, HORIZON - 330 * s);
            ctx.quadraticCurveTo(x + 10 * s + Math.cos(a) * 70 * s, HORIZON - 360 * s + Math.sin(a) * 30 * s, x + 10 * s + Math.cos(a) * 120 * s, HORIZON - 300 * s + Math.abs(Math.cos(a)) * 40 * s);
            ctx.stroke();
        }
    }
    // The gopuram: a tapering stack of carved tiers with a barrel-vaulted top.
    const gx = 1000, base = HORIZON - 70;
    for (let k = 0; k < 8; k++) {
        const w = 360 - k * 34, h = 52, y = base - k * h;
        ctx.fillStyle = k % 2 ? '#d9b98a' : '#cfa974';
        ctx.fillRect(gx - w / 2, y - h, w, h);
        ctx.fillStyle = 'rgba(120, 80, 40, 0.55)';
        for (let x = gx - w / 2 + 12; x < gx + w / 2 - 10; x += 24) ctx.fillRect(x, y - h + 10, 10, h - 20);
        ctx.fillStyle = '#b8895a'; ctx.fillRect(gx - w / 2 - 6, y - 6, w + 12, 6);
    }
    const topY = base - 8 * 52;
    ctx.fillStyle = '#c4935e'; ctx.beginPath(); ctx.ellipse(gx, topY, 80, 34, 0, Math.PI, 0); ctx.fill();
    ctx.fillStyle = '#e8b931';
    for (const dx of [-50, -25, 0, 25, 50]) { ctx.beginPath(); ctx.moveTo(gx + dx, topY - 30); ctx.lineTo(gx + dx - 6, topY - 12); ctx.lineTo(gx + dx + 6, topY - 12); ctx.fill(); }
    ctx.fillStyle = '#3a2a1a'; ctx.fillRect(gx - 40, base - 80, 80, 80);
    // A pillared hall along the courtyard.
    ctx.fillStyle = '#e4d2b4'; ctx.fillRect(0, HORIZON - 90, PANO_W, 20);
    for (let x = 20; x < PANO_W; x += 90) {
        if (Math.abs(x - gx) < 200) continue;
        ctx.fillStyle = '#d6c09c'; ctx.fillRect(x, HORIZON - 70, 26, 70);
        ctx.fillStyle = '#bfa47c'; ctx.fillRect(x - 4, HORIZON - 74, 34, 8);
    }
    for (let i = 0; i < 30; i++) blob(ctx, r() * PANO_W, HORIZON - 4, 6, 3, '#e66f8a');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#cdbb9e'], [1, '#8f7c62']]);
}

function paintTerrace(ctx) {
    const r = rng(89);
    vgrad(ctx, 0, HORIZON, [[0, '#4f9ed8'], [0.75, '#a9d4ef'], [1, '#e2f1f8']]);
    for (let i = 0; i < 14; i++) blob(ctx, r() * PANO_W, 80 + r() * 160, 90 + r() * 120, 18 + r() * 14, 'rgba(255,255,255,0.5)');
    // Sea and a distant island
    vgrad(ctx, HORIZON - 150, HORIZON - 70, [[0, '#2f7fbf'], [1, '#3d93cf']]);
    blob(ctx, 1450, HORIZON - 150, 260, 40, '#8aa37a');
    // Whitewashed wall with blue doors and a bougainvillea
    ctx.fillStyle = '#f4f1ea'; ctx.fillRect(0, HORIZON - 70, PANO_W, 70);
    ctx.fillStyle = '#e8e3d8'; ctx.fillRect(0, HORIZON - 74, PANO_W, 6);
    for (let x = 200; x < PANO_W; x += 520) {
        ctx.fillStyle = '#1f5fa6'; ctx.fillRect(x, HORIZON - 64, 70, 64);
        ctx.beginPath(); ctx.arc(x + 35, HORIZON - 64, 35, Math.PI, 0); ctx.fill();
    }
    for (let i = 0; i < 160; i++) blob(ctx, 520 + r() * 340, HORIZON - 80 - r() * 120, 10, 8, r() > 0.3 ? '#d6337f' : '#3f7a3a');
    vgrad(ctx, HORIZON, PANO_H, [[0, '#d9c7a8'], [1, '#a68c66']]);
}

// ── Floor painters (tiled) ───────────────────────────────────────────

const FLOORS = {
    ocean: (ctx, s) => {
        drawNoise(ctx, s, '#1d4f73', '#0b2a42', 3, 6000, 0.35);
        const r = rng(5);
        for (let i = 0; i < 160; i++) {
            const x = r() * s, y = r() * s, l = 12 + r() * 30;
            ctx.strokeStyle = `rgba(200, 235, 255, ${0.08 + r() * 0.2})`;
            ctx.lineWidth = 1.5;
            ctx.beginPath(); ctx.moveTo(x, y); ctx.quadraticCurveTo(x + l / 2, y - 4, x + l, y); ctx.stroke();
        }
    },
    darkWood: (ctx, s) => drawWoodGrain(ctx, s, '#4a2a17', '#24130a', 101, 140),
    parlourCloth: (ctx, s) => {
        const n = 8, c = s / n;
        for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
            ctx.fillStyle = (x + y) % 2 ? '#a3262e' : '#efe3d0';
            ctx.fillRect(x * c, y * c, c, c);
        }
        ctx.fillStyle = 'rgba(163, 38, 46, 0.35)';
        for (let i = 0; i < n; i++) { ctx.fillRect(i * c + c * 0.4, 0, c * 0.2, s); ctx.fillRect(0, i * c + c * 0.4, s, c * 0.2); }
    },
    flagstone: (ctx, s) => {
        drawNoise(ctx, s, '#6b665e', '#2e2b27', 9, 9000, 0.3);
        ctx.strokeStyle = 'rgba(30, 28, 25, 0.8)'; ctx.lineWidth = 4;
        const r = rng(9);
        for (let y = 0; y < s; y += s / 4) {
            ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(s, y); ctx.stroke();
            for (let x = (y / (s / 4)) % 2 ? 0 : s / 6; x < s; x += s / 3 + r() * 20) { ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x, y + s / 4); ctx.stroke(); }
        }
    },
    shag: (ctx, s) => {
        drawNoise(ctx, s, '#c2571a', '#6e2a06', 13, 14000, 0.45);
        const r = rng(15);
        for (let i = 0; i < 30; i++) blob(ctx, r() * s, r() * s, 16 + r() * 22, 16 + r() * 22, ['#f7d046', '#e84393', '#f39c12'][i % 3] + '55');
    },
    felt: (ctx, s) => drawNoise(ctx, s, '#123d28', '#05160e', 17, 9000, 0.35),
    tatami: (ctx, s) => {
        drawNoise(ctx, s, '#c8bd7c', '#8d8248', 19, 9000, 0.3);
        ctx.strokeStyle = 'rgba(110, 100, 50, 0.35)'; ctx.lineWidth = 1;
        for (let y = 0; y < s; y += 4) { ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(s, y); ctx.stroke(); }
        ctx.fillStyle = '#2c3b2a';
        ctx.fillRect(0, 0, s, 14); ctx.fillRect(0, s / 2 - 7, s, 14); ctx.fillRect(s / 2 - 7, 0, 14, s);
    },
    planks: (ctx, s) => {
        drawWoodGrain(ctx, s, '#d6b384', '#a27a4d', 21, 100);
        ctx.fillStyle = 'rgba(90, 60, 30, 0.6)';
        for (let y = 0; y < s; y += s / 6) ctx.fillRect(0, y, s, 3);
    },
    neonGrid: (ctx, s) => {
        ctx.fillStyle = '#0a0418'; ctx.fillRect(0, 0, s, s);
        ctx.strokeStyle = '#ff4fd8'; ctx.lineWidth = 14;
        ctx.shadowColor = '#ff4fd8'; ctx.shadowBlur = 24;
        ctx.strokeRect(7, 7, s - 14, s - 14);
        ctx.shadowBlur = 0;
    },
    rakedSand: (ctx, s) => {
        drawNoise(ctx, s, '#ddd6c4', '#9c9480', 79, 12000, 0.25);
        ctx.strokeStyle = 'rgba(120, 110, 90, 0.35)'; ctx.lineWidth = 3;
        for (let y = 8; y < s; y += 16) {
            ctx.beginPath();
            for (let x = 0; x <= s; x += 8) { const yy = y + Math.sin(x / 40) * 3; if (x === 0) ctx.moveTo(x, yy); else ctx.lineTo(x, yy); }
            ctx.stroke();
        }
    },
    sweptEarth: (ctx, s) => {
        // A bare yard, swept with a palm broom: fans of faint strokes, a few leaves and small stones.
        drawNoise(ctx, s, '#cf935c', '#94603a', 131, 16000, 0.22);
        const r = rng(133);
        for (let i = 0; i < 26; i++) {
            const x = r() * s, y = r() * s, a = r() * Math.PI;
            ctx.lineWidth = 1.5;
            for (let k = 0; k < 9; k++) {
                ctx.strokeStyle = k % 2 ? 'rgba(110, 62, 30, 0.16)' : 'rgba(255, 226, 180, 0.16)';
                ctx.beginPath(); ctx.arc(x, y, 60 + k * 5, a, a + 1.1); ctx.stroke();
            }
        }
        for (let i = 0; i < 34; i++) blob(ctx, r() * s, r() * s, 2 + r() * 3, 1.5 + r() * 2, r() < 0.5 ? '#7a4a2a' : '#e9c396');
        for (let i = 0; i < 9; i++) blob(ctx, r() * s, r() * s, 7, 3, r() < 0.5 ? '#6d6a2c' : '#8f5a26');
    },
    grass: (ctx, s) => {
        drawNoise(ctx, s, '#5aa84c', '#2f6e2a', 87, 12000, 0.3);
        const r = rng(89);
        ctx.lineWidth = 2;
        for (let i = 0; i < 1600; i++) {
            const x = r() * s, y = r() * s, h = 5 + r() * 9;
            ctx.strokeStyle = r() < 0.5 ? 'rgba(130, 200, 100, 0.55)' : 'rgba(40, 100, 35, 0.55)';
            ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + (r() - 0.5) * 4, y - h); ctx.stroke();
        }
        for (let i = 0; i < 40; i++) blob(ctx, r() * s, r() * s, 3, 3, ['#ffffff', '#ffd93d', '#ff8fab'][i % 3]);
    },
    rug: (ctx, s) => {
        // A patterned rug: red ground, a cream border and diamonds.
        drawNoise(ctx, s, '#9c3b2c', '#5e1c13', 97, 9000, 0.3);
        ctx.strokeStyle = 'rgba(240, 220, 180, 0.7)'; ctx.lineWidth = 10; ctx.strokeRect(24, 24, s - 48, s - 48);
        ctx.lineWidth = 4; ctx.strokeRect(44, 44, s - 88, s - 88);
        ctx.fillStyle = 'rgba(230, 180, 90, 0.45)';
        for (let y = 128; y < s - 64; y += 128) for (let x = 128; x < s - 64; x += 128) {
            ctx.beginPath(); ctx.moveTo(x, y - 34); ctx.lineTo(x + 34, y); ctx.lineTo(x, y + 34); ctx.lineTo(x - 34, y); ctx.closePath(); ctx.fill();
        }
    },
    mudbrick: (ctx, s) => {
        // Sun-dried bricks laid in a herringbone-free running bond, dusty and worn.
        drawNoise(ctx, s, '#b98a5e', '#7a5233', 41, 9000, 0.3);
        const r = rng(41), bw = s / 4, bh = s / 8;
        ctx.strokeStyle = 'rgba(70, 40, 20, 0.55)'; ctx.lineWidth = 5;
        for (let y = 0; y < s; y += bh) {
            ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(s, y); ctx.stroke();
            for (let x = (y / bh) % 2 ? bw / 2 : 0; x < s; x += bw) { ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x, y + bh); ctx.stroke(); }
        }
        for (let i = 0; i < 40; i++) blob(ctx, r() * s, r() * s, 20 + r() * 40, 8 + r() * 14, 'rgba(230, 200, 160, 0.12)');
    },
    sandstone: (ctx, s) => {
        // Large red sandstone flags with a pale inlaid border
        drawNoise(ctx, s, '#b8653f', '#7c3a22', 101, 12000, 0.3);
        ctx.strokeStyle = 'rgba(245, 215, 170, 0.75)'; ctx.lineWidth = 6;
        for (let k = 0; k <= 2; k++) { ctx.beginPath(); ctx.moveTo(0, k * s / 2); ctx.lineTo(s, k * s / 2); ctx.moveTo(k * s / 2, 0); ctx.lineTo(k * s / 2, s); ctx.stroke(); }
        ctx.fillStyle = 'rgba(245, 215, 170, 0.45)';
        for (const [x, y] of [[s / 4, s / 4], [3 * s / 4, s / 4], [s / 4, 3 * s / 4], [3 * s / 4, 3 * s / 4]]) {
            ctx.beginPath(); ctx.moveTo(x, y - 26); ctx.lineTo(x + 26, y); ctx.lineTo(x, y + 26); ctx.lineTo(x - 26, y); ctx.closePath(); ctx.fill();
        }
    },
    wovenMat: (ctx, s) => {
        // Woven straw with dyed bands
        const strip = s / 16;
        for (let i = 0; i < 16; i++) {
            for (let j = 0; j < 16; j++) {
                const over = (i + j) % 2 === 0;
                ctx.fillStyle = over ? '#d9b56c' : '#c79f55';
                ctx.fillRect(i * strip, j * strip, strip, strip);
                ctx.strokeStyle = 'rgba(90, 60, 20, 0.35)'; ctx.lineWidth = 1;
                for (let k = 1; k < 4; k++) {
                    ctx.beginPath();
                    if (over) { ctx.moveTo(i * strip, j * strip + k * strip / 4); ctx.lineTo((i + 1) * strip, j * strip + k * strip / 4); }
                    else { ctx.moveTo(i * strip + k * strip / 4, j * strip); ctx.lineTo(i * strip + k * strip / 4, (j + 1) * strip); }
                    ctx.stroke();
                }
            }
        }
        for (const [y, c] of [[s * 0.2, '#9e2b25'], [s * 0.26, '#1f1a17'], [s * 0.7, '#9e2b25'], [s * 0.76, '#1f1a17']]) {
            ctx.fillStyle = c; ctx.globalAlpha = 0.75; ctx.fillRect(0, y, s, strip * 0.8); ctx.globalAlpha = 1;
        }
    },
    labTile: (ctx, s) => {
        const t = s / 4;
        for (let r = 0; r < 4; r++) for (let c = 0; c < 4; c++) {
            ctx.fillStyle = (r + c) % 2 ? '#c9d2d6' : '#e8eeef';
            ctx.fillRect(c * t, r * t, t, t);
        }
        drawNoise(ctx, s, 'rgba(0,0,0,0)', '#40505a', 1203, 3000, 0.12);
    },
    diamondPlate: (ctx, s) => {
        drawNoise(ctx, s, '#2a3138', '#0c0f12', 25, 6000, 0.3);
        ctx.fillStyle = 'rgba(150, 165, 180, 0.25)';
        for (let y = 0; y < s; y += 32) for (let x = (y / 32) % 2 ? 16 : 0; x < s; x += 32) {
            ctx.save(); ctx.translate(x + 8, y + 8); ctx.rotate((((x + y) / 32) % 2 ? 1 : -1) * Math.PI / 4);
            ctx.fillRect(-9, -2.5, 18, 5); ctx.restore();
        }
    },
};

// ── Per-game environments ─────────────────────────────────────────────
// horizon: where the wall/sky meets the floor (fraction of image height)
// nearTiles: how many floor tiles span the bottom edge (bigger = finer pattern)
// panoX: horizontal start of the panorama crop

const ENVIRONMENTS = {
    Battleship: { pano: paintNaval, floor: 'ocean', nearTiles: 3, horizon: 0.4, panoX: 300, fog: '#b6cddd', sun: '#fff1d8', hemi: '#cfe3ff', ground: '#25425c', extras: 'naval' },
    Chess: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    Morabaraba: { pano: paintBaobabs, floor: 'grass', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#e8c890', sun: '#fff0c8', hemi: '#ffeed0', ground: '#8a6a3a' },
    Shatranj: { pano: paintTerrace, floor: 'flagstone', nearTiles: 1.6, horizon: 0.42, panoX: 200, fog: '#e3edf2', sun: '#fff6e6', hemi: '#eef6fb', ground: '#a68c66' },
    Makruk: { pano: paintWat, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 400, fog: '#f4d6a8', sun: '#fff0d4', hemi: '#fff2e0', ground: '#8a6440' },
    Senterej: { pano: paintBaobabs, floor: 'mudbrick', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#e8a870', sun: '#ffd9a0', hemi: '#ffe4c4', ground: '#8a4a28' },
    Shatar: { pano: paintSteppe, floor: 'wovenMat', nearTiles: 1.6, horizon: 0.44, panoX: 300, fog: '#dfe9ee', sun: '#fff4de', hemi: '#eef3f8', ground: '#5d7a3a' },
    Sittuyin: { pano: paintWat, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 400, fog: '#f4d6a8', sun: '#fff0d4', hemi: '#fff2e0', ground: '#8a6440' },
    Shax: { pano: paintBaobabs, floor: 'grass', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#e8c890', sun: '#fff0c8', hemi: '#ffeed0', ground: '#8a6a3a' },
    Dara: { pano: paintSahel, floor: 'mudbrick', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#f0d8b0', sun: '#fff2d8', hemi: '#fff4e0', ground: '#c8a06a' },
    Kharbga: { pano: paintJerid, floor: 'mudbrick', nearTiles: 1.4, horizon: 0.44, panoX: 700, fog: '#f2dcb4', sun: '#fff0d0', hemi: '#eef2f6', ground: '#c89a5c' },
    Zamma: { pano: paintSahel, floor: 'mudbrick', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#f0d8b0', sun: '#fff2d8', hemi: '#fff4e0', ground: '#c8a06a' },
    Sueca: { pano: paintHavana, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 600, fog: '#e8c8a0', sun: '#ffe8c8', hemi: '#fff0dc', ground: '#8a6a4a' },
    Botifarra: { pano: paintPyrenees, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 760, fog: '#a89a84', sun: '#fff0d4', hemi: '#eef4fa', ground: '#85775f' },
    Kwin: { pano: paintHighlands, floor: 'grass', nearTiles: 1.6, horizon: 0.44, panoX: 760, fog: '#7fa56c', sun: '#fff4dc', hemi: '#eef6f6', ground: '#4f7f45' },
    Konter: { pano: paintLuxembourg, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#d8ccb0', sun: '#fff0d4', hemi: '#eef4fa', ground: '#8a7656' },
    Tarneeb: { pano: paintMajlis, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#3a2a1c', sun: '#ffd9a0', hemi: '#ffe6c4', ground: '#4a2a18' },
    Briscola: { pano: paintKaffeehaus, floor: 'darkWood', nearTiles: 1.4, horizon: 0.44, panoX: 700, fog: '#3a2a1c', sun: '#ffe0b0', hemi: '#ffecd0', ground: '#2e1c10' },
    Zole: { pano: paintLonghall, floor: 'darkWood', nearTiles: 1.2, horizon: 0.42, panoX: 300, fog: '#1c1008', sun: '#ffc98f', hemi: '#ffd9b0', ground: '#1c1008', extras: 'fire' },
    Skat: { pano: paintTavern, floor: 'darkWood', nearTiles: 1.2, horizon: 0.42, panoX: 520, fog: '#2a1a10', sun: '#ffd7a0', hemi: '#ffe2c0', ground: '#2a1a10', extras: 'fire' },
    Marias: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    Jass: { pano: paintLonghall, floor: 'darkWood', nearTiles: 1.2, horizon: 0.42, panoX: 300, fog: '#1c1008', sun: '#ffc98f', hemi: '#ffd9b0', ground: '#1c1008', extras: 'fire' },
    FiveHundred: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    Tarok: { pano: paintTavern, floor: 'darkWood', nearTiles: 1.2, horizon: 0.42, panoX: 520, fog: '#2a1a10', sun: '#ffd7a0', hemi: '#ffe2c0', ground: '#2a1a10', extras: 'fire' },
    Mus: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    Truco: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    Scopa: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    Chkobba: { pano: paintMajlis, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#3a2a1c', sun: '#ffd9a0', hemi: '#ffe6c4', ground: '#4a2a18' },
    Casino: { pano: paintHawaii, floor: 'rakedSand', nearTiles: 1.6, horizon: 0.44, panoX: 200, fog: '#f6d6b4', sun: '#fff0d4', hemi: '#ffeede', ground: '#c8a878' },
    TrenteEtQuarante: { pano: paintMonaco, floor: 'rug', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#3a3350', sun: '#ffe2b4', hemi: '#ffeacc', ground: '#4a2420' },
    PiDeng: { pano: paintMekong, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 420, fog: '#f0c49a', sun: '#ffe6c0', hemi: '#ffe8d0', ground: '#7a5638' },
    Durak: { pano: paintLonghall, floor: 'darkWood', nearTiles: 1.2, horizon: 0.42, panoX: 300, fog: '#1c1008', sun: '#ffc98f', hemi: '#ffd9b0', ground: '#1c1008', extras: 'fire' },
    Zsir: { pano: paintTavern, floor: 'darkWood', nearTiles: 1.2, horizon: 0.42, panoX: 520, fog: '#2a1a10', sun: '#ffd7a0', hemi: '#ffe2c0', ground: '#2a1a10', extras: 'fire' },
    Murlan: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    TienLen: { pano: paintPavilionPark, floor: 'flagstone', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#dfe6df', sun: '#fff6e6', hemi: '#eef4ee', ground: '#6f6a5c', extras: 'petals' },
    DouDizhu: { pano: paintPavilionPark, floor: 'flagstone', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#dfe6df', sun: '#fff6e6', hemi: '#eef4ee', ground: '#6f6a5c', extras: 'petals' },
    YutNori: { pano: paintHanokCourtyard, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 340, fog: '#e4e9ea', sun: '#fff7ea', hemi: '#f0f4f6', ground: '#9c8f74' },
    Sho: { pano: paintSteppe, floor: 'wovenMat', nearTiles: 1.6, horizon: 0.44, panoX: 300, fog: '#dfe9ee', sun: '#fff4de', hemi: '#eef3f8', ground: '#5d7a3a' },
    Tab: { pano: paintNileTemple, floor: 'sandstone', nearTiles: 1.5, horizon: 0.44, panoX: 900, fog: '#f1e2bf', sun: '#fff4d8', hemi: '#fff2dc', ground: '#9c7f52' },
    Okey: { pano: paintMajlis, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#3a2a1c', sun: '#ffd9a0', hemi: '#ffe6c4', ground: '#4a2a18' },
    Okey101: { pano: paintMajlis, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#3a2a1c', sun: '#ffd9a0', hemi: '#ffe6c4', ground: '#4a2a18' },
    Remi: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    RemiEtalat: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    Chamgonu: { pano: paintHanokCourtyard, floor: 'tatami', nearTiles: 1.3, horizon: 0.44, panoX: 500, fog: '#d8c8a8', sun: '#fff2dc', hemi: '#fff4e4', ground: '#7a6a4a' },
    Sprouts: { pano: paintBookshelfDen, floor: 'darkWood', nearTiles: 1.4, horizon: 0.44, panoX: 350, fog: '#3a2a1e', sun: '#ffeccc', hemi: '#f6ead8', ground: '#2a1a10' },
    Fourfold: { pano: paintLounge, floor: 'darkWood', nearTiles: 1.4, horizon: 0.44, panoX: 400, fog: '#3a2a20', sun: '#ffe8c8', hemi: '#f4e6d8', ground: '#2a1a10' },
    Hedgerow: { pano: paintMeadow, floor: 'grass', nearTiles: 1.6, horizon: 0.44, panoX: 600, fog: '#7cba66', sun: '#fffaf0', hemi: '#eef8ff', ground: '#3f8a37', extras: 'petals' },
    Focus: { pano: paintSixtiesDen, floor: 'shag', nearTiles: 1.4, horizon: 0.44, panoX: 700, fog: '#c9a77a', sun: '#fff0d8', hemi: '#ffeedd', ground: '#7a5a3a' },
    Nim: { pano: paintRegencyClub, floor: 'rug', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#3a2a20', sun: '#ffe2b0', hemi: '#f4e0c8', ground: '#2a1a10' },
    ShutTheBox: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    Minesweeper: { pano: paintTerminalRoom, floor: 'flagstone', nearTiles: 1.4, horizon: 0.42, panoX: 300, fog: '#c8c0a8', sun: '#fff4e0', hemi: '#f0ead8', ground: '#5a564a' },
    Nonogram: { pano: paintTeaRoom, floor: 'tatami', nearTiles: 1.2, horizon: 0.44, panoX: 400, fog: '#b9ad87', sun: '#fff6e6', hemi: '#fff7ea', ground: '#6b5d3a' },
    Concentration: { pano: paintFamilyDen, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 260, fog: '#e9d6b4', sun: '#fff1d6', hemi: '#fff3e0', ground: '#6e2a1f' },
    Shires: { pano: paintFamilyDen, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 380, fog: '#e9d6b4', sun: '#fff1d6', hemi: '#fff3e0', ground: '#4a3020' },
    LetterMaze: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 140, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    Goofspiel: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 420, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    LiarsDice: { pano: paintTavern, floor: 'darkWood', nearTiles: 1.2, horizon: 0.42, panoX: 520, fog: '#2a1a10', sun: '#ffd7a0', hemi: '#ffe2c0', ground: '#2a1a10', extras: 'fire' },
    KnowYourOnions: { pano: paintQuizStudio, floor: 'darkWood', nearTiles: 1.3, horizon: 0.42, panoX: 0, fog: '#2a1020', sun: '#fff0d8', hemi: '#f4dcec', ground: '#2a1424' },
    SwingsAndRoundabouts: { pano: paintMeadow, floor: 'grass', nearTiles: 1.6, horizon: 0.44, panoX: 420, fog: '#7cba66', sun: '#fffaf0', hemi: '#eef8ff', ground: '#3f8a37' },
    SixFeathers: { pano: paintAutumnWood, floor: 'grass', nearTiles: 1.6, horizon: 0.44, panoX: 200, fog: '#d8c79a', sun: '#fff0d0', hemi: '#f6f0dc', ground: '#4a6a34' },
    TurnToStone: { pano: paintGorgonTemple, floor: 'flagstone', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#2a2438', sun: '#ffe3bc', hemi: '#c9cdf0', ground: '#3a3346', extras: 'fireflies' },
    Timberstack: { pano: paintCountryPub, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 800, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    Farkle: { pano: paintCountryPub, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 200, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    Yacht: { pano: paintDeck, floor: 'planks', nearTiles: 1.5, horizon: 0.46, panoX: 600, fog: '#a8c8dc', sun: '#fff6e0', hemi: '#e6f2fa', ground: '#6a4a2a' },
    Highstead: { pano: paintAndalusia, floor: 'sandstone', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#f0dcc0', sun: '#fff0d0', hemi: '#fff4e4', ground: '#a0785a', extras: 'petals' },
    Cornerstones: { pano: paintLounge, floor: 'darkWood', nearTiles: 1.4, horizon: 0.44, panoX: 400, fog: '#3a2a20', sun: '#ffe8c8', hemi: '#f4e6d8', ground: '#2a1a10' },
    UnderTheLog: { pano: paintMeadow, floor: 'grass', nearTiles: 1.6, horizon: 0.44, panoX: 600, fog: '#7cba66', sun: '#fffaf0', hemi: '#eef8ff', ground: '#3f8a37', extras: 'petals' },
    Dameo: { pano: paintParlour, floor: 'parlourCloth', nearTiles: 1.2, horizon: 0.42, panoX: 0, fog: '#3a1f18', sun: '#ffd9a8', hemi: '#ffe3c4', ground: '#3a2016', extras: 'fire' },
    Tumbleweed: { pano: paintMesa, floor: 'sandstone', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#ecd8c0', sun: '#fff2dc', hemi: '#f2ece4', ground: '#9a6a44' },
    Arimaa: { pano: paintSavanna, floor: 'wovenMat', nearTiles: 1.6, horizon: 0.42, panoX: 160, fog: '#c47a45', sun: '#ffd9a8', hemi: '#ffe1c4', ground: '#5a2a18' },
    Homeworlds: { pano: paintSynthwave, floor: 'neonGrid', nearTiles: 3.5, horizon: 0.42, panoX: 180, fog: '#3b0a5c', sun: '#ffd1f2', hemi: '#c9b6ff', ground: '#1a0533' },
    Motley: { pano: paintFamilyDen, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 260, fog: '#e9d6b4', sun: '#fff1d6', hemi: '#fff3e0', ground: '#6e2a1f' },
    Smallholding: { pano: paintPolder, floor: 'grass', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#88b264', sun: '#fff6e0', hemi: '#eef4fa', ground: '#4f8a3a' },
    Tilewright: { pano: paintAndalusia, floor: 'sandstone', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#f0dcc0', sun: '#fff0d0', hemi: '#fff4e4', ground: '#a0785a', extras: 'petals' },
    TileRummy: { pano: paintFamilyDen, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 260, fog: '#e9d6b4', sun: '#fff1d6', hemi: '#fff3e0', ground: '#6e2a1f' },
    Wordweave: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 140, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    Whispers: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    SneezingDragons: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    Picnic: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    Lapidary: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    LastMarble: { pano: paintSixtiesDen, floor: 'shag', nearTiles: 1.4, horizon: 0.44, panoX: 700, fog: '#c9a77a', sun: '#fff0d8', hemi: '#ffeedd', ground: '#7a5a3a' },
    FaceFacts: { pano: paintFamilyDen, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 260, fog: '#e9d6b4', sun: '#fff1d6', hemi: '#fff3e0', ground: '#6e2a1f' },
    Clatter: { pano: paintFamilyDen, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 520, fog: '#e9d6b4', sun: '#fff1d6', hemi: '#fff3e0', ground: '#6e2a1f' },
    MindTheTeeth: { pano: paintDeck, floor: 'planks', nearTiles: 1.5, horizon: 0.46, panoX: 200, fog: '#a8c8dc', sun: '#fff6e0', hemi: '#e6f2fa', ground: '#6a4a2a' },
    GrumpyDonkey: { pano: paintPierArcade, floor: 'rakedSand', nearTiles: 1.6, horizon: 0.44, panoX: 200, fog: '#cfe4ef', sun: '#fff4dc', hemi: '#eef6fb', ground: '#d8bd84' },
    EchoCave: { pano: paintCavern, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#2c303c', sun: '#dfe6ff', hemi: '#c3cce4', ground: '#26262c' },
    PennyDrops: { pano: paintPierArcade, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 450, fog: '#cfe4ef', sun: '#fff4dc', hemi: '#eef6fb', ground: '#7a5a3c' },
    KoiKoi: { pano: paintBlossomViewing, floor: 'tatami', nearTiles: 1.2, horizon: 0.44, panoX: 300, fog: '#6a5478', sun: '#ffe6d2', hemi: '#e8d4ea', ground: '#5a4a48' },
    Hanahuda: { pano: paintRockIslands, floor: 'planks', nearTiles: 1.3, horizon: 0.44, panoX: 350, fog: '#cfc199', sun: '#fff4dc', hemi: '#ecfaff', ground: '#8a6a48' },
    Tika: { pano: paintTika, floor: 'grass', nearTiles: 0.6, horizon: 0.47, panoX: 170, fog: '#b4d09c', sun: '#ffe2a9', hemi: '#fff4dc', ground: '#699042' },
    Kalik: { pano: paintKalik, floor: 'sweptEarth', nearTiles: 0.55, horizon: 0.47, panoX: 140, fog: '#f7c68c', sun: '#ffdb9c', hemi: '#ffebcf', ground: '#c38554' },
    Lafo: { pano: paintVavau, floor: 'rakedSand', nearTiles: 1.5, horizon: 0.44, panoX: 250, fog: '#e4d2a8', sun: '#fff6e0', hemi: '#eef8ff', ground: '#c8b088' },
    MarketTown: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    BranchLines: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    Firebreak: { pano: paintAutumnWood, floor: 'grass', nearTiles: 1.4, horizon: 0.44, panoX: 400, fog: '#e8d6b4', sun: '#ffe6bc', hemi: '#fff0d8', ground: '#5d6a2e', extras: 'petals' },
    Landfall: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    Continents: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    BlackthornManor: { pano: paintStudy, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 250, fog: '#2a1a0e', sun: '#ffe2b8', hemi: '#ffe8cc', ground: '#2a1a10' },
    Muddle: { pano: paintLounge, floor: 'darkWood', nearTiles: 1.4, horizon: 0.44, panoX: 400, fog: '#3a2a20', sun: '#ffe8c8', hemi: '#f4e6d8', ground: '#2a1a10' },
    Overboard: { pano: paintDeck, floor: 'planks', nearTiles: 1.6, horizon: 0.46, panoX: 0, fog: '#a8c8dc', sun: '#fff6e0', hemi: '#e6f2fa', ground: '#6a4a2a' },
    Belot: { pano: paintKaffeehaus, floor: 'darkWood', nearTiles: 1.4, horizon: 0.44, panoX: 700, fog: '#3a2a1c', sun: '#ffe0b0', hemi: '#ffecd0', ground: '#2e1c10' },
    Baloot: { pano: paintMajlis, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#3a2a1c', sun: '#ffd9a0', hemi: '#ffe6c4', ground: '#4a2a18' },
    Spades: { pano: paintFamilyDen, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 520, fog: '#e9d6b4', sun: '#fff1d6', hemi: '#fff3e0', ground: '#3a2418' },
    Whist: { pano: paintRegencyClub, floor: 'rug', nearTiles: 1.4, horizon: 0.44, panoX: 0, fog: '#2e3a2a', sun: '#ffe0b0', hemi: '#f0e4cc', ground: '#2a1a10' },
    Mahjong: { pano: paintShanghaiSalon, floor: 'rug', nearTiles: 1.4, horizon: 0.44, panoX: 0, fog: '#4a1414', sun: '#ffd8a8', hemi: '#f4dcc4', ground: '#2a120a' },
    Hearts: { pano: paintGildedParlour, floor: 'rug', nearTiles: 1.4, horizon: 0.44, panoX: 0, fog: '#5a2a30', sun: '#ffe0b0', hemi: '#f6dcc8', ground: '#3a2018' },
    Cribbage: { pano: paintCountryPub, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 0, fog: '#cdb88a', sun: '#ffe0b0', hemi: '#f6e0c0', ground: '#4a3020' },
    GinRummy: { pano: paintClubCar, floor: 'rug', nearTiles: 1.4, horizon: 0.44, panoX: 0, fog: '#3a2416', sun: '#ffe2b0', hemi: '#f4d8b0', ground: '#4a1416' },
    Rattletrap: { pano: paintFortiesKitchen, floor: 'flagstone', nearTiles: 1.6, horizon: 0.44, panoX: 500, fog: '#e0d4b4', sun: '#fff4dc', hemi: '#fff4e4', ground: '#a89c84' },
    CrazyEights: { pano: paintFortiesKitchen, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 0, fog: '#e0d4b4', sun: '#fff4dc', hemi: '#fff4e4', ground: '#a89c84' },
    MahjongSolitaire: { pano: paintShanghaiSalon, floor: 'rug', nearTiles: 1.4, horizon: 0.44, panoX: 400, fog: '#4a1414', sun: '#ffd8a8', hemi: '#f4dcc4', ground: '#2a120a' },
    Pyramid: { pano: paintGizaTerrace, floor: 'flagstone', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#c88a6a', sun: '#ffd8a0', hemi: '#f0d8c0', ground: '#7a5e40' },
    Golf: { pano: paintGolfClubhouse, floor: 'planks', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#5e4028', sun: '#fff4e0', hemi: '#f0e8d8', ground: '#183018' },
    Spider: { pano: paintSpiderParlour, floor: 'planks', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#2c3a2c', sun: '#ffe2b0', hemi: '#e8dcc0', ground: '#3a2a1c' },
    FreeCell: { pano: paintTerminalRoom, floor: 'flagstone', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#c8c0a8', sun: '#fff4e0', hemi: '#f0ead8', ground: '#5a564a' },
    PegSolitaire: { pano: paintGildedParlour, floor: 'darkWood', nearTiles: 1.4, horizon: 0.42, panoX: 300, fog: '#3a2a18', sun: '#ffe6c0', hemi: '#f4e4cc', ground: '#2a1a10' },
    Klondike: { pano: paintYukonCabin, floor: 'planks', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#b89a78', sun: '#ffe2b8', hemi: '#f2dcc0', ground: '#4a3020' },
    Pegbridge: { pano: paintBookshelfDen, floor: 'planks', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#c8b898', sun: '#fff0d8', hemi: '#f2e6cc', ground: '#5a4026' },
    Threeways: { pano: paintCanalAttic, floor: 'planks', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#3a3448', sun: '#ffe2b8', hemi: '#e8dcc8', ground: '#4a3424' },
    Y: { pano: paintCommonRoom, floor: 'planks', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#d8cdb8', sun: '#fff2dc', hemi: '#f4ead8', ground: '#5a4430' },
    LAttaque: { pano: paintMapRoom, floor: 'planks', nearTiles: 1.4, horizon: 0.42, panoX: 0, fog: '#2a2018', sun: '#ffe0b0', hemi: '#f2e2c4', ground: '#3a2a1a' },
    Outbreak: { pano: paintLab, floor: 'labTile', nearTiles: 2, horizon: 0.42, panoX: 0, fog: '#cfdcdf', sun: '#ffffff', hemi: '#eef6f8', ground: '#b8c4c8' },
    Camelot: { pano: paintGreatHall, floor: 'flagstone', nearTiles: 1.5, horizon: 0.42, panoX: 300, fog: '#2a1c14', sun: '#ffd49a', hemi: '#f0dcc0', ground: '#3a2c20', extras: 'fire' },
    Lasca: { pano: paintKaffeehaus, floor: 'darkWood', nearTiles: 1.3, horizon: 0.42, panoX: 200, fog: '#1e2a20', sun: '#ffe2b0', hemi: '#f4e6c8', ground: '#2a1a10' },
    Draughts: { pano: paintParlour, floor: 'parlourCloth', nearTiles: 1.2, horizon: 0.42, panoX: 0, fog: '#3a1f18', sun: '#ffd9a8', hemi: '#ffe3c4', ground: '#3a2016', extras: 'fire' },
    Breakthrough: { pano: paintCastle, floor: 'flagstone', nearTiles: 1.6, horizon: 0.4, panoX: 0, fog: '#9fa4a8', sun: '#eef1f4', hemi: '#d8dde2', ground: '#4a463f' },
    TakeTheBrain: { pano: paintGroovy, floor: 'shag', nearTiles: 1.5, horizon: 0.42, panoX: 0, fog: '#b85a1c', sun: '#fff0d0', hemi: '#ffe9c0', ground: '#7a3510' },
    Othello: { pano: paintLounge, floor: 'felt', nearTiles: 2, horizon: 0.42, panoX: 0, fog: '#0b1a12', sun: '#ffe6c2', hemi: '#e6f2e9', ground: '#0c1a12' },
    Gomoku: { pano: paintTeaRoom, floor: 'tatami', nearTiles: 1.2, horizon: 0.44, panoX: 0, fog: '#b9ad87', sun: '#fff6e6', hemi: '#fff7ea', ground: '#6b5d3a', extras: 'petals' },
    ConnectFour: { pano: paintPlayroom, floor: 'planks', nearTiles: 1.3, horizon: 0.46, panoX: 300, fog: '#c9a77e', sun: '#ffffff', hemi: '#eaf4ff', ground: '#a07a50' },
    UltimateTicTacToe: { pano: paintSynthwave, floor: 'neonGrid', nearTiles: 3.5, horizon: 0.42, panoX: 420, fog: '#3b0a5c', sun: '#ffd1f2', hemi: '#c9b6ff', ground: '#1a0533' },
    TicTacToe: { pano: paintSynthwave, floor: 'neonGrid', nearTiles: 3.5, horizon: 0.42, panoX: 180, fog: '#3b0a5c', sun: '#ffd1f2', hemi: '#c9b6ff', ground: '#1a0533' },
    NineMensMorris: { pano: paintTavern, floor: 'darkWood', nearTiles: 1.2, horizon: 0.42, panoX: 120, fog: '#2a1a10', sun: '#ffd7a0', hemi: '#ffe2c0', ground: '#2a1a10', extras: 'fire' },
    Hex: { pano: paintNordic, floor: 'planks', nearTiles: 1.4, horizon: 0.42, panoX: 140, fog: '#d8d0c2', sun: '#fff8ee', hemi: '#eef2f8', ground: '#8a7356' },
    DotsAndBoxes: { pano: paintClassroom, floor: 'planks', nearTiles: 1.6, horizon: 0.42, panoX: 160, fog: '#e6ddc6', sun: '#fffaf0', hemi: '#f6f2ea', ground: '#9a8a68' },
    Patolli: { pano: paintTenochtitlan, floor: 'flagstone', nearTiles: 1.6, horizon: 0.44, panoX: 600, fog: '#d8e4e8', sun: '#fff4dc', hemi: '#eef4ff', ground: '#8a7a64' },
    Omweso: { pano: paintSavanna, floor: 'wovenMat', nearTiles: 1.6, horizon: 0.42, panoX: 1100, fog: '#c98a52', sun: '#ffdcae', hemi: '#ffe4c8', ground: '#6a3a1e' },
    Bao: { pano: paintStoneTown, floor: 'wovenMat', nearTiles: 1.6, horizon: 0.42, panoX: 400, fog: '#e8c89a', sun: '#fff0d0', hemi: '#ffeedd', ground: '#a07850' },
    Shogi: { pano: paintMapleGarden, floor: 'tatami', nearTiles: 1.2, horizon: 0.44, panoX: 300, fog: '#d8b48a', sun: '#fff0dc', hemi: '#fff2e4', ground: '#8a7a50' },
    Surakarta: { pano: paintKraton, floor: 'sandstone', nearTiles: 1.4, horizon: 0.44, panoX: 350, fog: '#f0d0b0', sun: '#fff0d8', hemi: '#fff0e4', ground: '#a08868', extras: 'petals' },
    Kolowis: { pano: paintMesa, floor: 'sandstone', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#ecd8c0', sun: '#fff2dc', hemi: '#f2ece4', ground: '#9a6a44' },
    MakYek: { pano: paintWat, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 400, fog: '#f4d6a8', sun: '#fff0d4', hemi: '#fff2e0', ground: '#8a6440' },
    Amazons: { pano: paintIguazu, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 600, fog: '#dce8ec', sun: '#fffaf0', hemi: '#eef6f4', ground: '#5a4a32' },
    MuTorere: { pano: paintMarae, floor: 'grass', nearTiles: 1.4, horizon: 0.44, panoX: 750, fog: '#88a35f', sun: '#fff8e8', hemi: '#eef6fa', ground: '#4e6a34', extras: 'petals' },
    HasamiShogi: { pano: paintMatsuri, floor: 'tatami', nearTiles: 1.2, horizon: 0.44, panoX: 500, fog: '#2a2440', sun: '#ffd8a0', hemi: '#6a5a8a', ground: '#4a3a2a', extras: 'fireflies' },
    Yote: { pano: paintSahel, floor: 'mudbrick', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#f0d8b0', sun: '#fff2d8', hemi: '#fff4e0', ground: '#c8a06a' },
    Dominoes: { pano: paintHavana, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 600, fog: '#e8c8a0', sun: '#ffe8c8', hemi: '#fff0dc', ground: '#8a6a4a' },
    LinesOfAction: { pano: paintSixtiesDen, floor: 'shag', nearTiles: 1.4, horizon: 0.44, panoX: 250, fog: '#c9a77a', sun: '#fff0d8', hemi: '#ffeedd', ground: '#7a5a3a' },
    Fanorona: { pano: paintBaobabs, floor: 'mudbrick', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#e8a870', sun: '#ffd9a0', hemi: '#ffe4c4', ground: '#8a4a28' },
    Konane: { pano: paintHawaii, floor: 'rakedSand', nearTiles: 1.6, horizon: 0.44, panoX: 200, fog: '#f6d6b4', sun: '#fff0d4', hemi: '#ffeede', ground: '#c8a878' },
    Alquerque: { pano: paintAndalusia, floor: 'sandstone', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#f0dcc0', sun: '#fff0d0', hemi: '#fff4e4', ground: '#a0785a', extras: 'petals' },
    HareAndHounds: { pano: paintAutumnWood, floor: 'grass', nearTiles: 1.4, horizon: 0.44, panoX: 400, fog: '#e8d6b4', sun: '#ffe6bc', hemi: '#fff0d8', ground: '#5d6a2e', extras: 'petals' },
    AaduPuli: { pano: paintGopuram, floor: 'flagstone', nearTiles: 1.4, horizon: 0.44, panoX: 700, fog: '#f2dfc0', sun: '#fff1d4', hemi: '#fff0dc', ground: '#7a6a58', extras: 'petals' },
    BaghChal: { pano: paintHimalaya, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 600, fog: '#dce6f0', sun: '#fff3dc', hemi: '#eaf1fa', ground: '#6c4a2e', extras: 'petals' },
    ToguzKorgool: { pano: paintSteppe, floor: 'wovenMat', nearTiles: 1.6, horizon: 0.44, panoX: 300, fog: '#dfe9ee', sun: '#fff4de', hemi: '#eef3f8', ground: '#5d7a3a' },
    FoxAndGeese: { pano: paintWinterFarm, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 500, fog: '#dfe6ee', sun: '#fff2dc', hemi: '#e8eef6', ground: '#d8dde3' },
    Hnefatafl: { pano: paintLonghall, floor: 'darkWood', nearTiles: 1.2, horizon: 0.42, panoX: 300, fog: '#1c1008', sun: '#ffc98f', hemi: '#ffd9b0', ground: '#1c1008', extras: 'fire' },
    Go: { pano: paintZenGarden, floor: 'rakedSand', nearTiles: 1.4, horizon: 0.44, panoX: 300, fog: '#e3ddd0', sun: '#fff6e8', hemi: '#f2f2ee', ground: '#a79f8a', extras: 'petals' },
    ChineseCheckers: { pano: paintLanternCourtyard, floor: 'flagstone', nearTiles: 1.6, horizon: 0.42, panoX: 160, fog: '#2a2a40', sun: '#ffe2c8', hemi: '#d8d6f0', ground: '#2a241f' },
    Backgammon: { pano: paintTerrace, floor: 'flagstone', nearTiles: 1.6, horizon: 0.42, panoX: 200, fog: '#e3edf2', sun: '#fff6e6', hemi: '#eef6fb', ground: '#a68c66' },
    Goose: { pano: paintPolder, floor: 'planks', nearTiles: 1.5, horizon: 0.44, panoX: 700, fog: '#dbe7ef', sun: '#fff6e0', hemi: '#eef4fa', ground: '#4f8a3a' },
    Senet: { pano: paintNileTemple, floor: 'sandstone', nearTiles: 1.5, horizon: 0.44, panoX: 900, fog: '#f1e2bf', sun: '#fff4d8', hemi: '#fff2dc', ground: '#9c7f52' },
    Ur: { pano: paintUrZiggurat, floor: 'mudbrick', nearTiles: 1.5, horizon: 0.44, panoX: 520, fog: '#e9c79a', sun: '#ffe0b0', hemi: '#ffe8cc', ground: '#7a5233' },
    LandlordsGame: { pano: paintBrentwood, floor: 'planks', nearTiles: 1.5, horizon: 0.44, panoX: 900, fog: '#e4e2da', sun: '#fff4e0', hemi: '#f2f0ea', ground: '#7a6448' },
    Puluc: { pano: paintMilpa, floor: 'mudbrick', nearTiles: 1.5, horizon: 0.44, panoX: 900, fog: '#e2ead8', sun: '#fff2d8', hemi: '#eef2e4', ground: '#7a5636' },
    Carrom: { pano: paintPalaceCourtyard, floor: 'sandstone', nearTiles: 1.5, horizon: 0.44, panoX: 900, fog: '#f0d9b5', sun: '#fff0d4', hemi: '#ffefd8', ground: '#8a4a2c' },
    Pachisi: { pano: paintPalaceCourtyard, floor: 'sandstone', nearTiles: 1.6, horizon: 0.44, panoX: 300, fog: '#f0d9b5', sun: '#fff0d4', hemi: '#ffefd8', ground: '#8a4a2c', extras: 'petals' },
    Ludo: { pano: paintFamilyDen, floor: 'rug', nearTiles: 1.5, horizon: 0.44, panoX: 260, fog: '#e9d6b4', sun: '#fff1d6', hemi: '#fff3e0', ground: '#6e2a1f' },
    Knockabout: { pano: paintPierArcade, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 700, fog: '#6a4f7a', sun: '#ffd9b0', hemi: '#e8d8ff', ground: '#5a412c' },
    RainbowTrail: { pano: paintRainbowGarden, floor: 'grass', nearTiles: 1.6, horizon: 0.44, panoX: 600, fog: '#84c86a', sun: '#fffaf0', hemi: '#f2faff', ground: '#46913a', extras: 'petals' },
    SnakesAndLadders: { pano: paintMeadow, floor: 'grass', nearTiles: 1.6, horizon: 0.44, panoX: 220, fog: '#7cba66', sun: '#fffaf0', hemi: '#eef8ff', ground: '#3f8a37', extras: 'petals' },
    Mancala: { pano: paintSavanna, floor: 'wovenMat', nearTiles: 1.6, horizon: 0.42, panoX: 160, fog: '#c47a45', sun: '#ffd9a8', hemi: '#ffe1c4', ground: '#5a2a18' },
    Xiangqi: { pano: paintPavilionPark, floor: 'flagstone', nearTiles: 1.5, horizon: 0.44, panoX: 300, fog: '#dfe6df', sun: '#fff6e6', hemi: '#eef4ee', ground: '#6f6a5c', extras: 'petals' },
    Janggi: { pano: paintHanokCourtyard, floor: 'planks', nearTiles: 1.4, horizon: 0.44, panoX: 340, fog: '#e4e9ea', sun: '#fff7ea', hemi: '#f0f4f6', ground: '#9c8f74' },
    CodeBreaker: { pano: paintSpyHQ, floor: 'diamondPlate', nearTiles: 3, horizon: 0.38, panoX: 0, fog: '#061016', sun: '#d8fff4', hemi: '#bff5e6', ground: '#08141a', extras: 'data' },
};

const BG_W = 1600, BG_H = 1200;

/** Paints the 2D background picture: panorama strip above the horizon, a perspective floor below. */
function composeBackground(env) {
    const canvas = document.createElement('canvas');
    canvas.width = BG_W; canvas.height = BG_H;
    const ctx = canvas.getContext('2d');
    const hy = Math.round(BG_H * env.horizon);

    // Upper part: crop of the panorama, keeping its aspect ratio.
    const pano = document.createElement('canvas');
    pano.width = PANO_W; pano.height = PANO_H;
    env.pano(pano.getContext('2d'));
    const srcTop = 60, srcH = HORIZON - srcTop;
    const srcW = Math.min(PANO_W, srcH * (BG_W / hy));
    const sx = Math.max(0, Math.min(PANO_W - srcW, env.panoX));
    ctx.drawImage(pano, sx, srcTop, srcW, srcH, 0, 0, BG_W, hy);

    // Lower part: the floor pattern projected in perspective, one scanline at a time.
    const tile = document.createElement('canvas');
    tile.width = tile.height = 512;
    FLOORS[env.floor](tile.getContext('2d'), 512);
    const strip = document.createElement('canvas');
    strip.width = 512 * 5; strip.height = 512;
    const sctx = strip.getContext('2d');
    for (let i = 0; i < 5; i++) sctx.drawImage(tile, i * 512, 0);
    const span = BG_H - hy;
    for (let y = hy; y < BG_H; y++) {
        const d = (y - hy + 0.5) / span;          // 0 at the horizon … 1 at the bottom edge
        const z = 1 / d;                           // relative depth
        const sw = env.nearTiles * 512 * z;        // texels across this row
        if (sw > strip.width) continue;            // too far away: left to the fog below
        const v = Math.floor((z * env.nearTiles * 512 * 0.55) % 512);
        ctx.drawImage(strip, (strip.width - sw) / 2, v, sw, 1, 0, y, BG_W, 1);
    }
    // Distance haze hides the horizon seam and the unsampled far rows.
    const haze = ctx.createLinearGradient(0, hy - 30, 0, hy + span * 0.45);
    haze.addColorStop(0, env.fog);
    haze.addColorStop(0.25, env.fog);
    haze.addColorStop(1, env.fog + '00');
    ctx.fillStyle = haze;
    ctx.fillRect(0, hy - 30, BG_W, span * 0.45 + 30);

    if (env.extras === 'naval') paintNavalForeground(ctx, hy);

    // Soft pool of light behind the board and a vignette for focus.
    const pool = ctx.createRadialGradient(BG_W / 2, BG_H * 0.62, 0, BG_W / 2, BG_H * 0.62, BG_W * 0.45);
    pool.addColorStop(0, 'rgba(255,255,255,0.10)');
    pool.addColorStop(1, 'rgba(255,255,255,0)');
    ctx.fillStyle = pool;
    ctx.fillRect(0, 0, BG_W, BG_H);
    const vig = ctx.createRadialGradient(BG_W / 2, BG_H / 2, BG_H * 0.35, BG_W / 2, BG_H / 2, BG_W * 0.75);
    vig.addColorStop(0, 'rgba(0,0,0,0)');
    vig.addColorStop(1, 'rgba(0,0,0,0.45)');
    ctx.fillStyle = vig;
    ctx.fillRect(0, 0, BG_W, BG_H);
    return canvas;
}

/** Mid-distance warships with wakes, on the sea between the horizon and the board. */
function paintNavalForeground(ctx, hy) {
    const ships = [[260, hy + 70, 1.6, 1], [1250, hy + 110, 2.2, -1], [820, hy + 40, 1.1, 1]];
    for (const [x, y, s, dir] of ships) {
        ctx.fillStyle = 'rgba(235, 245, 255, 0.55)';
        ctx.beginPath();
        ctx.moveTo(x - dir * 70 * s, y + 2);
        ctx.lineTo(x - dir * 260 * s, y - 6 * s);
        ctx.lineTo(x - dir * 260 * s, y + 14 * s);
        ctx.fill();
        ctx.fillStyle = '#4b5663';
        ctx.beginPath();
        ctx.moveTo(x - 80 * s, y - 10 * s); ctx.lineTo(x + 90 * s, y - 10 * s); ctx.lineTo(x + 74 * s, y + 4 * s); ctx.lineTo(x - 68 * s, y + 4 * s);
        ctx.closePath(); ctx.fill();
        ctx.fillStyle = '#5f6b78';
        ctx.fillRect(x - 28 * s, y - 26 * s, 46 * s, 16 * s);
        ctx.fillRect(x - 14 * s, y - 40 * s, 18 * s, 14 * s);
        ctx.fillRect(x + 26 * s, y - 18 * s, 30 * s, 8 * s);
        ctx.fillRect(x - 56 * s, y - 18 * s, 26 * s, 8 * s);
        ctx.fillRect(x - 6 * s, y - 64 * s, 3 * s, 26 * s);
        ctx.fillStyle = 'rgba(80, 80, 80, 0.35)';
        for (let k = 0; k < 6; k++) blob(ctx, x - 4 * s - k * 9 * s * dir, y - 46 * s - k * 7 * s, 8 * s + k * 2 * s, 6 * s + k, 'rgba(90, 90, 95, 0.25)');
    }
}

/**
 * Builds the surroundings for a game: a background picture (screen-space layer with a
 * little parallax), a soft contact shadow under the board, a light tint and ambient effects.
 * `bounds` is the board's world-space box. Returns { tick(dtMs), dispose() }.
 */
export function buildBackdrop(B, scene, game, bounds, ctx) {
    const env = ENVIRONMENTS[game];
    if (!env) return null;
    const { engine, camera, lights, home } = ctx;
    const owned = [];
    const tickers = [];

    const tex = new B.DynamicTexture('bg', composeBackground(env), scene, false);
    tex.update(true);
    tex.wrapU = tex.wrapV = B.Texture.CLAMP_ADDRESSMODE;
    const layer = new B.Layer('bg', null, scene, true);
    layer.texture = tex;
    owned.push(layer, tex);
    scene.clearColor = B.Color4.FromHexString(env.fog + 'ff');

    // Cover-fit the picture to the canvas, with a little overscan to allow parallax.
    const homeAlpha = home.alpha, homeBeta = home.beta;
    const fit = () => {
        const aspect = engine.getRenderWidth() / Math.max(1, engine.getRenderHeight());
        const imgAspect = BG_W / BG_H;
        const over = 0.9;
        let sx = over, sy = over;
        if (aspect > imgAspect) sy = over * (imgAspect / aspect); else sx = over * (aspect / imgAspect);
        const da = Math.atan2(Math.sin(camera.alpha - homeAlpha), Math.cos(camera.alpha - homeAlpha));
        const db = camera.beta - homeBeta;
        const px = Math.max(0, Math.min(1 - sx, (1 - sx) / 2 - da * 0.06));
        const py = Math.max(0, Math.min(1 - sy, (1 - sy) / 2 + db * 0.08));
        // Crop through the texture matrix; Layer.scale/offset would move the quad instead.
        tex.uScale = sx; tex.vScale = sy;
        tex.uOffset = px; tex.vOffset = py;
    };
    fit();
    tickers.push(fit);

    // Soft contact shadow so the board sits on the scene rather than floating in front of it.
    const shadowTex = new B.DynamicTexture('contact', 256, scene, false);
    const sctx = shadowTex.getContext();
    const g = sctx.createRadialGradient(128, 128, 30, 128, 128, 128);
    g.addColorStop(0, 'rgba(0,0,0,0.55)');
    g.addColorStop(0.6, 'rgba(0,0,0,0.3)');
    g.addColorStop(1, 'rgba(0,0,0,0)');
    sctx.fillStyle = g;
    sctx.fillRect(0, 0, 256, 256);
    shadowTex.hasAlpha = true;
    shadowTex.update();
    const shadowMat = new B.StandardMaterial('contact', scene);
    shadowMat.diffuseColor = B.Color3.Black();
    shadowMat.specularColor = B.Color3.Black();
    shadowMat.opacityTexture = shadowTex;
    shadowMat.disableLighting = true;
    owned.push(shadowMat, shadowTex);
    const w = bounds.max.x - bounds.min.x, d = bounds.max.z - bounds.min.z;
    const blob = B.MeshBuilder.CreateGround('contact', { width: Math.max(w, 2) * 1.5, height: Math.max(d, 1.5) * 1.5 }, scene);
    blob.position.set(bounds.center.x, bounds.min.y - 0.01, bounds.center.z);
    blob.material = shadowMat;
    blob.isPickable = false;
    owned.push(blob);

    // Lighting tint to match the scene
    const prevLights = { sun: lights.sun.diffuse.clone(), hemi: lights.hemi.diffuse.clone(), ground: lights.hemi.groundColor.clone(), intensity: lights.sun.intensity };
    lights.sun.diffuse = B.Color3.FromHexString(env.sun);
    lights.hemi.diffuse = B.Color3.FromHexString(env.hemi);
    lights.hemi.groundColor = B.Color3.FromHexString(env.ground);
    owned.push({
        dispose: () => {
            lights.sun.diffuse = prevLights.sun;
            lights.hemi.diffuse = prevLights.hemi;
            lights.hemi.groundColor = prevLights.ground;
            lights.sun.intensity = prevLights.intensity;
        },
    });

    switch (ctx.effects === false && env.extras !== 'fire' ? null : env.extras) {
        case 'petals': particles(B, scene, bounds, owned, { colours: ['#ffb7c5', '#ffd1dc'], rate: 12, size: [0.08, 0.16], gravity: -0.35, spread: 10, height: 8, life: [6, 10], petals: true }); break;
        case 'data': particles(B, scene, bounds, owned, { colours: ['#1de9b6', '#7cf9a8'], rate: 16, size: [0.03, 0.07], gravity: 0.25, spread: 7, height: -0.2, life: [4, 7] }); break;
        case 'fireflies': particles(B, scene, bounds, owned, { colours: ['#e8ff80', '#c8f060'], rate: 5, size: [0.05, 0.09], gravity: 0.04, spread: 9, height: 0.6, life: [4, 8] }); break;
        case 'naval': particles(B, scene, bounds, owned, { colours: ['#ffffff', '#dbeafe'], rate: 6, size: [0.04, 0.09], gravity: 0.05, spread: 9, height: 0.2, life: [3, 6] }); break;
        case 'fire': {
            const base = lights.sun.intensity;
            let t = 0;
            tickers.push(dt => { t += dt; lights.sun.intensity = base * (0.94 + Math.sin(t / 90) * 0.03 + Math.sin(t / 37) * 0.02); });
            break;
        }
    }

    return {
        tick(dt) { for (const t of tickers) t(dt); },
        dispose() { for (const o of owned) o.dispose(); },
    };
}

function particles(B, scene, bounds, owned, o) {
    const tex = new B.DynamicTexture('ptex', 64, scene, false);
    const c = tex.getContext();
    c.clearRect(0, 0, 64, 64);
    if (o.petals) {
        c.fillStyle = '#ffffff';
        c.beginPath(); c.ellipse(32, 32, 26, 14, 0.5, 0, Math.PI * 2); c.fill();
    } else {
        const g = c.createRadialGradient(32, 32, 0, 32, 32, 32);
        g.addColorStop(0, 'rgba(255,255,255,1)'); g.addColorStop(1, 'rgba(255,255,255,0)');
        c.fillStyle = g; c.fillRect(0, 0, 64, 64);
    }
    tex.hasAlpha = true;
    tex.update();
    const ps = new B.ParticleSystem('ambient', 300, scene);
    ps.particleTexture = tex;
    ps.emitter = new B.Vector3(bounds.center.x, bounds.min.y + o.height + (o.height < 0 ? 0.4 : 0), bounds.center.z);
    ps.minEmitBox = new B.Vector3(-o.spread, 0, -o.spread);
    ps.maxEmitBox = new B.Vector3(o.spread, 0.5, o.spread);
    const [a, b] = o.colours.map(h => B.Color4.FromHexString(h + 'ff'));
    ps.color1 = a; ps.color2 = b; ps.colorDead = new B.Color4(a.r, a.g, a.b, 0);
    ps.minSize = o.size[0]; ps.maxSize = o.size[1];
    ps.minLifeTime = o.life[0]; ps.maxLifeTime = o.life[1];
    ps.emitRate = o.rate;
    ps.direction1 = new B.Vector3(-0.2, 0, -0.2);
    ps.direction2 = new B.Vector3(0.3, 0, 0.2);
    ps.minEmitPower = 0.1; ps.maxEmitPower = 0.3;
    ps.gravity = new B.Vector3(0.05, o.gravity, 0);
    ps.minAngularSpeed = -1.5; ps.maxAngularSpeed = 1.5;
    ps.blendMode = o.petals ? B.ParticleSystem.BLENDMODE_STANDARD : B.ParticleSystem.BLENDMODE_ADD;
    ps.preWarmCycles = 200;
    ps.start();
    owned.push({ dispose: () => ps.dispose(true) });
}
