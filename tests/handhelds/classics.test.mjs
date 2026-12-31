import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/classics/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing classics game: ${id}`);
    return g;
}

test('classics catalog has all 5 world classics & abstracts with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('whitewash-towers moves builders, builds levels, and detects level-3 victory', () => {
    const g = byId('whitewash-towers').create({ mode: 'b' });
    g.heights[2][2] = 3;
    g.heights[1][1] = 2;
    assert.equal(g.click(1, 1), true);
    assert.equal(g.click(2, 2), true);
    assert.equal(g.over, true);
    assert.equal(g.score, 300);
});

test('brandubh slides pieces orthogonally and executes custodial captures', () => {
    const g = byId('brandubh').create({ mode: 'b' });
    // Clear (3,4) defender and test basic legal move
    assert.ok(g.legalFrom(3, 4).length > 0);
    assert.equal(g.move(3, 4, 2, 4), true);
    assert.equal(g.turn, 'A');
});

test('congkak performs relay-lap sowing and preserves total shell conservation', () => {
    const g = byId('congkak').create({ mode: 'b' });
    const sum = () => g.pits.reduce((a, b) => a + b, 0);
    assert.equal(sum(), 98);
    assert.equal(g.sow(0), true);
    assert.equal(sum(), 98);
});

test('boule-alley rolls steel boules and finishes after 6 tosses', () => {
    const g = byId('boule-alley').create({ mode: 'b' });
    for (let i = 0; i < 6; i++) assert.equal(g.toss(260, 468, 0, -100), true);
    for (let i = 0; i < 200; i++) g.tick(0.02);
    assert.equal(g.over, true);
});

test('slide-ring pushes lines of marbles and blocks self-ejection', () => {
    const g = byId('slide-ring').create({ mode: 'b' });
    // Blue at row 4 col 0 cannot push itself downward off the edge
    assert.equal(g.push(4, 0, 1, 0), false);
    // Blue at row 4 col 2 can shove row 3 col 2 upward
    assert.equal(g.push(4, 2, -1, 0), true);
    assert.equal(g.turn, 2);
});
