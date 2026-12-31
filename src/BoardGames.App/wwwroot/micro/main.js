if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { best, keep } from '../handhelds/scores.js';
import { beep, muted, setMuted } from '../handhelds/beeps.js';
import { mountArcadeGuide } from '../handhelds/guide.js';

const $ = (s) => document.querySelector(s);
const wanted = new URLSearchParams(location.search).get('game');
const def = GAMES.find((g) => g.id === wanted) ?? GAMES[0];

let mode = 'a';
let game = null;
let raf = null;
let lastTs = 0;

function say(t) { $('#status').textContent = t; }

function sync() {
    if (game?.over && game.score > 0) keep(def.id, mode, game.score);
    $('#stat-score').textContent = `${game?.scoreLabel ?? 'Score'} ${game?.score ?? 0}`;
    $('#stat-round').textContent = game?.roundLabel ?? 'Ready';
    $('#stat-best').textContent = `Best ${best(def.id, mode)}`;
    $('#mode-a').setAttribute('aria-pressed', String(mode === 'a'));
    $('#mode-b').setAttribute('aria-pressed', String(mode === 'b'));
    $('#sound').textContent = muted() ? '🔇 Sound off' : '🔊 Sound on';
    if (game?.message) say(game.message);
}

function start(nextMode = mode) {
    if (raf) { cancelAnimationFrame(raf); raf = null; }
    mode = nextMode;
    game = def.create({ mode });
    lastTs = 0;
    const stage = $('#stage');
    if (game.mount) {
        game.mount(stage, { onChange: () => { sync(); }, beep });
        sync();
        return;
    }
    stage.innerHTML = '';
    const canvas = document.createElement('canvas');
    canvas.width = 480; canvas.height = 380;
    stage.appendChild(canvas);
    const ctx = canvas.getContext('2d');
    const loop = (ts) => {
        if (!lastTs) lastTs = ts;
        const dt = Math.min(0.04, (ts - lastTs) / 1000); lastTs = ts;
        game.tick(dt);
        if (game.sounds?.length) {
            for (const s of game.sounds.splice(0)) beep(s === 'hit' ? 660 : s === 'score' ? 880 : 240, 0.04);
        }
        game.draw(ctx, canvas.width, canvas.height);
        sync();
        raf = requestAnimationFrame(loop);
    };
    raf = requestAnimationFrame(loop);
}

function sendDir(dir, down = true) {
    if (game?.hold) game.hold(dir, down);
    else if (down && game?.key) { game.key(dir); if (game.mount) game.mount($('#stage'), { onChange: sync, beep }); sync(); }
}

function setup() {
    document.title = def.name;
    $('#name').textContent = def.name;
    $('#tagline').textContent = def.tagline;
    $('#mode-a').textContent = def.games.a;
    $('#mode-b').textContent = def.games.b;
    $('#controls').textContent = def.controls;
    $('#about').textContent = def.about;
    const how = $('#how');
    how.innerHTML = '';
    for (const line of def.how) {
        const li = document.createElement('li');
        li.textContent = line;
        how.appendChild(li);
    }
    $('#mode-a').addEventListener('click', () => start('a'));
    $('#mode-b').addEventListener('click', () => start('b'));
    $('#new-game').addEventListener('click', () => start(mode));
    $('#sound').addEventListener('click', () => { setMuted(!muted()); sync(); });

    const map = [['#k-left', 'left'], ['#k-up', 'up'], ['#k-down', 'down'], ['#k-right', 'right'], ['#k-act', 'act']];
    for (const [sel, dir] of map) {
        const el = $(sel);
        el.addEventListener('pointerdown', (e) => { e.preventDefault(); sendDir(dir, true); });
        el.addEventListener('pointerup', () => sendDir(dir, false));
        el.addEventListener('pointerleave', () => sendDir(dir, false));
    }

    window.addEventListener('keydown', (e) => {
        const k = e.key.toLowerCase();
        if (def.id === 'paddle-pong' && mode === 'b') {
            if (k === 'w') { e.preventDefault(); sendDir('up', true); return; }
            if (k === 's') { e.preventDefault(); sendDir('down', true); return; }
            if (k === 'arrowup') { e.preventDefault(); sendDir('p2up', true); return; }
            if (k === 'arrowdown') { e.preventDefault(); sendDir('p2down', true); return; }
        }
        if (k === 'arrowleft' || k === 'a') { e.preventDefault(); sendDir('left', true); }
        else if (k === 'arrowright' || k === 'd') { e.preventDefault(); sendDir('right', true); }
        else if (k === 'arrowup' || k === 'w') { e.preventDefault(); sendDir('up', true); }
        else if (k === 'arrowdown' || k === 's') { e.preventDefault(); sendDir('down', true); }
        else if (k === ' ') { e.preventDefault(); sendDir('act', true); }
    });
    window.addEventListener('keyup', (e) => {
        const k = e.key.toLowerCase();
        if (def.id === 'paddle-pong' && mode === 'b') {
            if (k === 'w') { sendDir('up', false); return; }
            if (k === 's') { sendDir('down', false); return; }
            if (k === 'arrowup') { sendDir('p2up', false); return; }
            if (k === 'arrowdown') { sendDir('p2down', false); return; }
        }
        if (k === 'arrowleft' || k === 'a') sendDir('left', false);
        else if (k === 'arrowright' || k === 'd') sendDir('right', false);
        else if (k === 'arrowup' || k === 'w') sendDir('up', false);
        else if (k === 'arrowdown' || k === 's') sendDir('down', false);
        else if (k === ' ') sendDir('act', false);
    });

    start('a');
    mountArcadeGuide(def.id, $('.notes'));
}

setup();
