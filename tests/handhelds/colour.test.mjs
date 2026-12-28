import { test } from 'node:test';
import assert from 'node:assert/strict';
import { Screen } from '../../src/BoardGames.App/wwwroot/handhelds/lcd.js';
import whale from '../../src/BoardGames.App/wwwroot/handhelds/games/thar-she-blows.js';
import garden from '../../src/BoardGames.App/wwwroot/handhelds/games/wild-goose-chase.js';

function beats(g, count = 1) {
    while (count--) g.update(g.beatMs() - g.sinceBeat);
}

for (const game of [whale, garden]) {
    test(game.name + ' has one tall pane and a drawable card', () => {
        const svg = { setAttribute(k,v) { this[k] = v; }, style: { setProperty() {} }, querySelectorAll: () => [] };
        new Screen(svg, game);
        assert.equal(svg.viewBox, '0 0 300 480');
        assert.doesNotMatch(svg.innerHTML, /hinge|undefined|NaN/);
        const { segments } = game.art();
        for (const id of game.still) assert.ok(segments[id], id);
    });

    test(game.name + ' forgives only at 300 and freezes during a miss', () => {
        const g = game.create();
        assert.deepEqual(g.forgivenAt, [300]);
        assert.match(game.forgiven, /300/);
        g.score = 299;
        g.misses = 2;
        g.point(2);
        assert.equal(g.misses, 0);
        while (!g.hold) beats(g);
        const before = g.lit();
        g.press('right');
        g.update(1499);
        assert.deepEqual(g.lit(), before);
        g.update(1);
        assert.equal(g.hold, 0);
        assert.equal(g.misses, 1);
        assert.equal(g.score, 301);
        assert.equal(g.sinceBeat, 0);
    });
}

test('The landing arrow gives a full beat to catch. The next presses steer the spout.', () => {
    const g = whale.create({ rng: () => 0 });
    assert.ok(g.lit().includes('land0'));
    beats(g, 4);
    assert.equal(g.ball, 0);
    g.press('left');
    g.press('left');
    beats(g);
    assert.equal(g.aim, 3);
    g.press('right');
    g.press('right');
    assert.equal(g.x, 0);
    beats(g, 7);
    assert.equal(g.ball, 4);
    assert.equal(g.score, 1);
    assert.equal(g.lamps[2][4], 0);
    beats(g, 5);
    g.press('right');
    beats(g);
    assert.equal(g.misses, 1);
});

test('A clean flashing row pays once. The last lantern pays the remaining bar.', () => {
    const g = whale.create();
    beats(g, 2);
    assert.equal(g.time, 358);
    for (const y of [2,1,0]) for (let x = 0; x < 5; x++) g.strike(y,x);
    assert.equal(g.score, 5 + 10 + 30);
    g.beats = 3;
    assert.equal(g.lit().filter(id => id.startsWith('flash')).length, 5);
    g.time = 61;
    for (let x = 0; x < 5; x++) g.strike(0,x);
    assert.equal(g.score, 45 + 15 + 15);
    assert.equal(g.level, 2);
    g.strike(1,1);
    assert.equal(g.lamps[1][1], 1);
    assert.equal(g.score, 75);
});

test('An early top hit spoils the flash bonus', () => {
    const g = whale.create();
    g.strike(0,0);
    for (const y of [2,1]) for (let x = 0; x < 5; x++) g.strike(y,x);
    for (let x = 1; x < 5; x++) g.strike(0,x);
    assert.equal(g.score, 15);
});

test('Every plate rebounds the ball and leaves the other lanes open', () => {
    for (let x = 0; x < 5; x++) {
        const g = whale.create({ rng: () => x / 5 });
        g.rack();
        g.rack();
        g.lamps[2][x] = 0;
        Object.assign(g, { ball: x, goal: x, rising: true, y: 2 });
        beats(g);
        assert.equal(g.rising, false);
        assert.ok(g.lit().includes('wall'+x));
        assert.equal(g.dry, 1);
        assert.equal(g.lamps[0][x], 0);
        while (g.level === 3 && g.beats < 500) {
            for (let n = 0; n < 2; n++) {
                const key = g.advise();
                if (key) g.press(key);
            }
            beats(g);
        }
        assert.equal(g.level, 4);
        assert.equal(g.misses, 0);
    }
});

test('Fog lets a shot through only while the lamps are hidden', () => {
    const g = whale.create({ mode: 'b' });
    assert.ok(g.beatMs() < whale.create().beatMs());
    Object.assign(g, { rising: true, beats: 6 });
    assert.ok(!g.lit().includes('lamp22'));
    beats(g);
    assert.equal(g.lamps[2][2], 1);
    beats(g);
    assert.equal(g.lamps[1][2], 0);
    assert.equal(g.score, 2);
});

test('Catching every ball without aiming runs out of chances', () => {
    const g = whale.create();
    while (!g.over && g.beats < 500) {
        if (!g.aim && g.advise()) g.press(g.advise());
        beats(g);
    }
    assert.ok(g.over);
    assert.equal(g.score, 6);
});

test('Down sweeps a whole path. A quick sweep pays double and the last ribbon starts a garden.', () => {
    for (const age of [0,19]) {
        const g = garden.create({ rng: () => 0 });
        g.age = age;
        g.press('down');
        g.press('down');
        assert.equal(g.score, 0);
        g.press('down');
        assert.equal(g.score, age ? 2 : 4);
        assert.equal(g.paths[1].count, 0);
        assert.equal(g.paths[1].ribbon, false);
        for (const p of g.paths) p.ribbon = false;
        beats(g, 2);
        assert.ok(g.paths.every(p => p.ribbon));
        assert.equal(g.age, 0);
    }
});

test('A stretched neck warns for two beats. Step aside or take a nip.', () => {
    for (const step of [false,true]) {
        const g = garden.create({ rng: () => 0 });
        g.paths[1].wait = 2;
        g.press('down');
        g.press('down');
        assert.ok(g.lit().includes('honk13'));
        beats(g);
        assert.ok(g.lit().includes('honk13'));
        if (step) g.press('left');
        beats(g);
        assert.equal(g.misses, step ? 0 : 1);
        if (!step) assert.deepEqual(g.missed, ['nip12']);
    }
});

test('A returns sooner but walks slowly. B adds followers while paths are occupied.', () => {
    for (const mode of ['a','b']) {
        const g = garden.create({ mode, rng: () => 0 });
        for (let i = 0; i < 3; i++) g.press('down');
        beats(g, 3);
        assert.equal(g.paths[0].count, mode === 'a' ? 2 : 3);
        beats(g, 2);
        assert.equal(g.paths[1].count, mode === 'a' ? 1 : 0);
        beats(g, 5);
        assert.equal(g.paths[1].head, 5);
        assert.equal(g.paths[1].wait, mode === 'a' ? 2 : 5);
    }
});

test('A lost lettuce or a spent garden bar costs one miss', () => {
    for (const late of [false,true]) {
        const g = garden.create({ rng: () => 0 });
        if (late) g.age = 24;
        else Object.assign(g.paths[0], { head: 2, wait: 1 });
        beats(g);
        assert.equal(g.misses, 1);
        assert.deepEqual(g.missed, [late ? 'quick' : 'nip01']);
    }
});
