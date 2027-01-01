// A tabletop machine: joystick, two buttons, best scores and the loop that runs a game. Like the handhelds,
// everything happens in the browser, so a dropped connection to the server can't interrupt a game.
if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { Glow } from './glow.js';
import { beep, muted, setMuted } from '../handhelds/beeps.js';
import { best, keep } from '../handhelds/scores.js';
import { mountArcadeGuide } from '../handhelds/guide.js';
import { tabletopShellFor } from './shells.js';

const STEER = {
    ArrowLeft: [-1, 0], a: [-1, 0], ArrowRight: [1, 0], d: [1, 0], ArrowUp: [0, -1], w: [0, -1], ArrowDown: [0, 1], s: [0, 1],
};
const FIRE = [' '];
const DROP = ['x', 'Enter'];
const DEMO_LASTS = 60000;

const $ = (selector) => document.querySelector(selector);
const wanted = new URLSearchParams(location.search).get('game');
const machine = GAMES.find((g) => g.id === wanted) ?? GAMES[0];

let display;
let game;
/** 'demo' is the machine playing itself; then 'playing', 'paused' and 'over'. */
let state = 'demo';
let lastMode = 'a';
let lastFrame = 0;
let demoFor = 0;
let demoThinks = 0;
const held = new Set();

function say(text) { $('#status').textContent = text; }

function refresh() {
    document.body.dataset.state = state;
    document.body.toggleAttribute('data-duel', game.mode === 'duel');
    $('#game-duel').setAttribute('aria-pressed', String(game.mode === 'duel'));
    for (const mode of ['a', 'b']) {
        $(`#best-${mode}`).textContent = best(machine.id, mode);
        $(`#game-${mode}`).setAttribute('aria-pressed', String(state !== 'demo' && lastMode === mode));
    }
    $('#pause').disabled = state !== 'playing' && state !== 'paused';
    $('#pause').textContent = state === 'paused' ? 'Carry on' : 'Pause';
    $('#sound').textContent = muted() ? '🔇 Sound off' : '🔊 Sound on';
    $('#sound').setAttribute('aria-pressed', String(!muted()));
}

function letGo() {
    held.clear();
    game?.held?.clear();
    game?.lean(0, 0);
    if (game) game.firing = false;
    knob(0, 0);
}

function start(mode) {
    lastMode = mode;
    game = machine.create({ mode });
    letGo();
    state = 'playing';
    beep('start');
    say(`${machine.games[mode]}. Good luck!`);
    refresh();
}

function demo() {
    game = machine.create({ mode: 'a' });
    demoFor = 0;
    state = 'demo';
    say(`Press ${machine.games.a} or ${machine.games.b} to play.`);
    refresh();
}

function pause() {
    if (state !== 'playing' && state !== 'paused') return;
    letGo();
    state = state === 'playing' ? 'paused' : 'playing';
    say(state === 'paused' ? 'Paused.' : 'Off we go again.');
    refresh();
}

function finish() {
    state = 'over';
    if (game.mode === 'duel') {
        say(game.message);
        refresh();
        return;
    }
    const record = keep(machine.id, lastMode, game.score);
    say(`Game over: ${game.score} points${record ? ', your best yet!' : '.'} Press ${machine.games[lastMode]} to play again.`);
    refresh();
}

const still = matchMedia('(prefers-reduced-motion: reduce)');

/** The machine playing itself until someone sits down. */
function showOff(ms) {
    demoFor += ms;
    demoThinks += ms;
    game.firing = true;
    if (demoThinks > 110) {
        demoThinks = 0;
        const { dx, dy, drop } = game.advise();
        game.lean(dx, dy);
        game.lean(0, 0);
        if (drop) game.press('drop');
    }
    game.update(ms);
    game.sounds.length = 0;
    if (game.over || demoFor > DEMO_LASTS) demo();
}

function draw() {
    const flash = game.hold > 0 && Math.floor(game.hold / 150) % 2 === 0;
    const duel = game.mode === 'duel';
    if (duel && state === 'playing' && $('#status').textContent !== game.message) say(game.message);
    const lit = [...(duel ? [] : machine.number(game.score)), ...game.lit(), ...(game.over || flash ? game.missed : [])];
    display.show(lit);
    document.body.dataset.lit = lit.join(' '); // a canvas can't be asked what it shows; the browser test asks here
}

