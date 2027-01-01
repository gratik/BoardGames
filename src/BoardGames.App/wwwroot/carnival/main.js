import { GAMES } from './games.js';

const params = new URLSearchParams(location.search);
const wanted = params.get('game');
const gameDef = GAMES.find((g) => g.id === wanted) ?? GAMES[0];
const bestKey = `cv_best_${gameDef.id}`;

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
        o.type = 'triangle';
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

document.title = `${gameDef.name} · Retro Boardwalk Carnival`;
nameEl.textContent = gameDef.name;
taglineEl.textContent = gameDef.tagline;
howEl.innerHTML = gameDef.how.map((line) => `<li>${line}</li>`).join('');
controlsEl.textContent = gameDef.controls;
aboutEl.textContent = gameDef.about;
modeA.textContent = gameDef.games.a;
modeB.textContent = gameDef.games.b;

function syncHud() {
    if (!state) return;
    scoreEl.textContent = `${state.scoreLabel || 'Tickets'} ${state.score}`;
    roundEl.textContent = state.roundLabel || '';
    if (state.score > readBest()) saveBest(state.score);
    bestEl.textContent = `Best ${readBest()}`;
    statusEl.textContent = state.message || '';
    modeA.classList.toggle('is-active', mode === 'a');
    modeB.classList.toggle('is-active', mode === 'b');
}

function redraw() {
    if (!state) return;
    if (typeof state.mount === 'function') {
        const ctrlWrap = stageEl.querySelector('.cv-html-wrap') ?? stageEl;
        state.mount(ctrlWrap, { onChange: syncHud, redraw, beep });
    }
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
    'duck-pond': (host) => import('./duck-pond3d.js').then((m) => m.mountDuckPond3D(host, (idx) => {
        if (state?.pickDuck(idx)) { beep(840, 0.05); syncHud(); }
    })),
    'balloon-dart': (host) => import('./balloon-dart3d.js').then((m) => m.mountBalloonDart3D(host, (idx) => {
        const b = state?.balloons?.[idx];
        if (!b || state.over) return;
        const bx = b.x + Math.sin(state.t * 2 + b.y) * state.sway;
        beep(state.throwAt(bx, b.y) ? 880 : 260, 0.05);
        syncHud();
    })),
    'high-striker': (host) => import('./high-striker3d.js').then((m) => m.mountHighStriker3D(host)),
    'shell-shuffle': (host) => import('./shell-shuffle3d.js').then((m) => m.mountShellShuffle3D(host, (idx) => {
        if (state?.phase === 'guess') { beep(state.pick(idx) ? 880 : 220, 0.06); syncHud(); redraw(); }
    })),
    'coin-toss': (host) => import('./coin-toss3d.js').then((m) => m.mountCoinToss3D(host, (x, y) => {
        if (!state || state.over) return;
        beep(state.toss(x, y) > 0 ? 840 : 240, 0.05);
        syncHud();
    })),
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
    const htmlWrap = document.createElement('div');
    htmlWrap.className = 'cv-html-wrap';

    if (typeof state.draw === 'function') {
        stageEl.appendChild(canvas);
        canvas.addEventListener('click', (e) => {
            if (typeof state.click === 'function') {
                const r = canvas.getBoundingClientRect();
                state.click(((e.clientX - r.left) / r.width) * canvas.width, ((e.clientY - r.top) / r.height) * canvas.height);
            } else if (typeof state.act === 'function') {
                state.act();
            }
            beep(720, 0.05);
            syncHud();
        });
    } else {
        stageEl.appendChild(htmlWrap);
        redraw();
    }

    const token = ++mount3dToken;
    LOADERS[gameDef.id]?.(stageEl).then((r) => {
        if (token !== mount3dToken) { r.dispose(); return; }
        view3d = r;
        canvas.hidden = true;
        if (gameDef.id === 'high-striker') {
            stageEl.querySelector('.claw3d-canvas')?.addEventListener('click', () => {
                if (state?.act) { state.act(); beep(820, 0.06); syncHud(); }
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
    if (e.code === 'Space' && typeof state?.act === 'function') {
        e.preventDefault();
        state.act();
        beep(780, 0.05);
        syncHud();
    } else if (e.key.toLowerCase() === 'v' && view3d) {
        camBtn.textContent = `🎥 ${view3d.cycleCamera()}`;
    }
});

startGame('a');
