// Card faces for the packs the French one doesn't cover: Latin (coins, cups, swords, clubs), German (leaves,
// hearts, bells, acorns) and tarot trumps. A card's number is the same as in the French pack: suit × 13 + rank − 1
// with the suits ♠ ♥ ♦ ♣ standing for swords/leaves, cups/hearts, coins/bells and clubs/acorns.

const INK = '#1d1a18';
const LATIN = ['#2b5c9e', '#b3202a', '#c98a12', '#2f7a3a'];
const GERMAN = ['#2f7a3a', '#c0262d', '#c98a12', '#7a4a22'];

/** One suit sign centred at (x, y), about s high. */
const signs = {
    Latin: [
        (c, s) => { // sword
            c.fillStyle = '#7fa6cf'; c.strokeStyle = '#1d3d6b'; c.lineWidth = s * 0.05;
            c.beginPath(); c.moveTo(0, -s * 0.5); c.lineTo(s * 0.1, -s * 0.36); c.lineTo(s * 0.08, s * 0.18); c.lineTo(-s * 0.08, s * 0.18); c.lineTo(-s * 0.1, -s * 0.36); c.closePath(); c.fill(); c.stroke();
            c.fillStyle = '#d9a520'; c.fillRect(-s * 0.24, s * 0.17, s * 0.48, s * 0.08); c.fillStyle = '#b3202a'; c.fillRect(-s * 0.05, s * 0.25, s * 0.1, s * 0.22);
        },
        (c, s) => { // cup
            c.fillStyle = '#d9a520'; c.strokeStyle = '#7a1a10'; c.lineWidth = s * 0.05;
            c.beginPath(); c.moveTo(-s * 0.32, -s * 0.42); c.lineTo(s * 0.32, -s * 0.42); c.quadraticCurveTo(s * 0.32, s * 0.08, s * 0.06, s * 0.1); c.lineTo(s * 0.06, s * 0.3); c.lineTo(s * 0.24, s * 0.45); c.lineTo(-s * 0.24, s * 0.45); c.lineTo(-s * 0.06, s * 0.3); c.lineTo(-s * 0.06, s * 0.1); c.quadraticCurveTo(-s * 0.32, s * 0.08, -s * 0.32, -s * 0.42); c.fill(); c.stroke();
            c.fillStyle = '#b3202a'; c.beginPath(); c.arc(0, -s * 0.18, s * 0.1, 0, 7); c.fill();
        },
        (c, s) => { // coin
            c.fillStyle = '#e5b32c'; c.strokeStyle = '#8a5a08'; c.lineWidth = s * 0.05;
            c.beginPath(); c.arc(0, 0, s * 0.44, 0, 7); c.fill(); c.stroke(); c.beginPath(); c.arc(0, 0, s * 0.3, 0, 7); c.stroke();
            c.fillStyle = '#b3202a'; for (let k = 0; k < 8; k++) { c.save(); c.rotate(k * Math.PI / 4); c.beginPath(); c.moveTo(0, -s * 0.26); c.lineTo(s * 0.07, 0); c.lineTo(-s * 0.07, 0); c.fill(); c.restore(); }
        },
        (c, s) => { // club
            c.save(); c.rotate(0.12); c.fillStyle = '#3f8a45'; c.strokeStyle = '#1c4a22'; c.lineWidth = s * 0.05;
            c.beginPath(); c.moveTo(-s * 0.06, s * 0.48); c.lineTo(-s * 0.16, -s * 0.3); c.quadraticCurveTo(0, -s * 0.62, s * 0.16, -s * 0.3); c.lineTo(s * 0.06, s * 0.48); c.closePath(); c.fill(); c.stroke();
            c.fillStyle = '#c98a12'; for (const [x, y] of [[-0.13, -0.12], [0.11, 0.02], [-0.07, 0.2]]) { c.beginPath(); c.arc(x * s, y * s, s * 0.07, 0, 7); c.fill(); } c.restore();
        },
    ],
    German: [
        (c, s) => { // leaf
            c.fillStyle = '#3f8f46'; c.strokeStyle = '#1c4a22'; c.lineWidth = s * 0.05;
            c.beginPath(); c.moveTo(0, -s * 0.48); c.bezierCurveTo(s * 0.5, -s * 0.2, s * 0.4, s * 0.22, 0, s * 0.24); c.bezierCurveTo(-s * 0.4, s * 0.22, -s * 0.5, -s * 0.2, 0, -s * 0.48); c.fill(); c.stroke();
            c.beginPath(); c.moveTo(0, -s * 0.3); c.lineTo(0, s * 0.48); c.stroke();
        },
        (c, s) => { // heart
            c.fillStyle = '#c0262d'; c.strokeStyle = '#7a1015'; c.lineWidth = s * 0.05;
            c.beginPath(); c.moveTo(0, s * 0.44); c.bezierCurveTo(-s * 0.7, -s * 0.05, -s * 0.36, -s * 0.6, 0, -s * 0.2); c.bezierCurveTo(s * 0.36, -s * 0.6, s * 0.7, -s * 0.05, 0, s * 0.44); c.fill(); c.stroke();
        },
        (c, s) => { // bell
            c.fillStyle = '#e5b32c'; c.strokeStyle = '#7a4a08'; c.lineWidth = s * 0.05;
            c.beginPath(); c.arc(0, 0, s * 0.42, 0, 7); c.fill(); c.stroke(); c.fillStyle = '#c0262d'; c.fillRect(-s * 0.41, -s * 0.07, s * 0.82, s * 0.13);
            c.fillStyle = INK; c.beginPath(); c.arc(0, s * 0.2, s * 0.07, 0, 7); c.fill(); c.fillRect(-s * 0.02, s * 0.2, s * 0.04, s * 0.21);
        },
        (c, s) => { // acorn
            c.fillStyle = '#c98a4a'; c.strokeStyle = '#4a2a10'; c.lineWidth = s * 0.05;
            c.beginPath(); c.ellipse(0, s * 0.1, s * 0.24, s * 0.36, 0, 0, 7); c.fill(); c.stroke();
            c.fillStyle = '#5a7a2a'; c.beginPath(); c.ellipse(0, -s * 0.14, s * 0.3, s * 0.2, 0, Math.PI, 0); c.closePath(); c.fill(); c.stroke();
            c.beginPath(); c.moveTo(0, -s * 0.34); c.lineTo(0, -s * 0.5); c.stroke();
        },
    ],
};

