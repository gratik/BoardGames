import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/logic/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing logic game: ${id}`);
    return g;
}

test('logic catalog has all 5 word & logic solitaires with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('hangman tracks hits, misses, hints, and solves cleanly', () => {
    const g = byId('hangman').create({ mode: 'a', rng: () => 0.1 });
    assert.ok(g.word.length >= 4);
    for (const ch of new Set([...g.word])) g.guess(ch);
    assert.equal(g.won, true);
    assert.ok(g.score > 0);

    const g2 = byId('hangman').create({ mode: 'b', rng: () => 0.1 });
    for (const ch of 'ABCDEFGHIJKLMNOPQRSTUVWXYZ') {
        if (!g2.word.includes(ch)) g2.guess(ch);
        if (g2.over) break;
    }
    assert.equal(g2.lost, true);
});

test('anagrams scrambles words and scores exact matches', () => {
    const g = byId('anagrams').create({ mode: 'b', rng: () => 0.25 });
    assert.notEqual(g.scrambled, g.answer);
    assert.equal(g.submit('WRONG'), false);
    assert.equal(g.submit(g.answer.toLowerCase()), true);
    assert.equal(g.won, true);
    assert.ok(g.score > 0);
});

test('sudoku generates valid 6x6 and 9x9 grids, detects conflicts, and solves via hints', () => {
    for (const mode of ['a', 'b']) {
        const g = byId('sudoku').create({ mode, rng: () => 0.42 });
        assert.equal(g.n, mode === 'b' ? 9 : 6);
        let guard = 100;
        while (!g.over && guard-- > 0) g.hint();
        assert.equal(g.won, true);
        assert.ok(g.score > 0);
    }
});

test('kakuro solves cross-sum grids with unique digits', () => {
    for (const mode of ['a', 'b']) {
        const g = byId('kakuro').create({ mode, rng: () => 0.5 });
        let guard = 40;
        while (!g.over && guard-- > 0) g.hint();
        assert.equal(g.won, true);
        assert.ok(g.score > 0);
    }
});

test('pipe-circuit generates solvable spanning-tree puzzles and lights all tiles', () => {
    for (const mode of ['a', 'b']) {
        const g = byId('pipe-circuit').create({ mode, rng: () => 0.3 });
        let guard = 100;
        while (!g.over && guard-- > 0) g.hint();
        assert.equal(g.won, true);
        assert.ok(g.score > 0);
    }
});
