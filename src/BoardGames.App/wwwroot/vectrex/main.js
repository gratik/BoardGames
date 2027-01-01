if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { Vector } from './vector.js';
import { beep, muted, setMuted } from '../handhelds/beeps.js';
import { best, keep } from '../handhelds/scores.js';
import { mountArcadeGuide } from '../handhelds/guide.js';

const $ = (selector) => document.querySelector(selector);
const wanted = new URLSearchParams(location.search).get('game');
const machine = GAMES.find((g) => g.id === wanted) ?? GAMES[0];
let game;
let display;
let state = 'demo';
let mode = 'a';
let lastFrame = 0;
let demoFor = 0;
let pointer = null;
const held = new Set();

function say(text) { $('#status').textContent = text; }

function refresh() {
    document.body.dataset.state = state;
    document.body.dataset.vector = display?.last ?? '';
    for (const level of ['a', 'b']) {
        $(`#best-${level}`).textContent = best(machine.id, level);
        $(`#game-${level}`).setAttribute('aria-pressed', String(state !== 'demo' && mode === level));
    }
    $('#pause').disabled = state !== 'playing' && state !== 'paused';
    $('#pause').textContent = state === 'paused' ? 'Carry on' : 'Pause';
    $('#sound').textContent = muted() ? '🔇 Sound off' : '🔊 Sound on';
    $('#sound').setAttribute('aria-pressed', String(!muted()));
}

function letGo() {
    held.clear();
    pointer = null;
    game?.lean(0, 0);
    game?.hold('thrust', false);
    game?.hold('fire', false);
    for (const action of document.querySelectorAll('.action')) action.classList.remove('is-down');
    knob(0, 0);
}

function start(next) {
    mode = next;
    game = machine.create({ mode });
    state = 'playing';
    letGo();
    beep('start');
    say(`${machine.games[mode]}. ${machine.prompt ?? 'Clear the lane.'}`);
    refresh();
}

function demo() {
    game = machine.create({ mode: 'a' });
    game.sounds.length = 0;
    state = 'demo';
    demoFor = 0;
    say(`Press ${machine.games.a} or ${machine.games.b} to play.`);
    refresh();
}

function pause() {
    if (state !== 'playing' && state !== 'paused') return;
    state = state === 'playing' ? 'paused' : 'playing';
    letGo();
    say(state === 'paused' ? 'Paused.' : 'Back in the lane.');
    refresh();
}

function finish() {
    state = 'over';
    const record = keep(machine.id, mode, game.score);
    say(`Game over: ${game.score} points${record ? ', your best yet!' : '.'} Press Button 1 to play again.`);
    refresh();
}

function knob(x, y) { $('#knob').style.transform = `translate(${x}px, ${y}px)`; }

function joystick() {
    const base = $('#stick');
    const lean = (e) => {
        const box = base.getBoundingClientRect();
        let x = e.clientX - box.left - box.width / 2;
        let y = e.clientY - box.top - box.height / 2;
        const radius = Math.hypot(x, y);
        const most = box.width * .24;
        if (radius > most) { x *= most / radius; y *= most / radius; }
        if (state === 'playing') game.lean(x / most, y / most);
        knob(x, y);
    };
    base.addEventListener('pointerdown', (e) => { e.preventDefault(); pointer = e.pointerId; base.setPointerCapture(pointer); lean(e); });
    base.addEventListener('pointermove', (e) => { if (e.pointerId === pointer) lean(e); });
    for (const end of ['pointerup', 'pointercancel']) base.addEventListener(end, (e) => {
        if (e.pointerId !== pointer) return;
        pointer = null;
        knob(0, 0);
        game?.lean(0, 0);
    });
}

function action(button, down) {
    $(`#button-${({ one: 1, warp: 2, thrust: 3, fire: 4 })[button]}`).classList.toggle('is-down', down);
    if (button === 'one' && down && state === 'demo') {
        start('a');
        return;
    }
    if (!game || (state !== 'playing' && state !== 'over')) return;
    if (button === 'one' && down) {
        if (state === 'over') start(mode);
        return;
    }
    if (button === 'thrust' || button === 'fire') game.hold(button, down);
    if (down && button !== 'thrust' && button !== 'fire') game.press(button);
}

function actions() {
    for (const element of document.querySelectorAll('.action')) {
        const button = element.dataset.button;
        element.addEventListener('pointerdown', (e) => { e.preventDefault(); element.setPointerCapture(e.pointerId); action(button, true); });
        for (const end of ['pointerup', 'pointercancel']) element.addEventListener(end, () => action(button, false));
        element.addEventListener('click', (e) => { if (e.detail === 0) { action(button, true); action(button, false); } });
    }
}

