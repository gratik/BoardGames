if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { best, keep } from '../handhelds/scores.js';
import { muted, setMuted } from '../handhelds/beeps.js';
import { mountArcadeGuide } from '../handhelds/guide.js';

const $ = (s) => document.querySelector(s);
const wanted = new URLSearchParams(location.search).get('game');
const def = GAMES.find((g) => g.id === wanted) ?? GAMES[0];

let mode = 'a';
let game = null;
let raf = null;
let last = 0;
let view3d = null;
let mount3dToken = 0;
let audioCtx = null;

function playTick(freq = 920, dur = 0.04) {
    if (muted()) return;
    try {
        audioCtx = audioCtx || new (window.AudioContext || window.webkitAudioContext)();
        const t = audioCtx.currentTime;
        const o = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        o.type = 'square';
        o.frequency.setValueAtTime(freq, t);
        g.gain.setValueAtTime(0.001, t);
        g.gain.linearRampToValueAtTime(0.07, t + 0.005);
        g.gain.exponentialRampToValueAtTime(0.001, t + dur);
        o.connect(g).connect(audioCtx.destination);
        o.start(t); o.stop(t + dur + 0.01);
    } catch { /* ignore */ }
}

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

function dispose3d() {
    mount3dToken++;
    if (view3d) { view3d.dispose(); view3d = null; }
    const cb = $('#btn-cam'); if (cb) cb.hidden = true;
}

function redraw() {
    if (game?.mount) {
        const wrap = $('#stage').querySelector('.ck-html-wrap') ?? $('#stage');
        game.mount(wrap, { onChange: sync, redraw, playTick });
    }
    sync();
}

const LOADERS = {
    'sundial-arc': (host) => import('./sundial3d.js').then((m) => m.mountSundial3D(host)),
};

function start(nextMode = mode) {
    if (raf) { cancelAnimationFrame(raf); raf = null; }
    dispose3d();
    mode = nextMode;
    game = def.create({ mode });
    const stage = $('#stage');
    stage.innerHTML = '';
    const htmlWrap = document.createElement('div');
    htmlWrap.className = 'ck-html-wrap';
    htmlWrap.style.cssText = 'display:grid;place-items:center;gap:0.75rem;width:100%;';
    stage.appendChild(htmlWrap);
    redraw();

    const token = ++mount3dToken;
    LOADERS[def.id]?.(stage).then((r) => {
        if (token !== mount3dToken) { r.dispose(); return; }
        view3d = r;
        const cb = $('#btn-cam');
        cb.hidden = false;
        cb.textContent = `🎥 ${view3d.cameraName}`;
    }).catch(() => { /* Graceful 2D fallback */ });

    last = performance.now();
    const tick = (now) => {
        const dt = Math.min(0.08, Math.max(0, (now - last) / 1000));
        last = now;
        if (game?.step) {
            const changed = game.step(dt, playTick);
            if (changed) redraw();
            else sync();
        }
        if (view3d) view3d.render(game);
        const pend = document.getElementById('ck-pend');
        if (pend && typeof game?.angle === 'number') {
            const rad = (game.angle * Math.PI) / 180;
            pend.setAttribute('x2', (90 + Math.sin(rad) * 108).toFixed(1));
            pend.setAttribute('y2', (152 - Math.cos(rad) * 108).toFixed(1));
            const wt = document.getElementById('ck-wt');
            if (wt) {
                wt.setAttribute('x', (90 + Math.sin(rad) * 76 - 9).toFixed(1));
                wt.setAttribute('y', (152 - Math.cos(rad) * 76 - 7).toFixed(1));
            }
        }
        raf = requestAnimationFrame(tick);
    };
    raf = requestAnimationFrame(tick);
}

function setup() {
    document.title = def.name;
    $('#name').textContent = def.name;
    $('#tagline').textContent = def.tagline;
    $('#mode-a').textContent = def.games.a;
    $('#mode-b').textContent = def.games.b;
    $('#controls').textContent = def.controls;
    $('#about').textContent = def.about;
    const how = $('#how'); how.innerHTML = '';
    for (const line of def.how) { const li = document.createElement('li'); li.textContent = line; how.appendChild(li); }
    $('#mode-a').addEventListener('click', () => start('a'));
    $('#mode-b').addEventListener('click', () => start('b'));
    $('#new-game').addEventListener('click', () => start(mode));
    $('#btn-cam').addEventListener('click', () => { if (view3d) $('#btn-cam').textContent = `🎥 ${view3d.cycleCamera()}`; });
    $('#sound').addEventListener('click', () => { setMuted(!muted()); sync(); });
    window.addEventListener('keydown', (e) => {
        if (e.key.toLowerCase() === 'v' && view3d) $('#btn-cam').textContent = `🎥 ${view3d.cycleCamera()}`;
    });
    start('a');
    mountArcadeGuide(def.id, $('.notes'));
}

setup();