const sign = (c, pack, suit, x, y, s) => { c.save(); c.translate(x, y); signs[pack][suit](c, s); c.restore(); };

const LAYOUTS = (L, C, R) => ({
    2: [[C, 0], [C, 1]], 3: [[C, 0], [C, 0.5], [C, 1]], 4: [[L, 0], [R, 0], [L, 1], [R, 1]], 5: [[L, 0], [R, 0], [C, 0.5], [L, 1], [R, 1]],
    6: [[L, 0], [R, 0], [L, 0.5], [R, 0.5], [L, 1], [R, 1]], 7: [[L, 0], [R, 0], [C, 0.25], [L, 0.5], [R, 0.5], [L, 1], [R, 1]],
    8: [[L, 0], [R, 0], [C, 0.25], [L, 0.5], [R, 0.5], [C, 0.75], [L, 1], [R, 1]],
    9: [[L, 0], [R, 0], [L, 1 / 3], [R, 1 / 3], [L, 2 / 3], [R, 2 / 3], [L, 1], [R, 1], [C, 0.5]],
    10: [[L, 0], [R, 0], [L, 1 / 3], [R, 1 / 3], [L, 2 / 3], [R, 2 / 3], [L, 1], [R, 1], [C, 1 / 6], [C, 5 / 6]],
});

