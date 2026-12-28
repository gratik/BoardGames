import { test } from 'node:test';
import assert from 'node:assert/strict';
import hose from '../../src/BoardGames.App/wwwroot/handhelds/games/hose-there.js';
import { MISS_HOLD } from '../../src/BoardGames.App/wwwroot/handhelds/rules.js';

function start(mode = 'a') {
    const game = hose.create({ mode, rng: () => 0 });
    game.nextFire = game.nextLeak = 100;
    return game;
}

test('Hose There? The two pairs of buttons move independently and stop at the ends', () => {
    const g = start();
    for (let i = 0; i < 5; i++) g.press('up');
    assert.deepEqual([g.otter, g.rung], [1, 3]);
    for (let i = 0; i < 5; i++) g.press('right');
    assert.deepEqual([g.otter, g.rung], [3, 3]);
    for (let i = 0; i < 5; i++) { g.press('left'); g.press('down'); }
    assert.deepEqual([g.otter, g.rung], [0, 0]);
});

test('Hose There? A bulge climbs four places and fills the tank', () => {
    const g = start();
    for (let i = 0; i < 4; i++) {
        assert.ok(g.lit().includes('water' + i));
        assert.equal(g.water, 6 - i);
        g.beat();
    }
    assert.equal(g.water, 6);
    assert.ok(g.lit().includes('water0'));
});

test('Hose There? A leak cuts supply until the helper reaches that rung', () => {
    const g = start();
    g.leak = 2;
    for (let i = 0; i < 8; i++) g.beat();
    assert.deepEqual([g.misses, g.water, g.bulge], [0, 0, 0]);
    assert.ok(g.lit().includes('split2'));
    g.press('up');
    assert.equal(g.leak, 2);
    g.press('up');
    assert.ok(g.lit().includes('pig2fix'));
    g.press('down');
    g.press('down');
    g.fires.push({ lane: 1, age: 3 });
    for (let i = 0; i < 4; i++) g.beat();
    assert.equal(g.score, 0);
    assert.ok(g.lit().includes('jet1'));
    g.beat();
    assert.equal(g.score, 1);
});

test('Hose There? The pump slows, stops and wakes at the foot of the ladder', () => {
    const g = start();
    g.press('up');
    for (let i = 0; i < 4; i++) g.beat();
    assert.equal(g.bulge, 3);
    assert.ok(g.lit().includes('nod'));
    g.beat();
    assert.equal(g.bulge, 0);
    for (let i = 0; i < 8; i++) g.beat();
    assert.ok(g.lit().includes('sleep'));
    assert.deepEqual([g.water, g.bulge], [0, 0]);
    g.press('down');
    g.beat();
    assert.equal(g.bulge, 1);
});

test('Hose There? Spray catches a climbing fire even on its last beat and forgives misses', () => {
    for (const score of [199, 299, 499]) {
        const g = start();
        g.score = score;
        g.misses = 2;
        g.fires.push({ lane: 1, age: 0 });
        for (let i = 0; i < 3; i++) g.beat();
        assert.ok(g.lit().includes('fire1-1'));
        g.press('left');
        for (let i = 0; i < 4; i++) g.beat();
        assert.ok(g.lit().includes('fire1-2'));
        g.press('right');
        g.beat();
        g.beat();
        assert.deepEqual([g.score, g.misses], [score + 1, score === 299 ? 2 : 0]);
    }
});

test('Hose There? A roof fire freezes play once, and the third ends it', () => {
    const g = start();
    for (let i = 1; i <= 3; i++) {
        g.fires.push({ lane: 0, age: 7 });
        g.beat();
        assert.deepEqual(g.missed, ['flare0', 'ouch1']);
        g.update(MISS_HOLD - 1);
        g.press('up');
        g.press('left');
        assert.deepEqual([g.rung, g.otter, g.misses], [0, 1, i]);
        g.update(1);
        assert.equal(g.over, i === 3);
        if (!g.over) assert.equal(g.fires.length, 0);
    }
});

test('Hose There? B brings fires and high leaks sooner', () => {
    const a = hose.create({ rng: () => 0 });
    const b = hose.create({ mode: 'b', rng: () => 0 });
    assert.ok(b.beatMs() < a.beatMs());
    for (let i = 0; i < 6; i++) { a.beat(); b.beat(); }
    assert.deepEqual([a.leak, b.leak], [0, 2]);
    assert.ok(b.nextFire < a.nextFire);
    for (const id of hose.still) assert.ok(id in hose.art().segments);
});

// Exercise the actual console listeners without a browser or an audio device.
test('Hose There? Keys and taps agree, and hiding the tab pauses a partial beat', async t => {
    const listeners = {};
    const listen = (type, fn) => { listeners[type] = fn; };
    const element = () => ({
        dataset: {}, style: { setProperty() {} }, classList: { add() {}, toggle() {}, remove() {} },
        setAttribute() {}, append() {}, querySelectorAll: () => [],
        addEventListener(type, fn) { this[type] = fn; },
        getBoundingClientRect: () => ({ left: 0, top: 0, width: 480, height: 612 }),
    });
    const nodes = {};
    const get = selector => nodes[selector] ??= element();
    let frame, game;
    const create = hose.create;
    t.mock.method(hose, 'create', options => (game = create(options)));
    const globals = {
        document: { body: element(), documentElement: element(), createElement: element,
            querySelector: get, querySelectorAll: () => [], addEventListener: listen },
        addEventListener: listen, requestAnimationFrame: fn => { frame = fn; },
        location: { search: '?game=hose-there' }, matchMedia: () => ({ matches: true }),
        localStorage: { getItem: key => key === 'ttt_muted' ? 'true' : null },
    };
    for (const [name, value] of Object.entries(globals)) {
        const old = Object.getOwnPropertyDescriptor(globalThis, name);
        Object.defineProperty(globalThis, name, { configurable: true, value });
        t.after(() => old ? Object.defineProperty(globalThis, name, old) : delete globalThis[name]);
    }
    await import('../../src/BoardGames.App/wwwroot/handhelds/main.js');
    frame(0);
    get('#game-a').click();
    const key = key => listeners.keydown({ key, preventDefault() {} });
    const tap = (clientX, clientY) => get('#screen').pointerdown({ clientX, clientY, preventDefault() {} });
    key('W');
    key('ArrowRight');
    assert.deepEqual([game.rung, game.otter], [1, 2]);
    tap(30, 290);
    tap(30, 463);
    assert.deepEqual([game.rung, game.otter], [0, 1]);
    tap(450, 20);
    tap(450, 461);
    assert.deepEqual([game.rung, game.otter], [1, 2]);
    key('s');
    key('ArrowLeft');
    frame(80);
    document.hidden = true;
    listeners.visibilitychange();
    frame(10000);
    key('w');
    assert.deepEqual([game.rung, game.otter, game.sinceBeat], [0, 1, 80]);
    document.hidden = false;
    listeners.visibilitychange();
    assert.equal(document.body.dataset.state, 'paused');
    t.mock.method(performance, 'now', () => 10000);
    get('#pause').click();
    frame(10020);
    assert.equal(game.sinceBeat, 100);
});
