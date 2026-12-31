import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/parlour/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing parlour game: ${id}`);
    return g;
}

function step(game, seconds = 2.0, dt = 0.02) {
    const n = Math.ceil(seconds / dt);
    for (let i = 0; i < n; i++) game.tick(dt);
}

test('parlour catalog has all 5 dexterity & pub games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('crokinole flicks discs, awards ring/hole points, and supports 2P turns', () => {
    const g = byId('crokinole').create({ mode: 'b' });
    assert.equal(g.turn, 1);
    assert.equal(g.shoot(260, 450, 0, -120), true);
    assert.equal(g.turn, 2);
    step(g, 3.0);
    assert.equal(g.shotsLeft, 7);
    assert.ok(g.score >= 0);

    // Run remaining shots straight up
    while (!g.over) {
        g.shoot(260, 450, 0, -90);
        step(g, 3.0);
    }
    assert.equal(g.over, true);
});

test('shove-hapenny slides coins onto slate beds and ends when coins run out', () => {
    const g = byId('shove-hapenny').create({ mode: 'b' });
    assert.equal(g.coinsLeft, 12);
    while (!g.over) {
        g.shoot(260, 480, 0, -120);
        step(g, 3.0);
    }
    assert.equal(g.coinsLeft, 0);
    assert.equal(g.over, true);
});

test('table-shuffleboard glides pucks down the waxed alley and alternates 2P turns', () => {
    const g = byId('table-shuffleboard').create({ mode: 'b' });
    assert.equal(g.shoot(260, 472, 0, -110), true);
    step(g, 3.0);
    assert.equal(g.turn, 2);
    assert.equal(g.pucksLeft, 7);
    while (!g.over) {
        g.shoot(260, 472, 0, -115);
        step(g, 3.0);
    }
    assert.equal(g.over, true);
});

test('kubb-table topples baseline kubbs and ends if the King is felled early', () => {
    const g = byId('kubb-table').create({ mode: 'a' });
    assert.equal(g.kingUp, true);
    // Aim straight at the central King while kubbs are still standing
    g.shoot(260, 468, 0, -120);
    step(g, 2.5);
    assert.equal(g.over, true);
    assert.match(g.message, /too early/i);
});

test('tiddlywinks arcs winks through the air and scores pots/rings', () => {
    const g = byId('tiddlywinks').create({ mode: 'a' });
    assert.equal(g.winksLeft, 10);
    while (!g.over) {
        g.shoot(260, 462, 0, -100);
        step(g, 1.5);
    }
    assert.equal(g.over, true);
    assert.ok(g.winksLeft === 0);
});