/** A court figure: a crowned or hatted head over a robe, on a horse for a horseman. */
function figure(c, w, h, rank, colour, pack) {
    const cx = w / 2, cy = h / 2 + 6;
    c.fillStyle = 'rgba(217, 165, 32, 0.12)'; c.fillRect(42, 78, w - 84, h - 132);
    c.strokeStyle = colour; c.lineWidth = 3; c.strokeRect(42, 78, w - 84, h - 132);
    if (rank === 12 && pack === 'Latin') { // the horse
        c.fillStyle = '#8a5a34'; c.beginPath(); c.ellipse(cx, cy + 62, 58, 26, 0, 0, 7); c.fill();
        c.beginPath(); c.moveTo(cx + 40, cy + 60); c.lineTo(cx + 66, cy + 2); c.lineTo(cx + 84, cy + 16); c.lineTo(cx + 66, cy + 70); c.fill();
        for (const x of [-44, -24, 22, 42]) c.fillRect(cx + x, cy + 74, 9, 30);
    }
    c.fillStyle = colour;
    c.beginPath(); c.moveTo(cx - 24, cy - 26); c.lineTo(cx + 24, cy - 26); c.lineTo(cx + (rank === 13 ? 52 : 36), cy + (rank === 12 && pack === 'Latin' ? 50 : 100)); c.lineTo(cx - (rank === 13 ? 52 : 36), cy + (rank === 12 && pack === 'Latin' ? 50 : 100)); c.closePath(); c.fill();
    c.fillStyle = '#e5b32c'; c.fillRect(cx - 5, cy - 26, 10, rank === 12 && pack === 'Latin' ? 74 : 122);
    c.fillStyle = '#f0cfa8'; c.beginPath(); c.arc(cx, cy - 46, 21, 0, 7); c.fill();
    c.fillStyle = INK; for (const x of [-7, 7]) { c.beginPath(); c.arc(cx + x, cy - 48, 2.6, 0, 7); c.fill(); }
    if (rank === 13) {
        c.fillStyle = '#5a3a1c'; c.beginPath(); c.arc(cx, cy - 36, 15, 0, Math.PI); c.fill();
        c.fillStyle = '#d9a520'; c.beginPath(); c.moveTo(cx - 24, cy - 58); c.lineTo(cx - 28, cy - 90); c.lineTo(cx - 12, cy - 74); c.lineTo(cx, cy - 96); c.lineTo(cx + 12, cy - 74); c.lineTo(cx + 28, cy - 90); c.lineTo(cx + 24, cy - 58); c.fill();
    } else {
        c.fillStyle = colour; c.beginPath(); c.ellipse(cx, cy - 63, 30, 10, 0, 0, 7); c.fill();
        if (rank === 12) { c.fillStyle = '#d9a520'; c.beginPath(); c.moveTo(cx + 12, cy - 66); c.quadraticCurveTo(cx + 48, cy - 98, cx + 34, cy - 58); c.fill(); }
    }
}

const paper = (ctx, w, h) => { ctx.fillStyle = '#fbf8ee'; ctx.fillRect(0, 0, w, h); ctx.strokeStyle = '#c8c4b8'; ctx.lineWidth = 4; ctx.strokeRect(2, 2, w - 4, h - 4); };

const ROMAN = ['I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI', 'XII', 'XIII', 'XIV', 'XV', 'XVI', 'XVII', 'XVIII', 'XIX', 'XX', 'XXI', '✶'];

/** The material of a card's face in the given pack ('French', 'Latin', 'German' or 'Tarock'). */
export function faceOf(f, pack, id) {
    if (pack === 'Tarock' && id >= 60 && id < 82) return tarot(f, id - 60);
    if (pack === 'Tarock' && id >= 82) return knight(f, id - 82);
    if (pack === 'French' && id >= 86) return extra(f, id - 86);
    if (pack !== 'Latin' && pack !== 'German') return f.klondikeFace(id);
    const suit = Math.floor(id / 13), rank = id % 13 + 1, colour = (pack === 'Latin' ? LATIN : GERMAN)[suit];
    const word = pack === 'Latin' ? (rank > 10 ? `${rank - 1}` : `${rank}`) : { 1: 'A', 11: 'U', 12: 'O', 13: 'K' }[rank] ?? `${rank}`;
    return f.mats.canvas(`card-${pack}-${id}`, 350, 256, ctx => {
        const w = 256, h = 350;
        f.cardUpright(ctx); paper(ctx, w, h);
        const index = () => {
            ctx.fillStyle = colour; ctx.textBaseline = 'top'; ctx.textAlign = 'left'; ctx.font = `800 ${word.length > 1 ? 52 : 62}px "Segoe UI", system-ui, sans-serif`;
            ctx.fillText(word, 12, 8); sign(ctx, pack, suit, 44 + ctx.measureText(word).width, 38, 48);
        };
        const turned = draw => { ctx.save(); ctx.translate(w, h); ctx.rotate(Math.PI); draw(); ctx.restore(); };
        index();
        if (rank > 10) { figure(ctx, w, h, rank, colour, pack); return; }
        turned(index);
        if (rank === 1) { sign(ctx, pack, suit, w / 2, h / 2, 170); return; }
        const top = 104, bottom = h - 104;
        for (const [x, y] of LAYOUTS(76, w / 2, w - 76)[rank]) sign(ctx, pack, suit, x, top + (bottom - top) * y, rank > 7 ? 46 : 54);
    }, { gloss: 0.35 });
}

