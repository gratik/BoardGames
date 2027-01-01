// Fast contract and SVG path validation across every handheld, tabletop, and Vectrex cartridge.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { GAMES as HANDHELDS } from '../../src/BoardGames.App/wwwroot/handhelds/games.js';
import { shellFor } from '../../src/BoardGames.App/wwwroot/handhelds/shells.js';
import { GAMES as TABLETOPS } from '../../src/BoardGames.App/wwwroot/tabletops/games.js';
import { tabletopShellFor } from '../../src/BoardGames.App/wwwroot/tabletops/shells.js';
import { GAMES as VECTREX } from '../../src/BoardGames.App/wwwroot/vectrex/games.js';
import { GAMES as ELECTROMECH } from '../../src/BoardGames.App/wwwroot/electromech/games.js';
import { GAMES as LOGIC } from '../../src/BoardGames.App/wwwroot/logic/games.js';
import { GAMES as PARLOUR } from '../../src/BoardGames.App/wwwroot/parlour/games.js';
import { GAMES as PAPER } from '../../src/BoardGames.App/wwwroot/paper/games.js';
import { GAMES as SYNTH } from '../../src/BoardGames.App/wwwroot/synth/games.js';
import { GAMES as CLASSICS } from '../../src/BoardGames.App/wwwroot/classics/games.js';
import { GAMES as SPORTS } from '../../src/BoardGames.App/wwwroot/sports/games.js';
import { GAMES as PUZZLES } from '../../src/BoardGames.App/wwwroot/puzzles/games.js';
import { GAMES as MICRO } from '../../src/BoardGames.App/wwwroot/micro/games.js';
import { GAMES as REFLEX } from '../../src/BoardGames.App/wwwroot/reflex/games.js';
import { GAMES as CIPHER } from '../../src/BoardGames.App/wwwroot/cipher/games.js';
import { GAMES as SCIENCE } from '../../src/BoardGames.App/wwwroot/science/games.js';
import { GAMES as CARNIVAL } from '../../src/BoardGames.App/wwwroot/carnival/games.js';
import { GAMES as NAV } from '../../src/BoardGames.App/wwwroot/nav/games.js';
import { GAMES as TERMINAL } from '../../src/BoardGames.App/wwwroot/terminal/games.js';
import { GAMES as STUDIO } from '../../src/BoardGames.App/wwwroot/studio/games.js';
import { GAMES as ATLAS } from '../../src/BoardGames.App/wwwroot/atlas/games.js';
import { GAMES as THEORY } from '../../src/BoardGames.App/wwwroot/theory/games.js';
import { GAMES as CLOCKS } from '../../src/BoardGames.App/wwwroot/clocks/games.js';
import { GAMES as CRAFT } from '../../src/BoardGames.App/wwwroot/craft/games.js';
import { GAMES as SCRIPTS } from '../../src/BoardGames.App/wwwroot/scripts/games.js';
import { GAMES as SKY } from '../../src/BoardGames.App/wwwroot/sky/games.js';
import { GAMES as MICRO8 } from '../../src/BoardGames.App/wwwroot/micro8/games.js';
import { GAMES as TEXTADV } from '../../src/BoardGames.App/wwwroot/textadv/games.js';

const CMD_ARITY = {
    M: 2, L: 2, T: 2,
    H: 1, V: 1,
    C: 6,
    S: 4, Q: 4,
    A: 7,
    Z: 0,
};

/** Validates SVG path `d` syntax and command argument counts without a browser. */
function validatePathData(d, context) {
    assert.equal(typeof d, 'string', `${context}: path d must be a string`);
    const tokens = d.match(/[a-zA-Z]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?/g);
    assert.ok(tokens && tokens.length > 0, `${context}: empty path data`);
    let i = 0;
    let cmd = null;
    while (i < tokens.length) {
        if (/^[a-zA-Z]$/.test(tokens[i])) {
            cmd = tokens[i++];
            const upper = cmd.toUpperCase();
            assert.ok(upper in CMD_ARITY, `${context}: unknown SVG command "${cmd}" in "${d}"`);
            const arity = CMD_ARITY[upper];
            if (arity === 0) continue;
            let count = 0;
            while (i < tokens.length && !/^[a-zA-Z]$/.test(tokens[i])) {
                assert.ok(Number.isFinite(Number(tokens[i])), `${context}: non-numeric token "${tokens[i]}"`);
                i++;
                count++;
            }
            assert.ok(count > 0 && count % arity === 0, `${context}: command "${cmd}" expects multiples of ${arity} numbers, got ${count} in "${d}"`);
        } else {
            assert.fail(`${context}: unexpected token "${tokens[i]}" before command in "${d}"`);
        }
    }
}

