if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { best, keep } from '../handhelds/scores.js';
import { muted, setMuted } from '../handhelds/beeps.js';
import { mountArcadeGuide } from '../handhelds/guide.js';

const $ = (s) => document.querySelector(s);
const wanted = new URLSearchParams(location.search).get('game');
const def = GAMES.find((g) => g.id === wanted) ?? GAMES[0];

let mode = 'a';
let inst = null;

function say(msg) { $('#status').textContent = msg; }

function refresh() {
    if (inst?.over && inst.score > 0) keep(def.id, mode, inst.score);
    $('#stat-main').textContent = `Score ${inst?.score ?? 0}`;
    $('#stat-best').textContent = `Best ${best(def.id, mode)}`;
    $('#mode-a').setAttribute('aria-pressed', String(mode === 'a'));
    $('#mode-b').setAttribute('aria-pressed', String(mode === 'b'));
    $('#sound').textContent = muted() ? '🔇 Sound off' : '🔊 Sound on';
    inst.render($('#stage'), { onChange: refresh, say });
}

function start(nextMode = mode) {
    mode = nextMode;
    inst = def.create({ mode });
    say(`${def.games[mode]} — good luck!`);
    refresh();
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
    $('#hint-btn').addEventListener('click', () => {
        const h = inst?.hint?.();
        if (h) say(typeof h === 'string' ? `Hint: ${h}` : 'Hint applied!');
        refresh();
    });
    $('#sound').addEventListener('click', () => { setMuted(!muted()); refresh(); });
    window.addEventListener('keydown', (e) => {
        if (e.target.tagName === 'INPUT') return;
        inst?.onKey?.(e.key, { onChange: refresh, say });
    });

    start('a');
    mountArcadeGuide(def.id, $('.notes'));
}

setup();
