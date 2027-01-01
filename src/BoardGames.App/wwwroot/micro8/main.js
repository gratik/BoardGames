if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { SYSTEMS, SYSTEM_BY_ID } from './systems.js';
import { best, keep } from '../handhelds/scores.js';
import { muted, setMuted } from '../handhelds/beeps.js';
import { mountArcadeGuide } from '../handhelds/guide.js';

const $ = (s) => document.querySelector(s);
const wanted = new URLSearchParams(location.search).get('game');
let def = GAMES.find((g) => g.id === wanted) ?? GAMES[0];

let mode = 'a';
let game = null;
let raf = null;
let last = 0;
let view3d = null;
let mount3dToken = 0;
let audioCtx = null;

function playBeep(freq = 440, dur = 0.06, type = 'square') {
    if (muted()) return;
    try {
        audioCtx = audioCtx || new (window.AudioContext || window.webkitAudioContext)();
        const t = audioCtx.currentTime;
        const o = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        o.type = type;
        o.frequency.setValueAtTime(freq, t);
        g.gain.setValueAtTime(0.001, t);
        g.gain.linearRampToValueAtTime(0.06, t + 0.006);
        g.gain.exponentialRampToValueAtTime(0.001, t + dur);
        o.connect(g).connect(audioCtx.destination);
        o.start(t); o.stop(t + dur + 0.01);
    } catch { /* ignore */ }
}

function sync() {
    if (game?.over && game.score > 0) keep(def.id, mode, game.score);
    $('#stat-score').textContent = `${game?.scoreLabel ?? 'Score'} ${game?.score ?? 0}`;
    $('#stat-round').textContent = game?.roundLabel ?? 'Ready';
    $('#stat-best').textContent = `Best ${best(def.id, mode)}`;
    $('#mode-a').setAttribute('aria-pressed', String(mode === 'a'));
    $('#mode-b').setAttribute('aria-pressed', String(mode === 'b'));
    $('#sound').textContent = muted() ? '🔇 Sound off' : '🔊 Sound on';
    if (game?.message) $('#status').textContent = game.message;
}

function renderSystemMeta() {
    const sys = SYSTEM_BY_ID[def.system] ?? SYSTEMS[0];
    document.documentElement.style.setProperty('--m8-accent', sys.accent);
    document.title = `${def.name} · ${sys.shortName} Museum`;
    $('#sys-kicker').textContent = `${sys.year} · ${sys.maker.toUpperCase()}`;
    $('#name').textContent = def.name;
    $('#tagline').textContent = def.tagline;
    $('#mode-a').textContent = def.games.a;
    $('#mode-b').textContent = def.games.b;
    $('#controls').textContent = def.controls;
    $('#about').textContent = def.about;
    const how = $('#how'); how.innerHTML = '';
    for (const line of def.how) { const li = document.createElement('li'); li.textContent = line; how.appendChild(li); }

    $('#hist-title').textContent = `${sys.name} (${sys.year}) — Original System History`;
    $('#hist-body').textContent = sys.history;
    $('#hist-legacy').textContent = `Legacy: ${sys.legacy}`;
    const specs = $('#hist-specs'); specs.innerHTML = '';
    for (const [k, v] of [['CPU', sys.cpu], ['RAM', sys.ram], ['Display', sys.display], ['Sound', sys.sound], ['Storage', sys.storage]]) {
        const d = document.createElement('div');
        d.innerHTML = `<dt>${k}</dt><dd>${v}</dd>`;
        specs.appendChild(d);
    }
    const roster = $('#hist-roster'); roster.innerHTML = '';
    for (const title of sys.planned) {
        const li = document.createElement('li'); li.textContent = title; roster.appendChild(li);
    }
    document.querySelectorAll('.m8-tab').forEach((b) => {
        b.classList.toggle('is-active', b.dataset.sys === sys.id);
    });
}

function dispose3d() {
    mount3dToken++;
    if (view3d) { view3d.dispose(); view3d = null; }
    const cb = $('#btn-cam'); if (cb) cb.hidden = true;
}

function load3dModel() {
    dispose3d();
    const host = $('#stage-3d');
    host.innerHTML = '';
    const token = ++mount3dToken;
    import('./micro3d.js').then((m) => m.mountMicro3D(host, def.system, `/images/previews/handhelds/${def.id}.webp`)).then((r) => {
        if (token !== mount3dToken) { r.dispose(); return; }
        view3d = r;
        const cb = $('#btn-cam');
        cb.hidden = false;
        cb.textContent = `🎥 ${view3d.cameraName}`;
    }).catch(() => {
        host.innerHTML = '<p style="padding:2rem;text-align:center;color:#94a3b8;">3D hardware view unavailable in this browser.</p>';
    });
}

function start(nextMode = mode) {
    if (raf) { cancelAnimationFrame(raf); raf = null; }
    mode = nextMode;
    game = def.create({ mode });
    const stage = $('#stage');
    stage.innerHTML = '';
    if (game?.mount) game.mount(stage, { onChange: sync, playBeep });
    sync();
    last = performance.now();
    const loop = (now) => {
        const dt = Math.min(0.06, Math.max(0, (now - last) / 1000));
        last = now;
        if (game?.step) game.step(dt, playBeep);
        if (game?.draw) game.draw();
        sync();
        raf = requestAnimationFrame(loop);
    };
    raf = requestAnimationFrame(loop);
}

function switchSystem(gameId) {
    const next = GAMES.find((g) => g.id === gameId);
    if (!next) return;
    def = next;
    renderSystemMeta();
    load3dModel();
    start('a');
    document.querySelector('.arcade-guide')?.remove();
    mountArcadeGuide(def.id, $('.notes'));
}

function setup() {
    const tabs = $('#sys-tabs');
    for (const sys of SYSTEMS) {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'm8-tab'; b.dataset.sys = sys.id;
        b.textContent = `${sys.shortName} (${sys.year})`;
        b.addEventListener('click', () => switchSystem(sys.flagship));
        tabs.appendChild(b);
    }
    $('#mode-a').addEventListener('click', () => start('a'));
    $('#mode-b').addEventListener('click', () => start('b'));
    $('#new-game').addEventListener('click', () => start(mode));
    $('#btn-cam').addEventListener('click', () => { if (view3d) $('#btn-cam').textContent = `🎥 ${view3d.cycleCamera()}`; });
    $('#sound').addEventListener('click', () => { setMuted(!muted()); sync(); });
    window.addEventListener('keydown', (e) => {
        if (['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', ' '].includes(e.key)) {
            if (!e.target?.closest?.('input,textarea,select,button')) e.preventDefault();
            game?.key?.(e.key, playBeep);
        }
        if (e.key.toLowerCase() === 'v' && view3d) $('#btn-cam').textContent = `🎥 ${view3d.cycleCamera()}`;
    });
    renderSystemMeta();
    load3dModel();
    start('a');
    mountArcadeGuide(def.id, $('.notes'));
}

setup();
