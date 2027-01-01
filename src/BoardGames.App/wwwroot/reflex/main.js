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
let view3d = null;
let mount3dToken = 0;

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

function redraw() {
    if (game?.mount) game.mount($('#stage'), { onChange: () => { sync(); }, redraw, beep });
    sync();
}

function dispose3d() {
    mount3dToken++;
    if (view3d) { view3d.dispose(); view3d = null; }
    const cb = $('#btn-cam'); if (cb) cb.hidden = true;
}

const LOADERS = {
    'whirl-stop': (host) => import('./whirl-stop3d.js').then((m) => m.mountWhirlStop3D(host)),
    'stack-tower': (host) => import('./stack-tower3d.js').then((m) => m.mountStackTower3D(host)),
};

function start(nextMode = mode) {
    game?.stop?.();
    if (raf) { cancelAnimationFrame(raf); raf = null; }
    dispose3d();
    mode = nextMode;
    game = def.create({ mode });
    if (game.draw) {
        const stage = $('#stage');
        stage.innerHTML = '';
        const canvas = document.createElement('canvas');
        canvas.width = 480; canvas.height = 360;
        stage.appendChild(canvas);
        const ctx = canvas.getContext('2d');
        canvas.addEventListener('pointerdown', (e) => { e.preventDefault(); game.act?.(); sync(); });

        const token = ++mount3dToken;
        LOADERS[def.id]?.(stage).then((r) => {
            if (token !== mount3dToken) { r.dispose(); return; }
            view3d = r;
            canvas.hidden = true;
            stage.querySelector('.claw3d-canvas')?.addEventListener('pointerdown', (e) => { e.preventDefault(); game.act?.(); sync(); });
            const cb = $('#btn-cam');
            cb.hidden = false;
            cb.textContent = `🎥 ${view3d.cameraName}`;
        }).catch(() => { /* Graceful 2D fallback */ });

        let last = 0;
        const loop = (ts) => {
            if (!last) last = ts;
            const dt = Math.min(0.04, (ts - last) / 1000); last = ts;
            game.tick(dt);
            if (game.sounds?.length) for (const s of game.sounds.splice(0)) beep(s === 'hit' ? 760 : s === 'miss' ? 220 : 520, 0.05);
            if (view3d) view3d.render(game);
            else game.draw(ctx, canvas.width, canvas.height);
            sync();
            raf = requestAnimationFrame(loop);
        };
        raf = requestAnimationFrame(loop);
    } else {
        redraw();
    }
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
    $('#btn-cam').addEventListener('click', () => {
        if (view3d) $('#btn-cam').textContent = `🎥 ${view3d.cycleCamera()}`;
    });
    $('#sound').addEventListener('click', () => { setMuted(!muted()); sync(); });
    window.addEventListener('keydown', (e) => {
        if (e.key === ' ' && game?.act) { e.preventDefault(); game.act(); sync(); }
        else if (e.key.toLowerCase() === 'v' && view3d) $('#btn-cam').textContent = `🎥 ${view3d.cycleCamera()}`;
    });
    start('a');
    mountArcadeGuide(def.id, $('.notes'));
}

setup();
