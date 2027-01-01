// The handheld itself: buttons, clock, best scores and the loop that runs a game. Everything happens in
// the browser, so a dropped connection to the server can't interrupt a game.
if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { Screen } from './lcd.js';
import { beep, muted, setMuted } from './beeps.js';
import { best, keep } from './scores.js';
import { mountArcadeGuide } from './guide.js';
import { shellFor } from './shells.js';

// How the buttons are laid out: two sides, or four in the corners, which mean different things in different games.
function actionPad(action, label) {
    return {
        left: [['left', '◀', 'Left'], ['right', '▶', 'Right']],
        right: [[action, label, label]],
        keys: { ArrowLeft: 'left', ArrowRight: 'right', ArrowUp: action, Enter: action },
        tap: x => x < 1 / 3 ? 'left' : x > 2 / 3 ? 'right' : action,
        help: `Move with <kbd>←</kbd> and <kbd>→</kbd>. Press <kbd>↑</kbd> or <kbd>Enter</kbd> to ${action}. Tap the middle third to ${action} or either side to move.`,
    };
}
const PADS = {
    jump: actionPad('jump', 'Jump'),
    flap: actionPad('flap', 'Flap'),
    hose: {
        left: [['up', '▲', 'Hedgehog up'], ['down', '▼', 'Hedgehog down']],
        right: [['left', '◀', 'Otter left'], ['right', '▶', 'Otter right']],
        keys: { w: 'up', s: 'down', ArrowLeft: 'left', ArrowRight: 'right' },
        tap: (x, y) => y < 0.5 ? (x < 0.5 ? 'left' : 'right') : (y < 462 / 612 ? 'up' : 'down'),
        help: 'Move the hedgehog with <kbd>W</kbd> and <kbd>S</kbd> or tap high or low on the lower screen. Move the otter with <kbd>←</kbd> and <kbd>→</kbd> or tap left or right on the upper screen.',
    },
    pull: {
        left: [['left', '◀', 'Left'], ['right', '▶', 'Right']],
        right: [['pull', 'Pull', 'Pull the handle']],
        keys: { ArrowLeft: 'left', ArrowRight: 'right', Enter: 'pull' },
        tap: x => x < 1 / 3 ? 'left' : x > 2 / 3 ? 'right' : 'pull',
        help: 'Move with <kbd>←</kbd> and <kbd>→</kbd>. Press <kbd>Enter</kbd> to pull. Tap the left or right third of the screen to move or the middle to pull.',
    },
    sides: {
        left: [['left', '◀', 'Left']],
        right: [['right', '▶', 'Right']],
        keys: { ArrowLeft: 'left', a: 'left', ArrowRight: 'right', d: 'right' },
        tap: (x) => (x < 0.5 ? 'left' : 'right'),
        help: 'Use the two round buttons, tap the left or right half of the screen, or press <kbd>←</kbd> <kbd>→</kbd> (or <kbd>A</kbd> <kbd>D</kbd>).',
    },
    // Two workers, one each side, who go up and down.
    lifts: {
        left: [['ul', '▲', 'Left one up'], ['ll', '▼', 'Left one down']],
        right: [['ur', '▲', 'Right one up'], ['lr', '▼', 'Right one down']],
        keys: { w: 'ul', s: 'll', q: 'ul', a: 'll', ArrowUp: 'ur', ArrowDown: 'lr', p: 'ur', l: 'lr' },
        tap: (x, y) => (y < 0.5 ? 'u' : 'l') + (x < 0.5 ? 'l' : 'r'),
        help: 'Use the four round buttons, tap a corner of the screen, or press <kbd>W</kbd> <kbd>S</kbd> for the left one and <kbd>↑</kbd> <kbd>↓</kbd> for the right one.',
    },
    // An upper and a lower row that slide left and right.
    rows: {
        left: [['ul', '◀', 'Upper row left'], ['ll', '◀', 'Lower row left']],
        right: [['ur', '▶', 'Upper row right'], ['lr', '▶', 'Lower row right']],
        keys: { a: 'ul', d: 'ur', ArrowLeft: 'll', ArrowRight: 'lr' },
        tap: (x, y) => (y < 0.5 ? 'u' : 'l') + (x < 0.5 ? 'l' : 'r'),
        help: 'Use the four round buttons, tap the left or right of either screen, or press <kbd>A</kbd> <kbd>D</kbd> for the upper row and <kbd>←</kbd> <kbd>→</kbd> for the lower one.',
    },
    duel: {
        left: [['ul', 'Throw', 'Left baker throws'], ['ll', 'Duck', 'Left baker ducks']],
        right: [['ur', 'Throw', 'Right baker throws'], ['lr', 'Duck', 'Right baker ducks']],
        keys: { w: 'ul', s: 'll', ArrowUp: 'ur', ArrowDown: 'lr' },
        tap: (x, y) => (y < 0.5 ? 'u' : 'l') + (x < 0.5 ? 'l' : 'r'),
        help: 'Use <kbd>W</kbd> to throw and <kbd>S</kbd> to duck on the left. Use <kbd>↑</kbd> and <kbd>↓</kbd> on the right. Tap the top or bottom of your half of the screen. In Game A either side works for you.',
    },
    // One player who goes up and down, and a swing.
    bat: {
        left: [['up', '▲', 'Up'], ['down', '▼', 'Down']],
        right: [['hit', '●', 'Swing']],
        keys: { ArrowUp: 'up', ArrowDown: 'down', w: 'up', s: 'down', ' ': 'hit', Enter: 'hit', ArrowRight: 'hit' },
        tap: (x, y) => (x >= 0.5 ? 'hit' : y < 0.5 ? 'up' : 'down'),
        help: 'Use the round buttons, tap the left of the screen high or low to climb and the right to swing, or press <kbd>↑</kbd> <kbd>↓</kbd> and the space bar.',
    },
    // One player who goes every way: along the floors, and up and down.
    arrows: {
        left: [['left', '◀', 'Left'], ['down', '▼', 'Down']],
        right: [['up', '▲', 'Up'], ['right', '▶', 'Right']],
        keys: { ArrowLeft: 'left', a: 'left', ArrowRight: 'right', d: 'right', ArrowUp: 'up', w: 'up', ArrowDown: 'down', s: 'down' },
        tap: (x, y) => (y < 0.3 ? 'up' : y > 0.8 ? 'down' : x < 0.5 ? 'left' : 'right'),
        help: 'Use the four round buttons, tap the top, bottom, left or right of the screen, or press the arrow keys (or <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd>).',
    },
    corners: {
        left: [['ul', '◤', 'Upper left'], ['ll', '◣', 'Lower left']],
        right: [['ur', '◥', 'Upper right'], ['lr', '◢', 'Lower right']],
        keys: { q: 'ul', a: 'll', p: 'ur', l: 'lr' },
        tap: (x, y) => (y < 0.5 ? 'u' : 'l') + (x < 0.5 ? 'l' : 'r'),
        help: 'Use the four round buttons, tap a corner of the screen, or press <kbd>Q</kbd> <kbd>A</kbd> on the left and <kbd>P</kbd> <kbd>L</kbd> on the right.',
    },
    // A card table: the four buttons say what they do.
    cards: {
        left: [['card', 'Card', 'Card, or deal'], ['double', 'Double', 'Double']],
        right: [['stand', 'Stand', 'Stand'], ['stake', 'Stake', 'Change the stake']],
        keys: { c: 'card', ArrowRight: 'card', s: 'stand', ArrowLeft: 'stand', d: 'double', ArrowUp: 'double', b: 'stake', ArrowDown: 'stake' },
        tap: (x) => (x < 0.5 ? 'card' : 'stand'),
        help: 'Use the four round buttons, or press <kbd>C</kbd> for Card, <kbd>S</kbd> for Stand, <kbd>D</kbd> for Double and <kbd>B</kbd> for Stake. You can also tap the left half of the screen for Card and the right half for Stand.',
    },
};
const DEMO_ENDS_AT = 60;

