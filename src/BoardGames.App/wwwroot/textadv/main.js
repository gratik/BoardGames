if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
import { best, keep } from '../handhelds/scores.js';
import { muted, setMuted } from '../handhelds/beeps.js';
import { mountArcadeGuide } from '../handhelds/guide.js';

const $ = (s) => document.querySelector(s);
const wanted = new URLSearchParams(location.search).get('game');
let def = GAMES.find((g) => g.id === wanted) ?? GAMES[0];
let game = null;
let toneIdx = 0;
const TONES = [['green', 'Green CRT'], ['amber', 'Amber CRT'], ['paper', 'Paper Desk']];
let audioCtx = null;

function clickKey(freq = 640) {
    if (muted()) return;
    try {
        audioCtx = audioCtx || new (window.AudioContext || window.webkitAudioContext)();
        const t = audioCtx.currentTime;
        const o = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        o.type = 'square'; o.frequency.setValueAtTime(freq, t);
        g.gain.setValueAtTime(0.001, t);
        g.gain.linearRampToValueAtTime(0.025, t + 0.004);
        g.gain.exponentialRampToValueAtTime(0.001, t + 0.028);
        o.connect(g).connect(audioCtx.destination);
        o.start(t); o.stop(t + 0.032);
    } catch { /* ignore */ }
}

function renderMeta() {
    document.title = `${def.name} · Interactive Fiction Archive`;
    $('#name').textContent = def.name;
    $('#ta-kicker').textContent = `${def.eraYear} · ${def.eraLabel.toUpperCase()}`;
    $('#tagline').textContent = def.tagline;
    $('#controls').textContent = def.controls;
    $('#about').textContent = def.about;
    $('#hist-title').textContent = `${def.eraLabel} (${def.eraYear})`;
    $('#hist-body').textContent = def.history;
    $('#hist-parser').textContent = `Parser craft: ${def.parserNote}`;
    $('#ta-banner').innerHTML = def.bannerSvg;

    const how = $('#how'); how.innerHTML = '';
    for (const line of def.how) { const li = document.createElement('li'); li.textContent = line; how.appendChild(li); }
    const plats = $('#ta-plats'); plats.innerHTML = '';
    for (const p of def.platforms) { const s = document.createElement('span'); s.className = 'ta-plat'; s.textContent = p; plats.appendChild(s); }
    document.querySelectorAll('.ta-tab').forEach((b) => b.classList.toggle('is-active', b.dataset.id === def.id));
}

function renderState() {
    if (game.over && game.score > 0) keep(def.id, 'a', game.score);
    $('#stat-score').textContent = `Score ${game.score}/100`;
    $('#stat-turns').textContent = `Turns ${game.turns}`;
    $('#stat-best').textContent = `Best ${best(def.id, 'a')}`;
    $('#sound').textContent = muted() ? '🔇 Sound off' : '🔊 Sound on';

    const logEl = $('#ta-log');
    logEl.innerHTML = '';
    for (const e of game.log) {
        const p = document.createElement('p');
        p.className = `ta-entry is-${e.kind}`;
        p.textContent = e.text;
        logEl.appendChild(p);
    }
    logEl.scrollTop = logEl.scrollHeight;

    const quick = $('#ta-quick');
    quick.innerHTML = '';
    for (const cmd of game.quick) {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'ta-chip'; b.textContent = cmd;
        b.addEventListener('click', () => submit(cmd));
        quick.appendChild(b);
    }

    const inv = $('#ta-inv'); inv.innerHTML = '';
    if (game.inventory.length === 0) { const li = document.createElement('li'); li.textContent = '(empty hands)'; inv.appendChild(li); }
    else for (const item of game.inventory) { const li = document.createElement('li'); li.textContent = item; inv.appendChild(li); }

    const map = $('#ta-map'); map.innerHTML = '';
    for (const cell of game.mapCells) {
        const d = document.createElement('div');
        if (!cell) { d.style.visibility = 'hidden'; map.appendChild(d); continue; }
        const seen = game.visited.has(cell.id);
        const here = game.roomId === cell.id;
        d.className = `ta-cell${seen ? ' is-seen' : ''}${here ? ' is-here' : ''}`;
        d.textContent = seen ? cell.label : '?';
        map.appendChild(d);
    }
}

function submit(cmd) {
    clickKey(game.over ? 440 : 680);
    game.run(cmd);
    renderState();
    $('#ta-input').focus();
}

function start() {
    game = def.create({ mode: 'a' });
    renderMeta();
    renderState();
}

function setup() {
    const tabs = $('#ta-tabs');
    for (const g of GAMES) {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'ta-tab'; b.dataset.id = g.id;
        b.textContent = `${g.name} (${g.eraYear})`;
        b.addEventListener('click', () => {
            def = g;
            start();
            document.querySelector('.arcade-guide')?.remove();
            mountArcadeGuide(def.id, $('.notes'));
        });
        tabs.appendChild(b);
    }
    $('#ta-form').addEventListener('submit', (e) => {
        e.preventDefault();
        const input = $('#ta-input');
        const val = input.value;
        input.value = '';
        submit(val);
    });
    $('#new-game').addEventListener('click', start);
    $('#btn-theme').addEventListener('click', () => {
        toneIdx = (toneIdx + 1) % TONES.length;
        const [tone, label] = TONES[toneIdx];
        $('#ta-shell').dataset.tone = tone;
        $('#btn-theme').textContent = label;
    });
    $('#sound').addEventListener('click', () => { setMuted(!muted()); renderState(); });
    start();
    mountArcadeGuide(def.id, $('.notes'));
}

setup();
