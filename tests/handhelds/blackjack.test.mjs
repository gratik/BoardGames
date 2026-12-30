// The Magpie's Table, run in Node with no browser: node --test tests/handhelds/*.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import table, { MagpiesTable, total, START, HANDS } from '../../src/BoardGames.App/wwwroot/handhelds/games/magpies-table.js';

function seeded(seed) {
    return () => {
        seed = (seed + 0x6D2B79F5) | 0;
        let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
        t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
        return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
}

const [A, SIX, SEVEN, EIGHT, NINE, TEN, KING] = [0, 5, 6, 7, 8, 9, 12];

/** A hand from a pack stacked in the order it is dealt: two for you, two for the magpie, then the draws. */
function stacked(cards, mode = 'a') {
    const game = new MagpiesTable({ mode });
    game.shuffle = () => [...cards].reverse();
    game.press('card');
    return game;
}
const wait = (game, ms) => { for (let t = 0; t < ms; t += 20) game.update(20); };

test('hands add up, with an ace at eleven only while it fits', () => {
    assert.deepEqual(total([A, KING]), { points: 21, soft: true });
    assert.deepEqual(total([A, A + 13, NINE]), { points: 21, soft: true });
    assert.deepEqual(total([A, KING, SIX]), { points: 17, soft: false });
    assert.deepEqual(total([TEN, KING, SIX]), { points: 26, soft: false });
});

test('a shuffled pack is the 52 cards, once each', () => {
    const game = new MagpiesTable({ rng: seeded(4) });
    assert.deepEqual(game.shuffle().sort((a, b) => a - b), Array.from({ length: 52 }, (_, i) => i));
});

test('a blackjack pays one and a half, and draws with another', () => {
    const won = stacked([A, KING, NINE, SEVEN]);
    assert.equal(won.result, 'blackjack');
    assert.equal(won.score, START + 15);
    const drawn = stacked([A, KING, A + 13, TEN]);
    assert.equal(drawn.result, 'draw');
    assert.equal(drawn.score, START);
    const lost = stacked([KING, NINE, A, TEN]);
    lost.press('card');
    assert.equal(lost.result, 'lose');
});

test('the magpie draws to 16, stands on a soft 17, and pays when she goes over', () => {
    const over = stacked([TEN, EIGHT, TEN + 13, SIX, KING]);
    over.press('stand');
    wait(over, 3000);
    assert.equal(over.result, 'win');
    assert.equal(over.score, START + 10);
    const stands = stacked([TEN, EIGHT, A, SIX, KING]);
    stands.press('card');
    stands.press('stand');
    wait(stands, 3000);
    assert.equal(stands.dealer.length, 2);
    assert.equal(stands.result, 'win');
});

test('going over loses at once, and doubling takes one card for twice the stake', () => {
    const bust = stacked([TEN, SIX, NINE, SEVEN, KING, TEN]);
    bust.press('card');
    assert.equal(bust.stage, 'stake');
    assert.equal(bust.dealer.length, 2);
    assert.equal(bust.result, 'lose');
    assert.equal(bust.score, START - 10);
    const doubled = stacked([SIX, 4, TEN, SEVEN, KING]);
    doubled.press('double');
    wait(doubled, 3000);
    assert.equal(doubled.you.length, 3);
    assert.equal(doubled.score, START + 20);
});

test('the dealer skips drawing only when both split hands bust', () => {
    const both = stacked([EIGHT, EIGHT, SIX, NINE, TEN, TEN, KING, KING]);
    both.press('stake');
    both.press('card');
    assert.equal(both.stage, 'yours');
    both.press('card');
    assert.equal(both.stage, 'stake');
    assert.equal(both.score, START - 20);
    assert.equal(both.dealer.length, 2);

    const one = stacked([EIGHT, EIGHT, SIX, NINE, TEN, TEN, KING, KING]);
    one.press('stake');
    one.press('stand');
    one.press('card');
    wait(one, 3000);
    assert.equal(one.dealer.length, 3);
    assert.equal(one.score, START);
});

test('splitting a pair plays two hands at one stake each', () => {
    const split = stacked([EIGHT, EIGHT, SIX, NINE, TEN, TEN, TEN]);
    split.press('stake'); // split
    split.press('stand');
    split.press('stand');
    wait(split, 3000);
    assert.equal(split.result, 'win');
    assert.equal(split.score, START + 20);
});

test('insurance against an ace pays when the dealer has blackjack', () => {
    const insured = stacked([TEN, NINE, A, KING]);
    assert.equal(insured.stage, 'insurance');
    insured.press('stake');
    assert.equal(insured.result, 'lose');
    assert.equal(insured.score, START);

    const declined = stacked([TEN, NINE, A, KING]);
    declined.press('card');
    assert.equal(declined.result, 'lose');
    assert.equal(declined.score, START - 10);
});

test('insurance shows only the ace and Game B declines after ten seconds', () => {
    const insured = stacked([TEN, NINE, A, KING], 'b');
    const other = stacked([TEN, NINE, A, SIX], 'b');
    assert.deepEqual(insured.lit(), other.lit());
    assert.ok(insured.lit().includes('her-back-1'));
    wait(insured, 11000);
    assert.equal(insured.score, START - 10);
    assert.equal(insured.stage, 'stake');
    wait(other, 11000);
    assert.equal(other.stage, 'yours');
    assert.equal(other.insured, false);
});

test('both split aces receive one card only, and a split 21 pays even money', () => {
    const game = stacked([A, A + 13, TEN, SEVEN, KING, EIGHT]);
    game.press('stake');
    assert.equal(game.stage, 'hers');
    game.press('card');
    assert.deepEqual(game.finished, [[A, KING]]);
    assert.deepEqual(game.you, [A + 13, EIGHT]);
    wait(game, 2000);
    assert.equal(game.score, START + 20);
});

test('a second matching hand cannot split again', () => {
    const game = stacked([EIGHT, EIGHT + 13, TEN, SEVEN, SIX, EIGHT + 26]);
    game.press('stake');
    game.press('stand');
    game.press('stake');
    assert.equal(game.score, START - 20);
    assert.equal(game.finished.length, 1);
});

test('in Game B dithering stands; in Game A the table waits', () => {
    const quick = stacked([TEN, SIX, TEN + 13, SEVEN], 'b');
    wait(quick, 13_000);
    assert.equal(quick.result, 'lose');
    const slow = stacked([TEN, SIX, TEN + 13, SEVEN]);
    wait(slow, 13_000);
    assert.equal(slow.stage, 'yours');
});

test('her second card stays hidden, and out of her total, until you stand', () => {
    const lit = stacked([TEN, SIX, NINE, SEVEN]).lit();
    assert.ok(lit.includes('her-back-1'));
    assert.ok(!lit.some((id) => id.startsWith('her-rank-1')));
    assert.ok(!lit.some((id) => id.startsWith('her-total-0')));
});

test('whole games end, never owe buttons, light only what is drawn, and are close to fair', () => {
    const { segments } = table.art();
    let sum = 0;
    const games = 400;
    for (let seed = 1; seed <= games; seed++) {
        const game = table.create({ mode: 'a', rng: seeded(seed) });
        for (let t = 0; t < 600_000 && !game.over; t += 200) {
            game.update(200);
            const button = game.advise();
            if (button) game.press(button);
            else if (game.stage === 'yours') game.press('stand');
            assert.ok(game.score >= 0);
            for (const id of game.lit()) assert.ok(id in segments, id);
        }
        assert.ok(game.over && game.hand <= HANDS);
        sum += game.score;
    }
    // The house has a small edge: about a stake or two in twenty hands of 10, not more.
    assert.ok(Math.abs(sum / games - START) < 24, `average ${sum / games}`);
});
