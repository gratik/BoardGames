import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/electromech/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing electromech game: ${id}`);
    return g;
}

function deterministicRng(seed = 12345) {
    let s = seed >>> 0;
    return () => {
        s = (Math.imul(s, 1664525) + 1013904223) >>> 0;
        return s / 4294967296;
    };
}

test('skee-roll launches balls, scores every roll, and ends after 9 balls', () => {
    const g = byId('skee-roll').create({ mode: 'a' });
    assert.equal(g.ballsLeft, 9);
    for (let i = 0; i < 9; i++) {
        g.hold('fire', true);
        g.tick(0.35);
        g.hold('fire', false);
        for (let t = 0; t < 150 && g.ball; t++) g.tick(0.02);
    }
    assert.equal(g.over, true);
    assert.ok(g.score >= 90);
});

test('pachinko launches steel balls and resolves scoring deterministically', () => {
    const g = byId('pachinko').create({ mode: 'a', rng: deterministicRng(7) });
    assert.equal(g.ballsLeft, 15);
    g.press('fire');
    assert.equal(g.ballsLeft, 14);
    assert.equal(g.balls.length, 1);
    for (let t = 0; t < 400 && g.balls.length > 0; t++) g.tick(0.02);
    assert.ok(g.score >= 10);
});

test('bumper-table plunges, flips, scores, and tracks multiplier', () => {
    const g = byId('bumper-table').create({ mode: 'b', rng: deterministicRng(9) });
    assert.equal(g.mult, 2);
    g.press('fire');
    assert.ok(g.ball);
    g.hold('left', true);
    g.hold('right', true);
    for (let t = 0; t < 400 && !g.over; t++) {
        g.tick(0.02);
        if (!g.ball && !g.over) g.press('fire');
    }
    assert.ok(g.score >= 0);
    assert.equal(g.ballsLeft <= 3, true);
});

test('claw-crane drops tongs, returns to chute, and spends tokens', () => {
    const g = byId('claw-crane').create({ mode: 'a', rng: deterministicRng(11) });
    assert.equal(g.tokens, 5);
    // Aim directly over the first prize and drop.
    g.x = g.prizes[0].x;
    g.press('fire');
    assert.equal(g.phase, 'drop');
    assert.equal(g.tokens, 4);
    for (let t = 0; t < 350 && g.phase !== 'aim'; t++) g.tick(0.02);
    assert.ok(g.score > 0, 'Centered drop over first prize should score');
});

test('mole-patrol spawns moles, scores whacks, and ends on 45s rush', () => {
    const g = byId('mole-patrol').create({ mode: 'a', rng: () => 0.5 });
    g.tick(0.5);
    const active = g.holes.findIndex((h) => h.kind === 'mole');
    assert.ok(active >= 0);
    g.whack(active);
    assert.ok(g.score >= 100);
    for (let t = 0; t < 2500 && !g.over; t++) g.tick(0.02);
    assert.equal(g.over, true);
});
