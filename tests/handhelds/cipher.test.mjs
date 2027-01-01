import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/cipher/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing cipher game: ${id}`);
    return g;
}

test('cipher catalog has all 5 maths & cipher games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('caesar-crack decodes correctly when dialed to secret key', () => {
    const g = byId('caesar-crack').create({ mode: 'a', rng: () => 0 });
    g.setShift(g.key - 1);
    assert.equal(g.check(), false);
    g.setShift(g.key);
    assert.equal(g.check(), true);
    assert.equal(g.over, true);
});

test('binary-flip computes bit weights and awards match', () => {
    const g = byId('binary-flip').create({ mode: 'a', rng: () => 0.1 });
    g.target = 5; // 00000101
    g.toggle(5); // +4
    assert.equal(g.value, 4);
    assert.equal(g.toggle(7), true); // +1 => 5
    assert.equal(g.done, 1);
    assert.equal(g.score, 150);
});

test('number-sprint validates equations and tracks streaks', () => {
    const g = byId('number-sprint').create({ mode: 'b', rng: () => 0.2 });
    const ans = g.cur.a;
    assert.equal(g.submit(ans), true);
    assert.equal(g.streak, 1);
    assert.equal(g.submit(g.cur.a + 999), false);
    assert.equal(g.streak, 0);
});

test('prime-hunt finds primes and flags composites', () => {
    let k = 0;
    const seq = () => ((++k * 0.19) % 1);
    const g = byId('prime-hunt').create({ mode: 'a', rng: seq });
    const prime = [...g.primeSet][0];
    assert.equal(g.pick(prime), true);
    const comp = g.grid.find((n) => !g.primeSet.has(n));
    if (comp !== undefined) assert.equal(g.pick(comp), false);
});

test('roman-dial scores exact historic year and completes after 5 years', () => {
    const g = byId('roman-dial').create({ mode: 'a' });
    assert.equal(g.submit(1066), true);
    assert.equal(g.score, 150);
    for (let i = 0; i < 4; i++) g.submit(0);
    assert.equal(g.over, true);
});