const $ = (selector) => document.querySelector(selector);
const wanted = new URLSearchParams(location.search).get('game');
const handheld = GAMES.find((g) => g.id === wanted) ?? GAMES[0];
const pads = PADS[handheld.pad ?? 'sides'];

let screen;
let game;
/** 'clock' shows the time while the game plays itself; then 'playing', 'paused' and 'over'. */
let state = 'clock';
let lastMode = 'a';
let lastFrame = 0;
let demoThinks = 0;

function say(text) { $('#status').textContent = text; }

function refresh() {
    document.body.dataset.state = state;
    for (const mode of ['a', 'b']) {
        $(`#best-${mode}`).textContent = best(handheld.id, mode);
        $(`#game-${mode}`).setAttribute('aria-pressed', String(state !== 'clock' && lastMode === mode));
    }
    $('#pause').disabled = state !== 'playing' && state !== 'paused';
    $('#pause').textContent = state === 'paused' ? 'Carry on' : 'Pause';
    $('#sound').textContent = muted() ? '🔇 Sound off' : '🔊 Sound on';
    $('#sound').setAttribute('aria-pressed', String(!muted()));
}

function start(mode) {
    lastMode = mode;
    game = handheld.create({ mode });
    state = 'playing';
    beep('start');
    say(`Game ${mode.toUpperCase()}: ${handheld.games[mode].toLowerCase()}.`);
    refresh();
}

