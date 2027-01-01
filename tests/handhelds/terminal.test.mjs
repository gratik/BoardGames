import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/terminal/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing terminal game: ${id}`);
    return g;
}

test('terminal catalog has all 5 retro terminal games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('teletype-race checks case-insensitive prompts and advances', () => {
    const g = byId('teletype-race').create({ mode: 'a' });
    assert.equal(g.submit('wrong'), false);
    assert.equal(g.submit(g.cur.toLowerCase()), true);
    assert.equal(g.idx, 1);
});

test('word-fall zaps matching falling word and tracks misses', () => {
    const g = byId('word-fall').create({ mode: 'a', rng: () => 0.1 });
    const w = g.words[0].text;
    assert.equal(g.fire(w), true);
    assert.equal(g.score, 120);
});

test('key-chord rewards accurate home-row presses and streaks', () => {
    const g = byId('key-chord').create({ mode: 'a', rng: () => 0.25 });
    assert.equal(g.pressKey(g.target), true);
    assert.equal(g.streak, 1);
    assert.equal(g.score, 95);
});

test('command-quiz verifies classic shell command answers', () => {
    const g = byId('command-quiz').create({ mode: 'a', rng: () => 0.2 });
    assert.equal(g.answer(g.cur.a), true);
    assert.equal(g.score, 150);
});

test('hex-stream scores matching decimal values for hex bytes', () => {
    let k = 0;
    const seq = () => ((++k * 0.29) % 1);
    const g = byId('hex-stream').create({ mode: 'a', rng: seq });
    assert.equal(g.answer(g.cur.val), true);
    assert.equal(g.score, 150);
});
