if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { playChime } from './chimes.js';
import { drawGlassSheen } from './stage3d.js';
import { muted, setMuted } from '../handhelds/beeps.js';
import { best, keep } from '../handhelds/scores.js';
import { mountArcadeGuide } from '../handhelds/guide.js';

const $ = (s) => document.querySelector(s);
const wanted = new URLSearchParams(location.search).get('game');
const machine = GAMES.find((g) => g.id === wanted) ?? GAMES[0];

const canvas = $('#screen');
const ctx = canvas.getContext('2d');
const bulbs = [...document.querySelectorAll('.em-bulbs i')];
const drums = [...document.querySelectorAll('#score-drums .em-drum')];

let game;
let state = 'demo';
let mode = 'a';
let lastFrame = 0;
let bulbClock = 0;
let lastScore = -1;
let shake = 0;
let sparks = [];
let claw3d = null;

function spawnSparks(count = 10, color = '#ffe599') {
    const cx = canvas.width * (0.28 + Math.random() * 0.44);
    const cy = canvas.height * (0.22 + Math.random() * 0.42);
    for (let i = 0; i < count; i++) {
        const a = Math.random() * Math.PI * 2;
        const spd = 65 + Math.random() * 145;
        sparks.push({ x: cx, y: cy, vx: Math.cos(a) * spd, vy: Math.sin(a) * spd, life: 0.25 + Math.random() * 0.25, max: 0.5, color });
    }
}

function tickSparks(dt) {
    const next = [];
    for (const p of sparks) {
        p.life -= dt;
        if (p.life <= 0) continue;
        p.x += p.vx * dt;
        p.y += p.vy * dt;
        p.vy += 240 * dt;
        next.push(p);
    }
    sparks = next;
}

function drawSparks() {
    for (const p of sparks) {
        const a = Math.max(0, p.life / p.max);
        ctx.fillStyle = p.color;
        ctx.globalAlpha = a;
        ctx.beginPath();
        ctx.arc(p.x, p.y, 2.5 + a * 2.5, 0, Math.PI * 2);
        ctx.fill();
    }
    ctx.globalAlpha = 1;
}

function say(text) { $('#status').textContent = text; }

function updateDrums(score) {
    const val = Math.max(0, Math.min(99999, Math.floor(score)));
    if (val === lastScore) return;
    if (state === 'playing' && lastScore >= 0 && val > lastScore) playChime('reel');
    lastScore = val;
    const text = String(val).padStart(5, '0');
    for (let i = 0; i < drums.length; i++) drums[i].textContent = text[i];
}

function refresh() {
    document.body.dataset.state = state;
    updateDrums(game?.score ?? 0);
    $('#counter-label').textContent = game?.counterLabel ?? 'Balls';
    $('#counter-value').textContent = String(game?.counter ?? 0);
    $('#best-live').textContent = String(best(machine.id, mode));
    for (const lvl of ['a', 'b']) {
        $(`#best-${lvl}`).textContent = String(best(machine.id, lvl));
        $(`#game-${lvl}`).setAttribute('aria-pressed', String(state !== 'demo' && mode === lvl));
    }
    $('#pause').disabled = state !== 'playing' && state !== 'paused';
    $('#pause').textContent = state === 'paused' ? 'Resume' : 'Pause';
    $('#sound').textContent = muted() ? '🔇 Sound off' : '🔊 Sound on';
    $('#sound').setAttribute('aria-pressed', String(!muted()));
}

function start(next) {
    mode = next;
    game = machine.create({ mode });
    lastScore = -1;
    sparks = [];
    shake = 0;
    state = 'playing';
    playChime('start');
    say(`${machine.games[mode]} — good luck!`);
    refresh();
}

function demo() {
    game = machine.create({ mode: 'a' });
    state = 'demo';
    lastScore = -1;
    say(`Press ${machine.games.a} or ${machine.games.b} to insert a coin.`);
    refresh();
}

function togglePause() {
    if (state !== 'playing' && state !== 'paused') return;
    state = state === 'playing' ? 'paused' : 'playing';
    say(state === 'paused' ? 'Paused.' : 'Back in play.');
    refresh();
}

