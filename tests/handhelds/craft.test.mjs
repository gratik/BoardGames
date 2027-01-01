import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/craft/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing craft game: ${id}`);
    return g;
}

test('craft catalog has all 5 geometric craft games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('tangram-fit completes a silhouette after all 7 tans are locked', () => {
    const g = byId('tangram-fit').create({ mode: 'a' });
    for (const p of g.pieces) g.togglePiece(p.id);
    assert.equal(g.shape.name, 'Sailboat');
    assert.ok(g.score >= 330);
});

test('pentomino-pack solves L-Tray when exact 5 cells are toggled', () => {
    const g = byId('pentomino-pack').create({ mode: 'a' });
    for (const cell of [...g.target]) g.toggle(cell);
    assert.equal(g.score, 150);
    assert.match(g.roundLabel, /Tray 2/);
});

test('fold-mirror validates unfolded hole counts', () => {
    const g = byId('fold-mirror').create({ mode: 'a' });
    assert.equal(g.guess(g.current.answer), true);
    assert.equal(g.score, 120);
});

test('hex-mosaic aligns all 6 tiles to 0 degrees', () => {
    const g = byId('hex-mosaic').create({ mode: 'a' });
    g.rots.forEach((r, idx) => {
        const turns = (6 - r) % 6;
        for (let t = 0; t < turns; t++) g.rotate(idx);
    });
    assert.equal(g.over, true);
});

test('quilt-block advances when quadrants match target pattern', () => {
    const g = byId('quilt-block').create({ mode: 'a' });
    g.target.forEach((want, i) => {
        while (g.dirs[i] !== want) g.turn(i);
    });
    assert.equal(g.score, 150);
    assert.match(g.roundLabel, /Hourglass/);
});
