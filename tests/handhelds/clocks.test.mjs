import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/clocks/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing clock game: ${id}`);
    return g;
}

test('clocks catalog has all 5 horology games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('analog-read creates 4 unique options including exact answer under constant rng', () => {
    const g = byId('analog-read').create({ mode: 'b', rng: () => 0.25 });
    assert.equal(g.options.length, 4);
    assert.equal(new Set(g.options).size, 4);
    assert.ok(g.options.includes(g.answer));
    assert.equal(g.guess(g.answer), true);
    assert.equal(g.score, 100);
});

test('sundial-arc scores exact solar hour match', () => {
    const g = byId('sundial-arc').create({ mode: 'a', rng: () => 0.5 });
    assert.equal(g.choices.length, 4);
    assert.equal(g.guess(g.hour), true);
    assert.equal(g.score, 150);
});

test('stop-split awards points on exact stop timing', () => {
    const g = byId('stop-split').create({ mode: 'a', rng: () => 0.2 });
    g.toggle(); // start
    g.step(g.target);
    g.toggle(); // stop right on target
    assert.equal(g.score, 200);
});

test('chess-tempo alternates clocks and ends on flag fall', () => {
    const g = byId('chess-tempo').create({ mode: 'b' });
    g.press(0);
    assert.equal(g.turn, 1);
    g.press(1);
    assert.equal(g.turn, 0);
    g.step(30);
    assert.equal(g.over, true);
});

test('metronome-beat awards timing score across taps', () => {
    const g = byId('metronome-beat').create({ mode: 'a' });
    g.tap();
    assert.equal(g.score, 100);
    g.step(60 / g.bpm);
    g.tap();
    assert.ok(g.score >= 240);
});