function finish() {
    state = 'over';
    const record = keep(machine.id, mode, game.score);
    say(`Game over: ${game.score} points${record ? ' — NEW HIGH SCORE!' : '.'} Press ${machine.games[mode]} to play again.`);
    refresh();
}

function flushSounds() {
    if (!game?.sounds?.length) return;
    const batch = game.sounds.splice(0, game.sounds.length);
    if (state !== 'playing' && state !== 'over') return;
    for (const s of batch) {
        playChime(s);
        if (s === 'jackpot') { shake = 5.5; spawnSparks(18, '#ffe98a'); }
        else if (s === 'bumper' || s === 'bell') { shake = Math.max(shake, 3.0); spawnSparks(8, '#fff0b3'); }
        else if (s === 'chime') spawnSparks(6, '#ffd27d');
    }
}

function tickBulbs(dt) {
    bulbClock += dt;
    const step = Math.floor(bulbClock * (state === 'playing' ? 5 : 2.5));
    for (let i = 0; i < bulbs.length; i++) {
        bulbs[i].classList.toggle('lit', (i + step) % 2 === 0);
    }
}

function frame(ts) {
    if (!lastFrame) lastFrame = ts;
    const dt = Math.min(0.05, (ts - lastFrame) / 1000);
    lastFrame = ts;
    tickBulbs(dt);
    tickSparks(dt);
    shake = Math.max(0, shake - dt * 18);
    if (game) {
        if (state === 'playing') {
            game.tick(dt);
            flushSounds();
            if (game.over) finish();
            else refresh();
        } else if (state === 'demo') {
            game.tick(dt * 0.45);
            game.sounds.length = 0;
        }
        if (claw3d) {
            claw3d.render(game);
            const fl = $('#flash-3d');
            if (machine.id === 'penny-pusher') {
                const targetStr = `£${(game.wonPence / 100).toFixed(2)} / £${(game.targetPence / 100).toFixed(2)}`;
                fl.textContent = game.flash > 0 && game.flashText
                    ? game.flashText
                    : `BAG ${game.bag} · ${targetStr} · LOST ${game.lostCount}`;
                fl.hidden = false;
            } else if (game.flash > 0 && game.flashText) {
                fl.textContent = game.flashText;
                fl.hidden = false;
            } else {
                fl.hidden = true;
            }
        } else {
            ctx.save();
            if (shake > 0.2) {
                ctx.translate((Math.random() - 0.5) * shake * 2, (Math.random() - 0.5) * shake * 2);
            }
            game.draw(ctx, canvas.width, canvas.height);
            drawSparks();
            drawGlassSheen(ctx, canvas.width, canvas.height);
            ctx.restore();
        }
    }
    requestAnimationFrame(frame);
}

function bindButton(id, btn) {
    const el = $(id);
    const down = (e) => {
        e.preventDefault();
        if (state === 'demo' && btn === 'fire') { start('a'); return; }
        if (state === 'over' && btn === 'fire') { start(mode); return; }
        el.classList.add('is-down');
        game?.hold(btn, true);
    };
    const up = () => {
        el.classList.remove('is-down');
        game?.hold(btn, false);
    };
    el.addEventListener('pointerdown', down);
    for (const ev of ['pointerup', 'pointercancel', 'pointerleave']) el.addEventListener(ev, up);
}

