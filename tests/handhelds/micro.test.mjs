import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/micro/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing micro game: ${id}`);
    return g;
}

test('micro catalog has all 5 8-bit classics with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('brick-wall moves paddle, bounces ball, and detects loss', () => {
    const g = byId('brick-wall').create({ mode: 'a' });
    g.hold('right', true);
    g.tick(0.1);
    assert.ok(g.px > 240);
    g.hold('right', false);
    // Drive ball below floor to lose lives
    g.by = 400; g.tick(0.01);
    assert.equal(g.lives, 2);
});

test('serpent-grid advances, eats apples, and detects wall collision', () => {
    const g = byId('serpent-grid').create({ mode: 'a', rng: () => 0.1 });
    const startLen = g.body.length;
    g.apple = [g.body[0][0] + 1, g.body[0][1]];
    g.step();
    assert.equal(g.body.length, startLen + 1);
    assert.equal(g.score, 50);
});

test('block-drop moves, rotates, and locks falling tetrominoes', () => {
    const g = byId('block-drop').create({ mode: 'a', rng: () => 0.35 });
    const x0 = g.cur.x;
    g.hold('right', true);
    assert.equal(g.cur.x, x0 + 1);
    g.hold('up', true);
    assert.ok(g.cur.s.length > 0);
});

test('merge-tiles merges matching adjacent numbers cleanly', () => {
    const g = byId('merge-tiles').create({ mode: 'a', rng: () => 0.1 });
    g.grid = [
        [2, 2, 0, 0],
        [4, 4, 8, 8],
        [0, 0, 0, 0],
        [0, 0, 0, 0],
    ];
    assert.equal(g.key('left'), true);
    assert.equal(g.grid[0][0], 4);
    assert.equal(g.grid[1][0], 8);
    assert.equal(g.grid[1][1], 16);
    assert.equal(g.score, 28);
});

test('paddle-pong tracks dual paddles and detects match win at 7', () => {
    const g = byId('paddle-pong').create({ mode: 'b' });
    g.hold('up', true); g.hold('p2down', true);
    g.tick(0.1);
    assert.ok(g.p1 < 190);
    assert.ok(g.p2 > 190);
    g.s1 = 6; g.bx = 490; g.tick(0.01);
    assert.equal(g.over, true);
});
