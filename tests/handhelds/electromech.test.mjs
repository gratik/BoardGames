import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/electromech/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing electromech game: ${id}`);
    return g;
}

function deterministicRng(seed = 12345) {
    let s = seed >>> 0;
    return () => {
        s = (Math.imul(s, 1664525) + 1013904223) >>> 0;
        return s / 4294967296;
    };
}

test('skee-roll launches balls, scores every roll, and ends after 9 balls', () => {
    const g = byId('skee-roll').create({ mode: 'a' });
    assert.equal(g.ballsLeft, 9);
    for (let i = 0; i < 9; i++) {
        g.hold('fire', true);
        g.tick(0.35);
        g.hold('fire', false);
        for (let t = 0; t < 150 && g.ball; t++) g.tick(0.02);
    }
    assert.equal(g.over, true);
    assert.ok(g.score >= 90);
});

test('pachinko launches steel balls and resolves scoring deterministically', () => {
    const g = byId('pachinko').create({ mode: 'a', rng: deterministicRng(7) });
    assert.equal(g.ballsLeft, 15);
    g.press('fire');
    assert.equal(g.ballsLeft, 14);
    assert.equal(g.balls.length, 1);
    for (let t = 0; t < 400 && g.balls.length > 0; t++) g.tick(0.02);
    assert.ok(g.score >= 10);
});

test('bumper-table plunges, flips, scores, and tracks multiplier', () => {
    const g = byId('bumper-table').create({ mode: 'b', rng: deterministicRng(9) });
    assert.equal(g.mult, 2);
    g.press('fire');
    assert.ok(g.ball);
    g.hold('left', true);
    g.hold('right', true);
    for (let t = 0; t < 400 && !g.over; t++) {
        g.tick(0.02);
        if (!g.ball && !g.over) g.press('fire');
    }
    assert.ok(g.score >= 0);
    assert.equal(g.ballsLeft <= 3, true);
});

test('claw-crane steers in X/Y depth, grabs 3D plush prizes, and delivers to chute', () => {
    const g = byId('claw-crane').create({ mode: 'a', rng: deterministicRng(11) });
    assert.equal(g.tokens, 6);
    const startX = g.x;
    const startZ = g.z;
    g.hold('right', true); g.hold('up', true); g.tick(0.2); g.hold('right', false); g.hold('up', false);
    assert.ok(g.x > startX, 'X right control must move gantry right');
    assert.ok(g.z < startZ, 'Y back control must move gantry toward back wall');

    // Aim directly over the first prize in BOTH X and Z depth and drop.
    g.x = g.prizes[0].x;
    g.z = g.prizes[0].z;
    g.press('fire');
    assert.equal(g.phase, 'drop');
    assert.equal(g.tokens, 5);
    for (let t = 0; t < 450 && g.phase !== 'aim'; t++) g.tick(0.02);
    assert.ok(g.score > 0, 'Centered X/Y drop over first prize should score');
    assert.equal(g.wonPrizes.length, 1);
});

test('mole-patrol spawns moles, scores whacks, and ends on 45s rush', () => {
    const g = byId('mole-patrol').create({ mode: 'a', rng: () => 0.5 });
    g.tick(0.5);
    const active = g.holes.findIndex((h) => h.kind === 'mole');
    assert.ok(active >= 0);
    g.whack(active);
    assert.ok(g.score >= 100);
    for (let t = 0; t < 2500 && !g.over; t++) g.tick(0.02);
    assert.equal(g.over, true);
});

test('penny-pusher uses two tiers, contact-only pushing, side loss slots, and bag target', () => {
    const g = byId('penny-pusher').create({ mode: 'a', rng: deterministicRng(13) });
    assert.equal(g.bag, 25);
    assert.equal(g.coinsLeft, 25);
    assert.equal(g.targetPence, 100);
    assert.ok(g.deck.some((c) => c.tier === 'upper'), 'Must have upper reciprocating tier');
    assert.ok(g.deck.some((c) => c.tier === 'lower'), 'Must have lower stationary tier');

    // Dropping a coin enters the top pegboard chute ('fall') and deducts from bag.
    g.press('fire');
    assert.equal(g.bag, 24);
    assert.ok(g.deck.some((c) => c.tier === 'fall'), 'Dropped coin must fall down top chute');

    // Verify ZERO ghost pushing: isolate one lower-tier coin far in front of the shelf lip.
    const isolated = { id: 9999, x: 240, y: 420, r: 13.5, kind: 'copper', pts: 5, tier: 'lower', vx: 0, vy: 0, angle: 0, tone: 0 };
    g.deck = [isolated];
    g.shelfPhase = 0; // moving forward from mid (272 -> 312); coin back edge is at 406.5 (94px clear!)
    g.shelfY = 272;
    g.tick(0.04);
    assert.equal(isolated.y, 420, 'Pusher must NOT move a coin without physically touching it');

    // Verify REAL physical contact pushing: coin touching the advancing shelf lip moves with it.
    const touching = { id: 10000, x: 240, y: g.shelfY + 10, r: 13.5, kind: 'copper', pts: 5, tier: 'lower', vx: 0, vy: 0, angle: 0, tone: 0 };
    g.deck = [touching];
    g.tick(0.04);
    assert.ok(touching.y >= g.shelfY + touching.r - 0.01, 'Touching coin must be pushed flush with shelf lip');

    // Verify side house loss slots discard coins without scoring.
    g.deck = [{ id: 10001, x: 40, y: 430, r: 13.5, kind: 'copper', pts: 5, tier: 'lower', vx: 0, vy: 0, angle: 0, tone: 0 }];
    g.tick(0.02);
    assert.equal(g.lostCount, 1);
    assert.equal(g.wonPence, 0);

    // Verify payout ledge scores & triggers targetMet.
    g.deck = [
        { id: 10002, x: 240, y: 505, r: 16, kind: 'prize', pts: 50, tier: 'lower', vx: 0, vy: 0, angle: 0, tone: 0 },
        { id: 10003, x: 280, y: 505, r: 16, kind: 'prize', pts: 50, tier: 'lower', vx: 0, vy: 0, angle: 0, tone: 0 },
    ];
    g.tick(0.02);
    assert.equal(g.wonPence, 100);
    assert.equal(g.score, 100);
    assert.equal(g.targetMet, true);
    assert.equal(g.bag, 30, 'Two ruby prizes must refund +6 bonus bag coins');
});

test('bagatelle-brass plunges marbles and resolves all 9 marbles', () => {
    const g = byId('bagatelle-brass').create({ mode: 'b', rng: deterministicRng(17) });
    assert.equal(g.marblesLeft, 9);
    for (let i = 0; i < 9; i++) {
        g.press('fire');
        for (let t = 0; t < 300 && g.ball; t++) g.tick(0.02);
    }
    assert.equal(g.over, true);
    assert.ok(g.score >= 90);
});

test('fortune-wheel spins, ticks pegs, and ends after all spins', () => {
    const g = byId('fortune-wheel').create({ mode: 'a', rng: deterministicRng(23) });
    assert.equal(g.spinsLeft, 7);
    for (let i = 0; i < 7; i++) {
        g.press('fire');
        for (let t = 0; t < 600 && g.spinning; t++) g.tick(0.02);
    }
    assert.equal(g.over, true);
    assert.ok(g.score >= 0);
});

test('gallery-shot hits targets and ends on 20 shells', () => {
    const g = byId('gallery-shot').create({ mode: 'b' });
    assert.equal(g.shells, 20);
    // Shoot straight at the first duck.
    const duck = g.targets.find((t) => t.kind === 'duck');
    g.fire(duck.x, duck.y);
    assert.equal(g.score, 100);
    for (let i = 0; i < 19; i++) g.fire(10, 10);
    assert.equal(g.over, true);
});

test('air-track plays puck physics, tracks goals, and finishes at 7', () => {
    const g = byId('air-track').create({ mode: 'b', rng: deterministicRng(31) });
    // Score directly into the top goal 7 times.
    for (let i = 0; i < 7; i++) {
        g.puck.x = 240;
        g.puck.y = 38;
        g.puck.vx = 0;
        g.puck.vy = -400;
        g.tick(0.02);
    }
    assert.equal(g.p1Goals, 7);
    assert.equal(g.score, 700);
    assert.equal(g.over, true);
});
