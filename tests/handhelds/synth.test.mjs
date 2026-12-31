import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/synth/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing synth game: ${id}`);
    return g;
}

test('synth catalog has all 5 pocket tech & rhythm toys with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('chime-memory advances sequence on correct tap and ends on miss', () => {
    const g = byId('chime-memory').create({ mode: 'a', rng: () => 0.1 });
    assert.equal(g.seq.length, 1);
    const first = g.seq[0];
    assert.equal(g.press(first).nextRound, true);
    assert.equal(g.seq.length, 2);
    assert.ok(g.score > 0);
    assert.equal(g.press((first + 1) % 4).ok, false);
    assert.equal(g.over, true);
});

test('pocket-drum toggles sequencer pads cleanly', () => {
    const g = byId('pocket-drum').create({ mode: 'a' });
    const before = g.activeCount();
    g.toggle(0, 2);
    assert.notEqual(g.activeCount(), before);
    g.stop();
});

test('morse-keyer matches dots and dashes and completes transmission', () => {
    const g = byId('morse-keyer').create({ mode: 'a' });
    while (!g.over) {
        for (const ch of g.expected) g.tap(ch);
    }
    assert.equal(g.over, true);
    assert.equal(g.score, g.letters.length * 100);
});

test('chord-pad records played notes and labels', () => {
    const g = byId('chord-pad').create({ mode: 'b' });
    g.playNote('Am chord');
    assert.equal(g.score, 1);
    assert.equal(g.roundLabel, 'Am chord');
});

test('beat-tap completes 12 beats and scores hits', () => {
    const g = byId('beat-tap').create({ mode: 'b' });
    for (let i = 0; i < 12; i++) g.tap(1000 + i * 500);
    assert.equal(g.over, true);
    assert.ok(g.score > 0);
    g.stop();
});
