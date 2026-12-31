if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { playChime } from '../electromech/chimes.js';
import { best, keep } from '../handhelds/scores.js';
import { muted, setMuted } from '../handhelds/beeps.js';
import { mountArcadeGuide } from '../handhelds/guide.js';

const $ = (s) => document.querySelector(s);
const wanted = new URLSearchParams(location.search).get('game');
const def = GAMES.find((g) => g.id === wanted) ?? GAMES[0];

const canvas = $('#screen');
const ctx = canvas.getContext('2d');
let mode = 'a';
let game = null;
let drag = null;
let lastTs = 0;

function say(t) { $('#status').textContent = t; }

function refresh() {
    if (game?.over && game.score > 0) keep(def.id, mode, game.score);
    $('#stat-score').textContent = `${game?.scoreLabel ?? 'Score'} ${game?.score ?? 0}`;
    $('#stat-round').textContent = game?.roundLabel ?? 'Ready';
    $('#stat-best').textContent = `Best ${best(def.id, mode)}`;
    $('#mode-a').setAttribute('aria-pressed', String(mode === 'a'));
    $('#mode-b').setAttribute('aria-pressed', String(mode === 'b'));
    $('#sound').textContent = muted() ? '🔇 Sound off' : '🔊 Sound on';
}

function start(nextMode = mode) {
    mode = nextMode;
    game = def.create({ mode });
    drag = null;
    say(game.message ?? 'Ready!');
    refresh();
}

function pt(e) {
    const r = canvas.getBoundingClientRect();
    return [((e.clientX - r.left) / r.width) * canvas.width, ((e.clientY - r.top) / r.height) * canvas.height];
}

function frame(ts) {
    if (!lastTs) lastTs = ts;
    const dt = Math.min(0.04, (ts - lastTs) / 1000);
    lastTs = ts;
    if (game) {
        game.tick(dt);
        if (game.sounds?.length) for (const s of game.sounds.splice(0)) playChime(s);
        game.draw(ctx, canvas.width, canvas.height, drag);
        if (game.message) say(game.message);
        refresh();
    }
    requestAnimationFrame(frame);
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
    $('#sound').addEventListener('click', () => { setMuted(!muted()); refresh(); });

    canvas.addEventListener('pointerdown', (e) => {
        if (!game || game.over) return;
        e.preventDefault();
        const [x, y] = pt(e);
        if (game.tap) { game.tap(x, y); return; }
        canvas.setPointerCapture(e.pointerId);
        drag = { sx: x, sy: y, x, y };
    });
    canvas.addEventListener('pointermove', (e) => {
        const [x, y] = pt(e);
        if (game?.movePointer) game.movePointer(x, y);
        if (drag) { drag.x = x; drag.y = y; }
    });
    canvas.addEventListener('pointerup', (e) => {
        if (!drag) return;
        const [x, y] = pt(e);
        const d = drag; drag = null;
        const dx = d.sx - x, dy = d.sy - y;
        if (Math.hypot(dx, dy) > 8) game.shoot?.(d.sx, d.sy, dx, dy);
    });
    canvas.addEventListener('pointercancel', () => { drag = null; });
    window.addEventListener('keydown', (e) => {
        if (e.key === ' ' && game?.tap) { e.preventDefault(); game.tap(260, 260); }
    });

    start('a');
    mountArcadeGuide(def.id, $('.notes'));
    requestAnimationFrame(frame);
}

setup();
