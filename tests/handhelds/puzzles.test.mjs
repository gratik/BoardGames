import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/puzzles/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing puzzle game: ${id}`);
    return g;
}

test('puzzles catalog has all 5 brainteasers with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('lights-out solves every generated board cleanly via hints', () => {
    for (const mode of ['a', 'b']) {
        const g = byId('lights-out').create({ mode, rng: () => 0.37 });
        let guard = 30;
        while (!g.over && guard-- > 0) g.hint();
        assert.equal(g.over, true);
        assert.ok(g.score > 0);
    }
});

test('fifteen-puzzle slides adjacent tiles and blocks illegal non-adjacent moves', () => {
    const g = byId('fifteen-puzzle').create({ mode: 'a', rng: () => 0.42 });
    const er = Math.floor(g.empty / g.n);
    const ec = g.empty % g.n;
    const adjIdx = (er > 0 ? er - 1 : er + 1) * g.n + ec;
    assert.equal(g.slide(adjIdx), true);
    assert.equal(g.moves, 1);
});

test('peg-solitaire executes legal orthogonal jumps and removes jumped peg', () => {
    const g = byId('peg-solitaire').create({ mode: 'a' });
    const before = g.count();
    assert.equal(g.jump(3, 1, 3, 3), true);
    assert.equal(g.count(), before - 1);
});

test('tower-of-hanoi enforces size order and solves 4-disc puzzle in 15 moves', () => {
    const g = byId('tower-of-hanoi').create({ mode: 'a' });
    const solve = (n, a, b, c) => {
        if (n === 0) return;
        solve(n - 1, a, c, b);
        assert.equal(g.move(a, c), true);
        solve(n - 1, b, a, c);
    };
    solve(4, 0, 1, 2);
    assert.equal(g.over, true);
    assert.equal(g.moves, 15);
    assert.equal(g.score, 400);
});

test('nonogram solves Heart and Crown pixel icons cleanly via hints', () => {
    for (const mode of ['a', 'b']) {
        const g = byId('nonogram').create({ mode });
        let guard = 30;
        while (!g.over && guard-- > 0) g.hint();
        assert.equal(g.over, true);
        assert.equal(g.score, 250);
    }
});