/** The 11s, 12s and red 13s of the pack for six at Five Hundred: a big number between two rows of pips. */
function extra(f, n) {
    const rank = 11 + Math.floor(n / 4), suit = n >= 8 ? n - 7 : n % 4, sign = ['♠', '♥', '♦', '♣'][suit], ink = suit === 1 || suit === 2 ? '#c0262d' : '#1b1b1f';
    return f.mats.canvas(`card-extra-${n}`, 350, 256, ctx => {
        const w = 256, h = 350, symbol = '"Segoe UI Symbol", "Segoe UI", sans-serif';
        f.cardUpright(ctx); paper(ctx, w, h);
        const half = () => {
            ctx.fillStyle = ink; ctx.textBaseline = 'top'; ctx.textAlign = 'left'; ctx.font = '800 56px "Segoe UI", system-ui, sans-serif'; ctx.fillText(`${rank}`, 12, 8);
            ctx.font = `700 54px ${symbol}`; ctx.fillText(sign, 78, 12);
            ctx.textAlign = 'center'; ctx.font = `700 46px ${symbol}`; for (let k = 0; k < 4; k++) ctx.fillText(sign, 56 + k * 48, 78);
        };
        half(); ctx.save(); ctx.translate(w, h); ctx.rotate(Math.PI); half(); ctx.restore();
        ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.font = '800 96px "Segoe UI", system-ui, sans-serif'; ctx.fillText(`${rank}`, w / 2, h / 2 + 4);
    }, { gloss: 0.35 });
}

/** The tarot pack's knight: a rider, with C and the French suit in the corner. */
function knight(f, suit) {
    const ink = suit === 1 || suit === 2 ? '#c0262d' : '#1b1b1f';
    return f.mats.canvas(`card-knight-${suit}`, 350, 256, ctx => {
        const w = 256, h = 350;
        f.cardUpright(ctx); paper(ctx, w, h);
        ctx.fillStyle = ink; ctx.textBaseline = 'top'; ctx.textAlign = 'left'; ctx.font = '800 62px "Segoe UI", system-ui, sans-serif'; ctx.fillText('C', 12, 8);
        ctx.font = '700 54px "Segoe UI Symbol", "Segoe UI", sans-serif'; ctx.fillText(['♠', '♥', '♦', '♣'][suit], 62, 12);
        figure(ctx, w, h, 12, ink, 'Latin');
    }, { gloss: 0.35 });
}

/** A tarot trump: its number top and bottom, and a little scene between two rules. */
function tarot(f, n) {
    return f.mats.canvas(`card-tarot-${n}`, 350, 256, ctx => {
        const w = 256, h = 350, hue = (n * 47) % 360, word = ROMAN[n];
        f.cardUpright(ctx); paper(ctx, w, h);
        const end = () => {
            ctx.fillStyle = INK; ctx.textAlign = 'left'; ctx.textBaseline = 'top'; ctx.font = `800 ${word.length > 4 ? 40 : 52}px Georgia, serif`; ctx.fillText(word, 12, 10);
            ctx.fillStyle = `hsl(${hue}, 45%, 82%)`; ctx.fillRect(28, 74, w - 56, h / 2 - 78);
            ctx.fillStyle = `hsl(${hue}, 45%, 38%)`; ctx.beginPath(); ctx.moveTo(28, h / 2 - 6);
            for (let k = 0; k <= 8; k++) ctx.lineTo(28 + k * 25, h / 2 - 22 - ((n * 13 + k * 29) % 34)); ctx.lineTo(w - 28, h / 2 - 6); ctx.fill();
            ctx.fillStyle = '#e5b32c'; ctx.beginPath(); ctx.arc(60 + (n * 31) % 136, 102, 14, 0, 7); ctx.fill();
        };
        end(); ctx.save(); ctx.translate(w, h); ctx.rotate(Math.PI); end(); ctx.restore();
        ctx.strokeStyle = INK; ctx.lineWidth = 3; ctx.strokeRect(28, 74, w - 56, h - 148); ctx.beginPath(); ctx.moveTo(28, h / 2); ctx.lineTo(w - 28, h / 2); ctx.stroke();
    }, { gloss: 0.35 });
}