function validateSvgMarkup(svg, context) {
    if (!svg) return;
    assert.equal(typeof svg, 'string', `${context}: SVG markup must be a string`);
    for (const match of svg.matchAll(/\bd="([^"]*)"/g)) {
        validatePathData(match[1], context);
    }
}

function assertUniqueIds(games, label) {
    const seen = new Set();
    for (const g of games) {
        assert.ok(g.id && typeof g.id === 'string', `${label}: missing id`);
        assert.ok(!seen.has(g.id), `${label}: duplicate id "${g.id}"`);
        seen.add(g.id);
    }
}

test('handhelds satisfy metadata contracts and have valid SVG paths', () => {
    assert.ok(HANDHELDS.length > 0);
    assertUniqueIds(HANDHELDS, 'handhelds');
    for (const g of HANDHELDS) {
        assert.ok(g.name && g.tagline, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
        assert.ok(Array.isArray(g.still), `${g.id}: missing still[]`);
        assert.equal(typeof g.create, 'function', `${g.id}: missing create()`);
        assert.equal(typeof g.art, 'function', `${g.id}: missing art()`);
        const art = g.art();
        validateSvgMarkup(art.print, `${g.id}:print`);
        assert.ok(art.segments && typeof art.segments === 'object', `${g.id}: missing art.segments`);
        for (const [segId, markup] of Object.entries(art.segments)) {
            validateSvgMarkup(markup, `${g.id}:seg:${segId}`);
        }
        const shell = shellFor(g);
        assert.ok(shell.type && shell.label && shell.body && shell.plate && shell.accent && shell.btn, `${g.id}: invalid shell`);
    }
});

test('tabletops satisfy metadata contracts and have valid SVG paths', () => {
    assert.ok(TABLETOPS.length > 0);
    assertUniqueIds(TABLETOPS, 'tabletops');
    for (const g of TABLETOPS) {
        assert.ok(g.name && g.tagline && g.scores, g.id);
        assert.ok(g.like?.name && Number.isInteger(g.like?.year), `${g.id}: missing like`);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
        assert.ok(Array.isArray(g.drops) && g.drops.length === 2, `${g.id}: drops must have 2 entries`);
        assert.ok(Array.isArray(g.still) && g.still.length > 0, `${g.id}: missing still[]`);
        assert.equal(typeof g.number, 'function', `${g.id}: missing number()`);
        assert.equal(typeof g.places, 'function', `${g.id}: missing places()`);
        assert.equal(typeof g.create, 'function', `${g.id}: missing create()`);
        const places = g.places();
        for (const [placeId, place] of Object.entries(places)) {
            validatePathData(place.d, `${g.id}:place:${placeId}`);
        }
        const shell = tabletopShellFor(g);
        assert.ok(shell.type && shell.label && shell.body && shell.bodyDark && shell.trim && shell.marqueeBg && shell.deck, `${g.id}: invalid tabletop shell`);
        if (g.games.duel) {
            const duel = g.create({ mode: 'duel', rng: () => 0.5 });
            assert.equal(typeof duel.control, 'function', `${g.id}: duel missing control()`);
            assert.equal(typeof duel.message, 'string', `${g.id}: duel missing message`);
        }
    }
});

test('vectrex cartridges satisfy metadata contracts', () => {
    assert.ok(VECTREX.length > 0);
    assertUniqueIds(VECTREX, 'vectrex');
    for (const g of VECTREX) {
        assert.ok(g.name && g.tagline && g.scores, g.id);
        assert.ok(g.like?.name && Number.isInteger(g.like?.year), `${g.id}: missing like`);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
        assert.equal(typeof g.create, 'function', `${g.id}: missing create()`);
        if (g.buttons !== undefined) {
            assert.ok(Array.isArray(g.buttons) && g.buttons.length === 4 && g.buttons.every((b) => typeof b === 'string' && b.length > 0), `${g.id}: buttons must have 4 labels`);
        }
        if (g.prompt !== undefined) {
            assert.ok(typeof g.prompt === 'string' && g.prompt.length > 0, `${g.id}: prompt must be non-empty string`);
        }
        if (g.overlay !== undefined) {
            assert.ok(typeof g.overlay === 'string' && g.overlay.length > 0, `${g.id}: overlay must be non-empty string`);
        }
    }
});

test('electromech cabinets satisfy metadata contracts', () => {
    assert.ok(ELECTROMECH.length > 0);
    assertUniqueIds(ELECTROMECH, 'electromech');
    for (const g of ELECTROMECH) {
        assert.ok(g.name && g.tagline && g.scores && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
        assert.equal(typeof g.create, 'function', `${g.id}: missing create()`);
        const inst = g.create({ mode: 'a', rng: () => 0.42 });
        assert.equal(typeof inst.tick, 'function', `${g.id}: missing tick()`);
        assert.equal(typeof inst.draw, 'function', `${g.id}: missing draw()`);
        assert.equal(typeof inst.hold, 'function', `${g.id}: missing hold()`);
        assert.equal(typeof inst.press, 'function', `${g.id}: missing press()`);
    }
});

test('all 23 newer standalone shelves satisfy metadata and uniqueness contracts', () => {
    const shelves = {
        logic: LOGIC,
        parlour: PARLOUR,
        paper: PAPER,
        synth: SYNTH,
        classics: CLASSICS,
        sports: SPORTS,
        puzzles: PUZZLES,
        micro: MICRO,
        reflex: REFLEX,
        cipher: CIPHER,
        science: SCIENCE,
        carnival: CARNIVAL,
        nav: NAV,
        terminal: TERMINAL,
        studio: STUDIO,
        atlas: ATLAS,
        theory: THEORY,
        clocks: CLOCKS,
        craft: CRAFT,
        scripts: SCRIPTS,
        sky: SKY,
        micro8: MICRO8,
        textadv: TEXTADV,
    };
    const globalIds = new Set([...HANDHELDS, ...TABLETOPS, ...VECTREX, ...ELECTROMECH].map((g) => g.id));
    for (const [label, games] of Object.entries(shelves)) {
        assert.ok(games.length >= 5, `${label}: expected at least 5 games`);
        assertUniqueIds(games, label);
        for (const g of games) {
            assert.ok(!globalIds.has(g.id), `Global duplicate id "${g.id}" in ${label}`);
            globalIds.add(g.id);
            assert.ok(g.id && g.name && g.tagline && g.controls && g.about, `${label}/${g.id}: missing metadata`);
            assert.ok(g.games?.a && g.games?.b, `${label}/${g.id}: missing games.a / games.b`);
            assert.ok(Array.isArray(g.how) && g.how.length > 0, `${label}/${g.id}: missing how[]`);
            assert.equal(typeof g.create, 'function', `${label}/${g.id}: missing create()`);
            const inst = g.create({ mode: 'a' });
            assert.ok(inst && typeof inst === 'object', `${label}/${g.id}: create() must return state`);
            if (typeof inst.stop === 'function') inst.stop();
        }
    }
});

test('all authored CSS stylesheets under wwwroot contain a prefers-reduced-motion guard (B-440)', async () => {
    const fs = await import('node:fs');
    const path = await import('node:path');
    const root = path.resolve('src/BoardGames.App/wwwroot');
    const missing = [];
    function walk(dir) {
        for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
            const full = path.join(dir, entry.name);
            if (entry.isDirectory()) {
                if (entry.name === 'lib') continue; // skip vendored libraries
                walk(full);
            } else if (entry.name.endsWith('.css')) {
                const css = fs.readFileSync(full, 'utf8');
                if (!css.includes('prefers-reduced-motion')) missing.push(path.relative(root, full));
            }
        }
    }
    walk(root);
    assert.deepEqual(missing, [], `Missing prefers-reduced-motion guard in: ${missing.join(', ')}`);
});

test('every standalone shelf main.js with mode toggles maintains aria-pressed state (B-434)', async () => {
    const fs = await import('node:fs');
    const path = await import('node:path');
    const root = path.resolve('src/BoardGames.App/wwwroot');
    const missing = [];
    for (const entry of fs.readdirSync(root, { withFileTypes: true })) {
        if (!entry.isDirectory()) continue;
        const mainJs = path.join(root, entry.name, 'main.js');
        if (!fs.existsSync(mainJs)) continue;
        const src = fs.readFileSync(mainJs, 'utf8');
        if (/#mode-a|#game-a/.test(src) && !src.includes('aria-pressed')) {
            missing.push(`${entry.name}/main.js`);
        }
    }
    assert.deepEqual(missing, [], `Missing aria-pressed updates on mode toggles in: ${missing.join(', ')}`);
});

test('docs/backlog-500.md keeps unique sequential B-xxx IDs (B-518)', async () => {
    const fs = await import('node:fs');
    const path = await import('node:path');
    const md = fs.readFileSync(path.resolve('docs/backlog-500.md'), 'utf8');
    const ids = [...md.matchAll(/^- \[[ x]\] `(B-(\d+))`/gm)].map((m) => Number(m[2]));
    assert.ok(ids.length >= 500, `Expected >= 500 backlog items, got ${ids.length}`);
    const seen = new Set();
    const dups = [];
    for (const n of ids) {
        if (seen.has(n)) dups.push(`B-${String(n).padStart(3, '0')}`);
        seen.add(n);
    }
    assert.deepEqual(dups, [], `Duplicate backlog IDs: ${dups.join(', ')}`);
    const gaps = [];
    for (let i = 1; i < ids.length; i++) {
        if (ids[i] !== ids[i - 1] + 1) gaps.push(`${ids[i - 1]} -> ${ids[i]}`);
    }
    assert.deepEqual(gaps, [], `Non-sequential backlog IDs: ${gaps.join(', ')}`);
});

test('all 27 standalone shelf index.html pages declare lang="en" and UTF-8 charset (B-435)', async () => {
    const fs = await import('node:fs');
    const path = await import('node:path');
    const root = path.resolve('src/BoardGames.App/wwwroot');
    const shelves = [
        'handhelds', 'tabletops', 'vectrex', 'electromech',
        'logic', 'parlour', 'paper', 'synth', 'classics', 'sports', 'puzzles', 'micro',
        'reflex', 'cipher', 'science', 'carnival', 'nav', 'terminal', 'studio',
        'atlas', 'theory', 'clocks', 'craft', 'scripts', 'sky', 'micro8', 'textadv',
    ];
    const bad = [];
    for (const s of shelves) {
        const html = fs.readFileSync(path.join(root, s, 'index.html'), 'utf8');
        if (!/<html[^>]*\blang="en"/i.test(html) || !/<meta[^>]*charset="utf-8"/i.test(html)) bad.push(s);
    }
    assert.deepEqual(bad, [], `Missing lang="en" or UTF-8 charset in: ${bad.join(', ')}`);
});

test('manifest.webmanifest declares an existing maskable icon file (B-512)', async () => {
    const fs = await import('node:fs');
    const path = await import('node:path');
    const root = path.resolve('src/BoardGames.App/wwwroot');
    const manifest = JSON.parse(fs.readFileSync(path.join(root, 'manifest.webmanifest'), 'utf8'));
    const maskable = (manifest.icons || []).find((ic) => String(ic.purpose || '').includes('maskable'));
    assert.ok(maskable && maskable.src, 'manifest.webmanifest must declare a maskable icon');
    const iconFile = path.join(root, String(maskable.src).replace(/^\//, ''));
    assert.ok(fs.existsSync(iconFile), `Maskable icon missing at ${iconFile}`);
});

test('all 27 standalone shelf index.html pages provide a polite role="status" live region (B-403)', async () => {
    const fs = await import('node:fs');
    const path = await import('node:path');
    const root = path.resolve('src/BoardGames.App/wwwroot');
    const shelves = [
        'handhelds', 'tabletops', 'vectrex', 'electromech',
        'logic', 'parlour', 'paper', 'synth', 'classics', 'sports', 'puzzles', 'micro',
        'reflex', 'cipher', 'science', 'carnival', 'nav', 'terminal', 'studio',
        'atlas', 'theory', 'clocks', 'craft', 'scripts', 'sky', 'micro8', 'textadv',
    ];
    const missing = shelves.filter((s) => !fs.readFileSync(path.join(root, s, 'index.html'), 'utf8').includes('role="status"'));
    assert.deepEqual(missing, [], `Missing role="status" live region in: ${missing.join(', ')}`);
});
