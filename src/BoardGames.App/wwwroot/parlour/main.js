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
let view3d = null;

function say(text) { $('#status').textContent = text; }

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
    say(game.prompt ?? 'Drag back and release to flick!');
    refresh();
}

function pt(e) {
    const r = $('.pl-stage').getBoundingClientRect();
    return [((e.clientX - r.left) / r.width) * canvas.width, ((e.clientY - r.top) / r.height) * canvas.height];
}

function frame(ts) {
    if (!lastTs) lastTs = ts;
    const dt = Math.min(0.04, (ts - lastTs) / 1000);
    lastTs = ts;
    if (game) {
        game.tick(dt);
        if (game.sounds?.length) {
            for (const s of game.sounds.splice(0)) playChime(s);
        }
        if (view3d) view3d.render(game);
        else game.draw(ctx, canvas.width, canvas.height, drag);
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

    const stage = $('.pl-stage');
    stage.addEventListener('pointerdown', (e) => {
        if (!game || game.over || e.target.closest('button')) return;
        e.preventDefault();
        stage.setPointerCapture(e.pointerId);
        const [x, y] = pt(e);
        drag = { sx: x, sy: y, x, y };
    });
    stage.addEventListener('pointermove', (e) => {
        if (!drag) return;
        const [x, y] = pt(e);
        drag.x = x; drag.y = y;
    });
    stage.addEventListener('pointerup', (e) => {
        if (!drag) return;
        const [x, y] = pt(e);
        const dx = drag.sx - x;
        const dy = drag.sy - y;
        const d = drag;
        drag = null;
        if (Math.hypot(dx, dy) > 8) game.shoot(d.sx, d.sy, dx, dy);
    });
    stage.addEventListener('pointercancel', () => { drag = null; });

    const loaders = {
        'crokinole': () => import('./crokinole3d.js').then((m) => m.mountCrokinole3D(stage)),
        'shove-hapenny': () => import('./shovehapenny3d.js').then((m) => m.mountShove3D(stage)),
        'table-shuffleboard': () => import('./shuffleboard3d.js').then((m) => m.mountShuffle3D(stage)),
        'kubb-table': () => import('./kubb3d.js').then((m) => m.mountKubb3D(stage)),
        'tiddlywinks': () => import('./tiddlywinks3d.js').then((m) => m.mountTiddly3D(stage)),
    };
    const load = loaders[def.id]?.();
    if (load) {
        load.then((r) => {
            view3d = r;
            canvas.hidden = true;
            window.dispatchEvent(new Event('resize'));
            const cb = $('#btn-cam');
            cb.hidden = false;
            cb.textContent = `🎥 ${view3d.cameraName}`;
            cb.addEventListener('click', () => { cb.textContent = `🎥 ${view3d.cycleCamera()}`; });
        }).catch(() => { /* Graceful 2D canvas fallback */ });
    }
    window.addEventListener('keydown', (e) => {
        if (e.key.toLowerCase() === 'v' && view3d) $('#btn-cam').textContent = `🎥 ${view3d.cycleCamera()}`;
    });

    start('a');
    mountArcadeGuide(def.id, $('.notes'));
    requestAnimationFrame(frame);
}

setup();
