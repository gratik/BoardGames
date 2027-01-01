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
let view3d = null;
let mount3dToken = 0;
let audioCtx = null;

function playTone(freq = 680, dur = 0.09) {
    if (muted()) return;
    try {
        audioCtx = audioCtx || new (window.AudioContext || window.webkitAudioContext)();
        const t = audioCtx.currentTime;
        const o = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        o.type = 'sine';
        o.frequency.setValueAtTime(freq, t);
        g.gain.setValueAtTime(0.001, t);
        g.gain.linearRampToValueAtTime(0.11, t + 0.01);
        g.gain.exponentialRampToValueAtTime(0.001, t + dur);
        o.connect(g).connect(audioCtx.destination);
        o.start(t); o.stop(t + dur + 0.02);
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
        const wrap = $('#stage').querySelector('.sc-html-wrap') ?? $('#stage');
        game.mount(wrap, { onChange: sync, redraw, playTone });
    }
    sync();
}

const LOADERS = {
    'cuneiform-clay': (host) => import('./tablet3d.js').then((m) => m.mountTablet3D(host)),
};

function start(nextMode = mode) {
    if (raf) { cancelAnimationFrame(raf); raf = null; }
    dispose3d();
    mode = nextMode;
    game = def.create({ mode });
    const stage = $('#stage');
    stage.innerHTML = '';
    const htmlWrap = document.createElement('div');
    htmlWrap.className = 'sc-html-wrap';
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
        const loop = () => {
            if (view3d) view3d.render(game);
            raf = requestAnimationFrame(loop);
        };
        raf = requestAnimationFrame(loop);
    }).catch(() => { /* graceful 2D fallback */ });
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
        if (e.target?.closest?.('input, textarea, select')) return;
        const k = e.key.toLowerCase();
        if (k === 'v' && view3d) $('#btn-cam').textContent = `🎥 ${view3d.cycleCamera()}`;
        if (typeof game?.keySymbol === 'function') {
            if (k === 'f' || k === '.') { playTone(720, 0.08); game.keySymbol('·'); redraw(); }
            else if (k === 'j' || k === '-') { playTone(720, 0.22); game.keySymbol('—'); redraw(); }
        }
    });
    start('a');
    mountArcadeGuide(def.id, $('.notes'));
}

setup();