function keyControls() {
    const named = (e) => e.key.length === 1 ? e.key.toLowerCase() : e.key;
    addEventListener('keydown', (e) => {
        if (e.ctrlKey || e.metaKey || e.altKey) return;
        const key = named(e);
        if (['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'a', 'd', 'w', 's', ' ', 'x', '3'].includes(key)) {
            if (e.target.closest('button, a') || state !== 'playing') return;
            e.preventDefault();
            held.add(key);
            if (key === ' ') game.hold('fire', true);
            if (key === 'ArrowUp' || key === 'w' || key === '3') game.hold('thrust', true);
            if (key === 'x' && !e.repeat) game.press('warp');
            const x = (held.has('ArrowLeft') || held.has('a') ? -1 : 0) + (held.has('ArrowRight') || held.has('d') ? 1 : 0);
            const y = (held.has('ArrowUp') || held.has('w') || held.has('3') ? -1 : 0) + (held.has('ArrowDown') || held.has('s') ? 1 : 0);
            game.lean(x, y);
            if (e.repeat) return;
            if (['ArrowLeft', 'a', 'ArrowRight', 'd', 'ArrowUp', 'w', 'ArrowDown', 's'].includes(key)) knob(x * 24, y * 24);
        } else if (!e.repeat && !e.target.closest('button, a')) {
            if (key === '1') state === 'over' || state === 'demo' ? start('a') : action('one', true);
            else if (key === '2') state === 'demo' ? start('b') : game?.press('warp');
            else if (key === 'p') pause();
        }
    });
    addEventListener('keyup', (e) => {
        const key = named(e);
        held.delete(key);
        if (key === ' ') game?.hold('fire', false);
        if (key === 'ArrowUp' || key === 'w' || key === '3') game?.hold('thrust', false);
        if (state === 'playing' && ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'a', 'd', 'w', 's'].includes(key)) {
            const x = (held.has('ArrowLeft') || held.has('a') ? -1 : 0) + (held.has('ArrowRight') || held.has('d') ? 1 : 0);
            const y = (held.has('ArrowUp') || held.has('w') || held.has('3') ? -1 : 0) + (held.has('ArrowDown') || held.has('s') ? 1 : 0);
            game.lean(x, y);
            knob(x * 24, y * 24);
        }
    });
    addEventListener('blur', letGo);
}

function frame(now) {
    const ms = Math.min(50, now - lastFrame);
    lastFrame = now;
    const reduceMotion = matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (state === 'playing') {
        if (!reduceMotion && game.hitStop > 0) {
            game.hitStop = Math.max(0, game.hitStop - ms);
            if (game.shakeTimer > 0) game.shakeTimer = Math.max(0, game.shakeTimer - ms);
        } else {
            game.update(ms);
        }
        for (const sound of game.sounds.splice(0)) beep(sound);
        if (game.over) finish();
    } else if (state === 'demo' && !reduceMotion) {
        demoFor += ms;
        const advice = game.advise();
        game.lean(advice.x ?? advice.rotate ?? 0, advice.y ?? 0);
        game.hold('thrust', Boolean(advice.thrust));
        game.hold('fire', Boolean(advice.fire));
        if (advice.warp) game.press('warp');
        game.update(ms);
        game.sounds.length = 0;
        if (game.over || demoFor > 60000) demo();
    }
    display.show(game, state);
    document.body.dataset.vector = display.last;
    requestAnimationFrame(frame);
}

function build() {
    document.title = `${machine.name} · Vector console`;
    $('#name').textContent = machine.name;
    $('#tagline').textContent = machine.tagline;
    $('#scores').textContent = machine.scores;
    $('#about').textContent = `Our own game in the style of the early-1980s vector console, after ${machine.like.name} (${machine.like.year}). Its tall phosphor display, four-button controller and analogue stick are drawn in the browser.`;
    const labels = machine.buttons ?? ['Start', 'Warp', 'Thrust', 'Fire'];
    labels.forEach((label, i) => {
        const span = $(`#button-${i + 1} span`);
        if (span) span.textContent = label;
    });
    if (machine.overlay) {
        const overlay = $('.overlay');
        if (overlay) {
            const rgb = machine.overlay.match(/\d+/g)?.slice(0, 3) ?? [168, 255, 210];
            const mix = (k) => `rgb(${rgb.map((n) => Math.round(255 - (255 - Number(n)) * k)).join(', ')})`;
            overlay.style.background =
                `linear-gradient(180deg, ${mix(0.92)} 0 15%, ${mix(0.55)} 15% 85%, ${mix(0.92)} 85% 100%)`;
            overlay.style.boxShadow = `inset 0 0 0 2px ${mix(0.35)}`;
        }
    }
    for (const text of machine.how) $('#how').append(Object.assign(document.createElement('li'), { textContent: text }));
    for (const level of ['a', 'b']) {
        $(`#label-${level}`).textContent = $(`#game-${level}`).textContent = machine.games[level];
        $(`#game-${level}`).addEventListener('click', () => start(level));
    }
    display = new Vector($('#screen'));
    new ResizeObserver(() => display.fit()).observe($('#screen'));
    $('#pause').addEventListener('click', pause);
    $('#sound').addEventListener('click', () => { setMuted(!muted()); refresh(); });
    $('#btn-3d-shell')?.addEventListener('click', () => {
        const rgb = machine.overlay?.match(/\d+/g)?.slice(0, 3).map(Number);
        const overlayHex = rgb?.length === 3
            ? '#' + rgb.map((n) => Math.max(0, Math.min(255, n)).toString(16).padStart(2, '0')).join('')
            : '#4ade80';
        import('../handhelds/shell3d.js').then((m) => m.openCabinetShowcase3D({
            kind: 'vectrex',
            name: machine.name,
            shell: { label: 'GCE Vectrex CRT · 1982', overlay: overlayHex },
            screenSrc: `/images/previews/handhelds/${machine.id}.webp`,
        }));
    });
    joystick();
    actions();
    keyControls();
    document.addEventListener('visibilitychange', () => { if (document.hidden && state === 'playing') pause(); });
    demo();
    mountArcadeGuide(machine.id, $('.notes'));
    requestAnimationFrame((now) => { lastFrame = now; frame(now); });
}

build();