function frame(now) {
    const ms = Math.min(now - lastFrame, 60); // a stalled page slows the game down rather than skipping ahead
    lastFrame = now;
    if (state === 'playing') {
        game.update(ms);
        for (const sound of game.sounds.splice(0)) beep(sound);
        if (game.over) finish();
    } else if (state === 'demo' && !still.matches) {
        showOff(ms);
    }
    draw();
    requestAnimationFrame(frame);
}

// The joystick: hold it anywhere and lean. It has eight directions and a small dead middle.
function knob(x, y) { $('#knob').style.transform = `translate(${x}px, ${y}px)`; }

function joystick() {
    const base = $('#stick');
    let finger = null;
    const lean = (e) => {
        const box = base.getBoundingClientRect();
        let x = e.clientX - box.left - box.width / 2;
        let y = e.clientY - box.top - box.height / 2;
        const far = Math.hypot(x, y);
        const most = box.width * 0.27;
        const way = (n) => (far > box.width * 0.11 && Math.abs(n) > far * 0.42 ? Math.sign(n) : 0);
        if (state === 'playing' && game.mode !== 'duel') game.lean(way(x), way(y));
        if (far > most) { x *= most / far; y *= most / far; }
        knob(x, y);
    };
    base.addEventListener('pointerdown', (e) => {
        e.preventDefault();
        finger = e.pointerId;
        base.setPointerCapture(finger);
        lean(e);
    });
    base.addEventListener('pointermove', (e) => { if (e.pointerId === finger) lean(e); });
    const up = (e) => {
        if (e.pointerId !== finger) return;
        finger = null;
        knob(0, 0);
        game.lean(0, 0);
    };
    base.addEventListener('pointerup', up);
    base.addEventListener('pointercancel', up);
}

/** The two big buttons: fire goes on firing while it is held. */
function press(button, down) {
    $(`#${button}`).classList.toggle('is-down', down);
    if (button === 'fire') game.firing = down && state === 'playing';
    if (down && state === 'playing') game.press(button);
}

function bigButton(button) {
    const element = $(`#${button}`);
    element.addEventListener('pointerdown', (e) => {
        e.preventDefault();
        element.setPointerCapture(e.pointerId);
        press(button, true);
    });
    for (const end of ['pointerup', 'pointercancel']) element.addEventListener(end, () => press(button, false));
    element.addEventListener('click', (e) => { if (e.detail === 0) { press(button, true); press(button, false); } });
}

function keys() {
    const actions = new Map(Object.entries({
        ArrowLeft: 'left1', ArrowRight: 'right1', ' ': 'fire1', a: 'left2', d: 'right2', f: 'fire2',
    }));
    const steer = () => {
        const sum = (i) => Math.sign([...held].reduce((n, key) => n + STEER[key][i], 0));
        const [dx, dy] = [sum(0), sum(1)];
        if (state === 'playing') game.lean(dx, dy);
        knob(dx * 24, dy * 24);
    };
    const named = (e) => (e.key.length === 1 ? e.key.toLowerCase() : e.key);
    addEventListener('keydown', (e) => {
        if (e.ctrlKey || e.metaKey || e.altKey) return;
        const key = named(e);
        const onButton = e.target.closest('button, a');
        if (state === 'playing' && game.mode === 'duel' && (key in STEER || actions.has(key) || DROP.includes(key))) {
            if (onButton && (key === ' ' || key === 'Enter')) return;
            e.preventDefault();
            if (!e.repeat && actions.has(key)) game.control(actions.get(key), true);
        } else if (state === 'playing' && key in STEER) {
            e.preventDefault();
            if (!e.repeat) { held.add(key); steer(); }
        } else if (FIRE.includes(key) || DROP.includes(key)) {
            if (onButton) return;
            e.preventDefault();
            if (e.repeat) return;
            if (state === 'playing') press(FIRE.includes(key) ? 'fire' : 'drop', true);
            else if (state === 'paused') pause();
            else start(lastMode);
        } else if (!e.repeat) {
            if (key === '1') start('a');
            else if (key === '2') start('b');
            else if (key === 'p') pause();
        }
    });
    addEventListener('keyup', (e) => {
        const key = named(e);
        if (game.mode === 'duel') {
            if (actions.has(key)) game.control(actions.get(key), false);
            return;
        }
        if (held.delete(key)) steer();
        if (FIRE.includes(key)) press('fire', false);
        if (DROP.includes(key)) press('drop', false);
    });
    addEventListener('blur', letGo);
}

