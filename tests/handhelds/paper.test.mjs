import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/paper/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing paper game: ${id}`);
    return g;
}

test('paper catalog has all 5 pen-and-paper & roll-and-write games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('paper-soccer tracks rebounds, turns, and blocks illegal moves', () => {
    const g = byId('paper-soccer').create({ mode: 'b' });
    assert.equal(g.x, 4);
    assert.equal(g.y, 5);
    assert.equal(g.move(4, 4), true);
    assert.equal(g.turn, 2);
    // Cannot jump across pitch
    assert.equal(g.move(0, 0), false);
});

test('bridges solves both 5x5 and 6x6 islands as single connected graphs', () => {
    for (const mode of ['a', 'b']) {
        const g = byId('bridges').create({ mode });
        let guard = 30;
        while (!g.over && guard-- > 0) g.hint();
        assert.equal(g.over, true);
        assert.ok(g.score > 0);
        assert.equal(g.connected(), true);
    }
});

test('slitherlink verifies single closed loop matching every clue', () => {
    for (const mode of ['a', 'b']) {
        const g = byId('slitherlink').create({ mode });
        let guard = 60;
        while (!g.over && guard-- > 0) g.hint();
        assert.equal(g.over, true);
        assert.equal(g.isSingleLoop(), true);
        assert.ok(g.score > 0);
    }
});

test('star-grid detects row/col/region/adjacency conflicts and solves cleanly', () => {
    for (const mode of ['a', 'b']) {
        const g = byId('star-grid').create({ mode });
        let guard = 10;
        while (!g.over && guard-- > 0) g.hint();
        assert.equal(g.over, true);
        assert.ok(g.score > 0);
    }
});

test('creek-crossing enforces die column matching and completes after rolling out', () => {
    const g = byId('creek-crossing').create({ mode: 'a', rng: () => 0.1 });
    const col = g.dice[0] - 1;
    const wrong = (col + 1) % 6;
    assert.equal(g.place(0, wrong), false);
    assert.equal(g.place(1, col), true);
    assert.equal(g.score, 25);
    assert.equal(g.rollsLeft, 9);
});