function showClock() {
    game = handheld.create({ mode: 'a' });
    state = 'clock';
    say('Press Game A or Game B to play.');
    refresh();
}

function pause() {
    if (state !== 'playing' && state !== 'paused') return;
    state = state === 'playing' ? 'paused' : 'playing';
    if (state === 'playing') lastFrame = performance.now(); // the time spent paused doesn't count
    say(state === 'paused' ? 'Paused.' : 'Off we go again.');
    refresh();
}

function finish() {
    state = 'over';
    const record = game.record !== null && keep(handheld.id, lastMode, game.record);
    if (handheld.target) {
        const winner = game.score === game.right ? 'It is a draw.' : game.score > game.right
            ? 'The left baker wins.' : 'The right baker wins.';
        say(winner + (record ? ' Your best winning margin yet!' : ''));
        refresh();
        return;
    }
    say(`Game over: ${game.score} ${game.score === 1 ? 'point' : 'points'}${record ? ', your best yet!' : '.'} Press Game ${lastMode.toUpperCase()} to play again.`);
    refresh();
}

/** The button a key stands for. With four corners, an arrow changes the side or the height and keeps the other. */
function buttonFor(key) {
    if (handheld.arrows === false || handheld.pad !== 'corners' || !key.startsWith('Arrow')) return pads.keys[key];
    const [height, side] = game.corner;
    return { ArrowUp: `u${side}`, ArrowDown: `l${side}`, ArrowLeft: `${height}l`, ArrowRight: `${height}r` }[key];
}

function press(button) {
    if (state !== 'playing') return;
    // Two presses between frames can still be in a definite order.
    if (handheld.target && game.phase === 'up') {
        const now = performance.now();
        game.update(Math.max(0, Math.min(now - lastFrame, 100)));
        lastFrame = now;
    }
    game.press(button);
    draw();
}

function draw() {
    const blink = state === 'playing' && game.chance > 0 && Math.floor(game.chance / 250) % 2 === 0;
    const lit = state === 'clock' ? Screen.clock(new Date()) : blink ? [] : handheld.target
        ? Screen.duel(game.score, game.right) : Screen.number(game.score);
    const flash = game.hold > 0 && Math.floor(game.hold / 190) % 2 === 0;
    lit.push(...game.lit(), ...(game.over || flash ? game.missed : []));
    if (state !== 'clock') for (let i = 0; i < Math.ceil(game.misses); i++) lit.push(`miss-${i}`);
    screen.show(lit);
}