function build() {
    document.title = `${machine.name} · Tabletops`;
    const shell = tabletopShellFor(machine);
    const cab = $('.cabinet');
    cab.dataset.shell = shell.type;
    cab.toggleAttribute('data-coin', !!shell.coin);
    cab.style.setProperty('--cab-body', shell.body);
    cab.style.setProperty('--cab-dark', shell.bodyDark);
    cab.style.setProperty('--cab-trim', shell.trim);
    cab.style.setProperty('--cab-marquee', shell.marqueeBg);
    cab.style.setProperty('--cab-marquee-text', shell.marqueeText);
    cab.style.setProperty('--cab-deck', shell.deck);
    cab.style.setProperty('--cab-accent', shell.accent);
    $('#shell-badge').textContent = shell.label;
    $('#name').textContent = machine.name;
    $('#tagline').textContent = machine.tagline;
    $('#scores').textContent = machine.scores;
    [$('#drop').textContent, $('#drops').textContent] = machine.drops;
    $('#about').textContent = `Our own game, in the spirit of the tabletop machines of the early 1980s, such as ${machine.like.name} (${machine.like.year}), with their glowing vacuum fluorescent displays.`;
    for (const text of machine.how) $('#how').append(Object.assign(document.createElement('li'), { textContent: text }));
    for (const mode of ['a', 'b']) {
        $(`#label-${mode}`).textContent = $(`#game-${mode}`).textContent = machine.games[mode];
        $(`#game-${mode}`).addEventListener('click', () => start(mode));
    }
    if (machine.games.duel) {
        $('#game-duel').hidden = false;
        $('#game-duel').addEventListener('click', () => start('duel'));
        for (const button of document.querySelectorAll('.duelist button')) {
            const input = down => {
                if (state === 'playing' && game.mode === 'duel') game.control(button.dataset.action, down);
            };
            button.addEventListener('pointerdown', e => {
                e.preventDefault();
                button.setPointerCapture(e.pointerId);
                input(true);
            });
            for (const event of ['pointerup', 'pointercancel', 'lostpointercapture'])
                button.addEventListener(event, () => input(false));
            button.addEventListener('click', e => {
                if (!e.detail) { input(true); input(false); }
            });
        }
    }
    const canvas = $('#screen');
    canvas.setAttribute('aria-label', `${machine.name}, the game's display`);
    display = new Glow(canvas, machine.places());
    new ResizeObserver(() => display.fit()).observe(canvas);

    $('#pause').addEventListener('click', pause);
    $('#sound').addEventListener('click', () => { setMuted(!muted()); refresh(); });
    $('#btn-3d-shell')?.addEventListener('click', () => {
        import('../handhelds/shell3d.js').then((m) => m.openCabinetShowcase3D({
            kind: 'tabletop',
            name: machine.name,
            shell,
            screenSrc: `/images/previews/handhelds/${machine.id}.webp`,
        }));
    });
    // A button clicked with the mouse lets go of the keyboard, or Space would press it again instead of firing.
    for (const button of document.querySelectorAll('.keys button, .top-button')) {
        button.addEventListener('click', (e) => { if (e.detail > 0) button.blur(); });
    }
    joystick();
    bigButton('fire');
    bigButton('drop');
    keys();
    document.addEventListener('visibilitychange', () => { if (document.hidden && state === 'playing') pause(); });

    demo();
    mountArcadeGuide(machine.id, $('.notes'));
    requestAnimationFrame((now) => { lastFrame = now; frame(now); });
}

build();
