import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/studio/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing studio game: ${id}`);
    return g;
}

test('studio catalog has all 5 art & optical games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('pixel-mosaic advances when sprite pattern matches 100%', () => {
    const g = byId('pixel-mosaic').create({ mode: 'a' });
    g.board = g.target.bits.slice();
    g.board[0] ^= 1;
    assert.equal(g.toggle(0), true);
    assert.equal(g.score, 250);
    assert.equal(g.idx, 1);
});

test('lite-pegs toggles backlit pegs and updates glow score', () => {
    const g = byId('lite-pegs').create({ mode: 'a' });
    const n0 = g.litCount;
    g.toggle(0);
    assert.equal(g.litCount, n0 + 1);
    assert.equal(g.score, (n0 + 1) * 10);
});

test('spiro-gear stamps patterns and rotates hue', () => {
    const g = byId('spiro-gear').create({ mode: 'a' });
    const h0 = g.hue;
    g.stamp();
    assert.equal(g.stamps, 1);
    assert.equal(g.score, 100);
    assert.notEqual(g.hue, h0);
});

test('sym-tile validates mirrored right half pattern', () => {
    const g = byId('sym-tile').create({ mode: 'a' });
    for (let r = 0; r < 4; r++) {
        g.right[r * 2] = g.left[r * 2 + 1];
        g.right[r * 2 + 1] = g.left[r * 2];
    }
    g.right[0] ^= 1;
    assert.equal(g.toggle(0, 0), true);
    assert.equal(g.score, 250);
});

test('color-mix awards max bonus for exact RGB match', () => {
    const g = byId('color-mix').create({ mode: 'a', rng: () => 0.3 });
    g.r = g.target.r; g.g = g.target.g; g.b = g.target.b;
    assert.equal(g.submit(), 300);
    assert.equal(g.score, 300);
});