/** The game playing itself behind the clock. */
function demo(ms) {
    demoThinks += ms;
    if (demoThinks > (handheld.luck ? 1500 : 140)) {
        demoThinks = 0;
        const button = game.advise();
        if (button) game.press(button);
    }
    game.update(ms);
    game.sounds.length = 0;
    if (game.over || (game.score >= (handheld.demoLimit ?? DEMO_ENDS_AT) && !handheld.luck)) game = handheld.create({ mode: 'a' });
}

const still = matchMedia('(prefers-reduced-motion: reduce)');

function frame(now) {
    const ms = Math.max(0, Math.min(now - lastFrame, 100)); // a stalled page slows the game down rather than skipping beats
    lastFrame = now;
    if (state === 'playing') {
        game.update(ms);
        for (const sound of game.sounds.splice(0)) beep(sound);
        if (game.over) finish();
    } else if (state === 'clock' && !still.matches) {
        demo(ms);
    }
    draw();
    requestAnimationFrame(frame);
}

/** A push button that answers the moment it is touched, and still works from a keyboard or a screen reader. */
function pushes(element, action) {
    element.addEventListener('pointerdown', (e) => {
        e.preventDefault();
        action(e);
        element.classList.add('is-down');
        const up = () => element.classList.remove('is-down');
        addEventListener('pointerup', up, { once: true });
        addEventListener('pointercancel', up, { once: true });
    });
    element.addEventListener('click', (e) => { if (e.detail === 0) action(e); });
}