function setup() {
    document.title = machine.name;
    $('#name').textContent = machine.name;
    $('#tagline').textContent = machine.tagline;
    $('#game-a').textContent = machine.games.a;
    $('#game-b').textContent = machine.games.b;
    $('#label-a').textContent = machine.games.a;
    $('#label-b').textContent = machine.games.b;
    $('#btn-left').textContent = machine.labels?.left ?? '◀ Left';
    $('#btn-fire').textContent = machine.labels?.fire ?? 'Launch';
    $('#btn-right').textContent = machine.labels?.right ?? 'Right ▶';
    $('#scores').textContent = machine.scores;
    $('#controls').textContent = machine.controls;
    $('#about').textContent = machine.about;
    $('#screen').setAttribute('aria-label', `${machine.name} electromechanical playfield`);
    const how = $('#how');
    how.innerHTML = '';
    for (const line of machine.how) {
        const li = document.createElement('li');
        li.textContent = line;
        how.appendChild(li);
    }

    $('#game-a').addEventListener('click', () => start('a'));
    $('#game-b').addEventListener('click', () => start('b'));
    $('#pause').addEventListener('click', togglePause);
    $('#sound').addEventListener('click', () => { setMuted(!muted()); refresh(); });

    bindButton('#btn-left', 'left');
    bindButton('#btn-fire', 'fire');
    bindButton('#btn-right', 'right');

    // Dedicated X/Y + glowing red DROP arcade deck for Claw Crane (with real 3D Babylon.js view)
    if (machine.hasXY) {
        $('.em-cabinet').dataset.theme = 'marwey';
        $('#xy-pad').hidden = false;
        $('#std-pad').hidden = true;
        bindButton('#btn-up', 'up');
        bindButton('#btn-down', 'down');
        bindButton('#btn-left-xy', 'left');
        bindButton('#btn-right-xy', 'right');
        bindButton('#btn-drop-xy', 'fire');
    }

    if (machine.is3D) {
        const loaders = {
            'claw-crane': () => import('./claw3d.js').then((m) => m.mountClaw3D($('.em-bezel'))),
            'penny-pusher': () => import('./penny3d.js').then((m) => m.mountPenny3D($('.em-bezel'))),
            'skee-roll': () => import('./skee3d.js').then((m) => m.mountSkee3D($('.em-bezel'))),
            'bumper-table': () => import('./bumper3d.js').then((m) => m.mountBumper3D($('.em-bezel'))),
            'air-track': () => import('./airtrack3d.js').then((m) => m.mountAirTrack3D($('.em-bezel'))),
            'pachinko': () => import('./pachinko3d.js').then((m) => m.mountPachinko3D($('.em-bezel'))),
            'mole-patrol': () => import('./mole3d.js').then((m) => m.mountMole3D($('.em-bezel'))),
            'bagatelle-brass': () => import('./bagatelle3d.js').then((m) => m.mountBagatelle3D($('.em-bezel'))),
            'fortune-wheel': () => import('./wheel3d.js').then((m) => m.mountWheel3D($('.em-bezel'))),
            'gallery-shot': () => import('./gallery3d.js').then((m) => m.mountGallery3D($('.em-bezel'))),
        };
        const loader = loaders[machine.id]?.();
        if (loader) {
            loader
                .then((renderer) => {
                    claw3d = renderer;
                    canvas.hidden = true;
                    window.dispatchEvent(new Event('resize'));
                    const camBtn = $('#btn-cam');
                    camBtn.hidden = false;
                    camBtn.textContent = `🎥 ${claw3d.cameraName}`;
                    camBtn.addEventListener('click', () => {
                        camBtn.textContent = `🎥 ${claw3d.cycleCamera()}`;
                    });
                })
                .catch(() => { /* Graceful 2D fallback if WebGL is unavailable */ });
        }
    }

    const bezel = $('.em-bezel');
    const pointCoords = (e) => {
        const r = bezel.getBoundingClientRect();
        return [
            Math.max(0, Math.min(1, (e.clientX - r.left) / r.width)),
            Math.max(0, Math.min(1, (e.clientY - r.top) / r.height)),
        ];
    };
    bezel.addEventListener('pointermove', (e) => {
        if (state !== 'playing' || e.target.closest('button')) return;
        const [nx, ny] = pointCoords(e);
        game?.pointer?.(nx, ny, e.buttons > 0, 'move');
    });
    bezel.addEventListener('pointerdown', (e) => {
        if (e.target.closest('button')) return;
        e.preventDefault();
        if (state === 'demo') { start('a'); return; }
        if (state === 'over') { start(mode); return; }
        if (state !== 'playing') return;
        const [nx, ny] = pointCoords(e);
        game?.pointer?.(nx, ny, true, 'down');
    });
    bezel.addEventListener('pointerup', (e) => {
        if (state !== 'playing' || e.target.closest('button')) return;
        const [nx, ny] = pointCoords(e);
        game?.pointer?.(nx, ny, false, 'up');
    });

    window.addEventListener('keydown', (e) => {
        const k = e.key.toLowerCase();
        if (k === 'p') { togglePause(); return; }
        if (k === '1' && state === 'demo') { start('a'); return; }
        if (k === '2' && state === 'demo') { start('b'); return; }
        if (state === 'playing' && machine.id === 'mole-patrol' && /^[1-9]$/.test(k)) {
            game.whack(Number(k) - 1);
            return;
        }
        if (state === 'playing' && machine.id === 'air-track' && (k === 'a' || k === 'd')) {
            e.preventDefault();
            game?.hold(k === 'a' ? 'p2left' : 'p2right', true);
            return;
        }
        if (k === 'v' && claw3d) {
            $('#btn-cam').textContent = `🎥 ${claw3d.cycleCamera()}`;
            return;
        }
        if (machine.hasXY) {
            if (k === 'arrowleft' || k === 'a') { e.preventDefault(); game?.hold('left', true); $('#btn-left-xy').classList.add('is-down'); return; }
            if (k === 'arrowright' || k === 'd') { e.preventDefault(); game?.hold('right', true); $('#btn-right-xy').classList.add('is-down'); return; }
            if (k === 'arrowup' || k === 'w') { e.preventDefault(); game?.hold('up', true); $('#btn-up').classList.add('is-down'); return; }
            if (k === 'arrowdown' || k === 's') { e.preventDefault(); game?.hold('down', true); $('#btn-down').classList.add('is-down'); return; }
            if (k === ' ' || k === 'enter') {
                e.preventDefault();
                if (state === 'demo') { start('a'); return; }
                if (state === 'over') { start(mode); return; }
                game?.hold('fire', true);
                $('#btn-drop-xy').classList.add('is-down');
                return;
            }
        }
        if (k === 'arrowleft' || k === 'a' || k === 'z') { e.preventDefault(); game?.hold('left', true); $('#btn-left').classList.add('is-down'); }
        if (k === 'arrowright' || k === 'd' || k === '/') { e.preventDefault(); game?.hold('right', true); $('#btn-right').classList.add('is-down'); }
        if (k === ' ' || k === 'arrowup' || k === 'w') {
            e.preventDefault();
            if (state === 'demo') { start('a'); return; }
            if (state === 'over') { start(mode); return; }
            game?.hold('fire', true);
            $('#btn-fire').classList.add('is-down');
        }
    });
    window.addEventListener('keyup', (e) => {
        const k = e.key.toLowerCase();
        if (machine.id === 'air-track' && (k === 'a' || k === 'd')) {
            game?.hold(k === 'a' ? 'p2left' : 'p2right', false);
            return;
        }
        if (machine.hasXY) {
            if (k === 'arrowleft' || k === 'a') { game?.hold('left', false); $('#btn-left-xy').classList.remove('is-down'); return; }
            if (k === 'arrowright' || k === 'd') { game?.hold('right', false); $('#btn-right-xy').classList.remove('is-down'); return; }
            if (k === 'arrowup' || k === 'w') { game?.hold('up', false); $('#btn-up').classList.remove('is-down'); return; }
            if (k === 'arrowdown' || k === 's') { game?.hold('down', false); $('#btn-down').classList.remove('is-down'); return; }
            if (k === ' ' || k === 'enter') { game?.hold('fire', false); $('#btn-drop-xy').classList.remove('is-down'); return; }
        }
        if (k === 'arrowleft' || k === 'a' || k === 'z') { game?.hold('left', false); $('#btn-left').classList.remove('is-down'); }
        if (k === 'arrowright' || k === 'd' || k === '/') { game?.hold('right', false); $('#btn-right').classList.remove('is-down'); }
        if (k === ' ' || k === 'arrowup' || k === 'w') { game?.hold('fire', false); $('#btn-fire').classList.remove('is-down'); }
    });

    demo();
    mountArcadeGuide(machine.id, $('.notes'));
    requestAnimationFrame(frame);
}

setup();
