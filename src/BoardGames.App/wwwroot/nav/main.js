import { GAMES } from './games.js';

const params = new URLSearchParams(location.search);
const wanted = params.get('game');
const gameDef = GAMES.find((g) => g.id === wanted) ?? GAMES[0];
const bestKey = `nv_best_${gameDef.id}`;

let mode = 'a';
let state = null;
let soundOn = true;
let audioCtx = null;
let rafId = null;
let lastTs = 0;
let view3d = null;
let mount3dToken = 0;

function readBest() {
    try { return Number(localStorage.getItem(bestKey) || '0'); } catch { return 0; }
}
function saveBest(val) {
    try { if (val > readBest()) localStorage.setItem(bestKey, String(val)); } catch { /* ignore */ }
}
function beep(freq = 640, dur = 0.05) {
    if (!soundOn) return;
    try {
        audioCtx = audioCtx || new (window.AudioContext || window.webkitAudioContext)();
        const o = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        o.type = 'sine';
        o.frequency.value = freq;
        g.gain.setValueAtTime(0.08, audioCtx.currentTime);
        g.gain.exponentialRampToValueAtTime(0.001, audioCtx.currentTime + dur);
        o.connect(g).connect(audioCtx.destination);
        o.start();
        o.stop(audioCtx.currentTime + dur);
    } catch { /* ignore */ }
}

const nameEl = document.getElementById('name');
const taglineEl = document.getElementById('tagline');
const howEl = document.getElementById('how');
const controlsEl = document.getElementById('controls');
const aboutEl = document.getElementById('about');
const scoreEl = document.getElementById('stat-score');
const roundEl = document.getElementById('stat-round');
const bestEl = document.getElementById('stat-best');
const statusEl = document.getElementById('status');
const stageEl = document.getElementById('stage');
const modeA = document.getElementById('mode-a');
const modeB = document.getElementById('mode-b');
const newBtn = document.getElementById('new-game');
const camBtn = document.getElementById('btn-cam');
const soundBtn = document.getElementById('sound');

document.title = `${gameDef.name} · Nautical & Aviation Instruments`;
nameEl.textContent = gameDef.name;
taglineEl.textContent = gameDef.tagline;
howEl.innerHTML = gameDef.how.map((line) => `<li>${line}</li>`).join('');
controlsEl.textContent = gameDef.controls;
aboutEl.textContent = gameDef.about;
modeA.textContent = gameDef.games.a;
modeB.textContent = gameDef.games.b;

function syncHud() {
    if (!state) return;
    scoreEl.textContent = `${state.scoreLabel || 'Score'} ${state.score}`;
    roundEl.textContent = state.roundLabel || '';
    if (state.score > readBest()) saveBest(state.score);
    bestEl.textContent = `Best ${readBest()}`;
    statusEl.textContent = state.message || '';
    modeA.classList.toggle('is-active', mode === 'a');
    modeB.classList.toggle('is-active', mode === 'b');
}

function redraw() {
    if (!state) return;
    if (typeof state.mount === 'function') state.mount(stageEl, { onChange: syncHud, redraw, beep });
    syncHud();
}

function stopLoop() {
    if (rafId !== null) { cancelAnimationFrame(rafId); rafId = null; }
}

function dispose3d() {
    mount3dToken++;
    if (view3d) { view3d.dispose(); view3d = null; }
    camBtn.hidden = true;
}

const LOADERS = {
    'compass-rose': (host) => import('./compass-rose3d.js').then((m) => m.mountCompassRose3D(host)),
    'sonar-ping': (host) => import('./sonar-ping3d.js').then((m) => m.mountSonarPing3D(host, (idx) => {
        const c = state?.contacts?.[idx];
        if (c && state.click) { beep(state.click(c.x, c.y) ? 880 : 240, 0.05); syncHud(); }
    })),
    'tide-clock': (host) => import('./tide-clock3d.js').then((m) => m.mountTideClock3D(host)),
    'horizon-gauge': (host) => import('./horizon-gauge3d.js').then((m) => m.mountHorizonGauge3D(host)),
};

function startGame(nextMode = mode) {
    stopLoop();
    dispose3d();
    if (state?.stop) state.stop();
    mode = nextMode;
    state = gameDef.create({ mode });
    stageEl.innerHTML = '';

    const canvas = document.createElement('canvas');
    canvas.width = 480;
    canvas.height = 360;
    const ctx = canvas.getContext('2d');

    if (typeof state.draw === 'function') {
        stageEl.appendChild(canvas);
        canvas.addEventListener('click', (e) => {
            if (typeof state.click === 'function') {
                const r = canvas.getBoundingClientRect();
                state.click(((e.clientX - r.left) / r.width) * canvas.width, ((e.clientY - r.top) / r.height) * canvas.height);
            } else if (typeof state.act === 'function') {
                state.act();
            }
            beep(700, 0.05);
            syncHud();
        });
        if (typeof state.mountControls === 'function') state.mountControls(stageEl, { onChange: syncHud, beep });
    } else {
        redraw();
    }

    const token = ++mount3dToken;
    LOADERS[gameDef.id]?.(stageEl).then((r) => {
        if (token !== mount3dToken) { r.dispose(); return; }
        view3d = r;
        canvas.hidden = true;
        if (gameDef.id === 'tide-clock') {
            stageEl.querySelector('.claw3d-canvas')?.addEventListener('click', () => {
                if (state?.act) { state.act(); beep(820, 0.05); syncHud(); }
            });
        }
        camBtn.hidden = false;
        camBtn.textContent = `🎥 ${view3d.cameraName}`;
    }).catch(() => { /* Graceful 2D fallback */ });

    lastTs = performance.now();
    const frame = (ts) => {
        const dt = Math.min(0.05, Math.max(0.001, (ts - lastTs) / 1000));
        lastTs = ts;
        if (typeof state?.tick === 'function') state.tick(dt);
        if (view3d) view3d.render(state);
        else if (typeof state?.draw === 'function') state.draw(ctx, canvas.width, canvas.height);
        syncHud();
        rafId = requestAnimationFrame(frame);
    };
    rafId = requestAnimationFrame(frame);
    syncHud();
}

modeA.addEventListener('click', () => startGame('a'));
modeB.addEventListener('click', () => startGame('b'));
newBtn.addEventListener('click', () => startGame(mode));
camBtn.addEventListener('click', () => {
    if (view3d) camBtn.textContent = `🎥 ${view3d.cycleCamera()}`;
});
soundBtn.addEventListener('click', () => {
    soundOn = !soundOn;
    soundBtn.textContent = soundOn ? 'Sound' : 'Muted';
});

window.addEventListener('keydown', (e) => {
    if (e.code === 'ArrowLeft' && typeof state?.steer === 'function') { e.preventDefault(); state.steer(-1); }
    else if (e.code === 'ArrowRight' && typeof state?.steer === 'function') { e.preventDefault(); state.steer(1); }
    else if (e.code === 'Space' && typeof state?.act === 'function') { e.preventDefault(); state.act(); beep(760, 0.05); syncHud(); }
    else if (e.key.toLowerCase() === 'v' && view3d) camBtn.textContent = `🎥 ${view3d.cycleCamera()}`;
});

startGame('a');