function build() {
    document.title = `${handheld.name} · Handhelds`;
    const shell = shellFor(handheld);
    const deviceEl = $('.device');
    deviceEl.dataset.shell = shell.type;
    document.documentElement.style.setProperty('--plate', handheld.plate);
    document.documentElement.style.setProperty('--shell-body', shell.body);
    document.documentElement.style.setProperty('--shell-plate', shell.plate);
    document.documentElement.style.setProperty('--shell-accent', shell.accent);
    document.documentElement.style.setProperty('--shell-btn', shell.btn);
    document.documentElement.style.setProperty('--shell-btn-edge', shell.btnEdge);
    document.documentElement.style.setProperty('--shell-btn-text', shell.btnText);
    document.documentElement.style.setProperty('--shape', handheld.screens === 2 ? 480 / 612 : handheld.tall ? 300 / 480 : 480 / 300);
    $('#shell-badge').textContent = shell.label;
    deviceEl.classList.toggle('is-tall', handheld.screens === 2 || !!handheld.tall);
    deviceEl.classList.toggle('upright', !!handheld.tall);
    deviceEl.classList.toggle('pull', ['pull', 'jump', 'flap'].includes(handheld.pad));
    deviceEl.classList.toggle('hose', handheld.pad === 'hose');
    $('#name').textContent = handheld.name;
    $('#tagline').textContent = handheld.tagline;
    $('#about').textContent = handheld.about ?? (handheld.like
        ? `Plays like ${handheld.like.name} (${handheld.like.year}), one of the first LCD pocket games. The name, story and drawings here are our own.`
        : 'A new game of our own, made for a pocket LCD screen like those of the early 1980s.');
    for (const text of handheld.how) $('#how').append(Object.assign(document.createElement('li'), { textContent: text }));
    for (const mode of ['a', 'b']) {
        $(`#about-${mode}`).textContent = handheld.games[mode];
        $(`#game-${mode}`).addEventListener('click', () => start(mode));
    }
    screen = new Screen($('#screen'), handheld);
    $('#screen').setAttribute('aria-label', `${handheld.name}, the game's screen`);

    $('#controls').innerHTML = pads.help; // our own text, above
    if (handheld.pad === 'corners' && handheld.arrows !== false)
        $('#controls').append(' The arrow keys work too, changing side or height.');
    if (handheld.target || handheld.memory) $('#forgiven').hidden = true;
    if (handheld.target) {
        $('.device').classList.add('duel');
        $('#best-a').parentElement.firstChild.textContent = 'Best winning margin ';
        $('#best-b').parentElement.hidden = true;
    }
    if (handheld.forgiven) $('#forgiven').textContent = handheld.forgiven;
    $('#space-pauses').hidden = ' ' in pads.keys;
    for (const side of ['left', 'right']) {
        for (const [button, sign, label] of pads[side]) {
            const pad = Object.assign(document.createElement('button'), { type: 'button', className: `pad pad-${button}${sign.length > 1 ? ' pad-word' : ''}`, textContent: sign });
            pad.dataset.press = button;
            pad.setAttribute('aria-label', label);
            pushes(pad, () => press(button));
            $(`#pads-${side}`).append(pad);
        }
    }
    for (const other of GAMES.filter((g) => g !== handheld)) {
        const link = Object.assign(document.createElement('a'), { href: `?game=${other.id}` });
        link.append(Object.assign(document.createElement('img'), { src: `/images/previews/handhelds/${other.id}.webp`, alt: '', width: 160, height: 100, loading: 'lazy' }), other.name);
        const item = document.createElement('li');
        item.append(link);
        $('#more').append(item);
    }
    // Tapping the screen itself does the same as the buttons.
    pushes($('#screen'), (e) => {
        const box = $('#screen').getBoundingClientRect();
        press(pads.tap((e.clientX - box.left) / box.width, (e.clientY - box.top) / box.height));
    });
    $('#clock').addEventListener('click', showClock);
    $('#pause').addEventListener('click', pause);
    $('#sound').addEventListener('click', () => { setMuted(!muted()); refresh(); });
    $('#btn-3d-shell')?.addEventListener('click', () => {
        import('./shell3d.js').then((m) => m.openCabinetShowcase3D({
            kind: 'handheld',
            name: handheld.name,
            shell: shellFor(handheld),
            screenSrc: `/images/previews/handhelds/${handheld.id}.webp`,
        }));
    });

    // A button clicked with the mouse lets go of the keyboard, or Space would press it again instead of pausing.
    for (const button of document.querySelectorAll('.keys button, .top-button')) {
        button.addEventListener('click', (e) => { if (e.detail > 0) button.blur(); });
    }

    addEventListener('keydown', (e) => {
        if (e.ctrlKey || e.metaKey || e.altKey) return;
        const key = e.key.length === 1 ? e.key.toLowerCase() : e.key;
        const alsoPresses = key === ' ' || key === 'Enter'; // a swing while playing, and otherwise what they do anywhere
        const button = alsoPresses && state !== 'playing' ? undefined : buttonFor(key);
        if (button) {
            if (state === 'playing') e.preventDefault();
            if (alsoPresses && e.target.closest('button, a, summary')) e.target.blur();
            if (!e.repeat) {
                press(button);
                document.querySelector(`.pad[data-press=${button}]`)?.classList.add('is-down');
            }
        } else if (e.repeat) {
            return;
        } else if (key === '1') start('a');
        else if (key === '2') start('b');
        else if (key === ' ' && !e.target.closest('button, a, summary')) {
            e.preventDefault();
            if (state === 'playing' || state === 'paused') pause(); else start(lastMode);
        }
    });
    addEventListener('keyup', (e) => {
        if ((e.key === 'Enter' && ['pull', 'jump', 'flap'].includes(handheld.pad)) || e.key.startsWith('Arrow') || e.key.length === 1) for (const pad of document.querySelectorAll('.pad.is-down')) pad.classList.remove('is-down');
    });
    document.addEventListener('visibilitychange', () => { if (document.hidden && state === 'playing') pause(); });

    showClock();
    mountArcadeGuide(handheld.id, $('.notes'));
    requestAnimationFrame((now) => { lastFrame = now; frame(now); });
}

build();
