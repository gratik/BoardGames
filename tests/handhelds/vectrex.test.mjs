import { test } from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/vectrex/games.js';
import { StarSapper } from '../../src/BoardGames.App/wwwroot/vectrex/games/star-sapper.js';

const game = (options = {}) => new StarSapper({ rng: () => 0.42, ...options });

test('the vector catalogue has playable games with valid metadata and draw hooks', () => {
    assert.ok(GAMES.length >= 1);
    assert.equal(GAMES[0].id, 'star-sapper');
    assert.equal(GAMES[0].name, 'Star Sapper');

    const mockPen = {
        save() {}, restore() {}, translate() {}, rotate() {}, beginPath() {}, moveTo() {}, lineTo() {}, closePath() {},
        stroke() {}, fill() {}, arc() {}, fillRect() {}, fillText() {}, setTransform() {},
    };
    const mockVector = {
        pen: mockPen,
        stroke(pts) {
            assert.ok(Array.isArray(pts) && pts.length >= 2);
            for (const [x, y] of pts) { assert.ok(Number.isFinite(x) && Number.isFinite(y)); }
        },
        at(_x, _y, _a, fn) { fn(); },
        text(s) { assert.equal(typeof s, 'string'); },
    };

    for (const entry of GAMES) {
        assert.ok(entry.id && entry.name && entry.tagline && entry.like?.name && entry.games?.a && entry.games?.b, entry.id);
        assert.ok(Array.isArray(entry.how) && entry.how.length > 0, entry.id);
        const play = entry.create({ mode: 'a', rng: () => 0.42 });
        assert.ok(play.lives >= 1 && !play.over, entry.id);
        for (let i = 0; i < 20; i++) {
            const adv = play.advise();
            play.lean(adv.x ?? adv.rotate ?? 0, adv.y ?? 0);
            play.hold('thrust', Boolean(adv.thrust));
            play.hold('fire', Boolean(adv.fire));
            if (adv.warp) play.press('warp');
            play.update(25);
        }
        if (typeof play.draw === 'function') play.draw(mockVector, 'playing');
        assert.ok(Number.isFinite(play.score), entry.id);
    }
});

test('Star Sapper starts with four large floating mines', () => {
    const play = game();
    assert.equal(play.mines.length, 4);
    assert.ok(play.mines.every((mine) => mine.size === 0 && mine.type === 'floating'));
    assert.equal(play.lives, 3);
});

test('large and medium mines split into two of the next size and pay the original scale', () => {
    const play = game();
    play.invulnerable = 1e6;
    const large = play.mines[0];
    play.destroyMine(large);
    assert.equal(play.score, 100);
    assert.equal(play.mines.filter((mine) => mine.size === 1).length, 2);
    const medium = play.mines.find((mine) => mine.size === 1);
    play.destroyMine(medium);
    assert.equal(play.score, 235);
    assert.equal(play.mines.filter((mine) => mine.size === 2).length, 2);
});

test('fireball mines release a projectile and retain the documented score', () => {
    const play = game();
    play.field = 5;
    play.mines = [play.makeMine(0, 80, 80, 'fireball')];
    play.destroyMine(play.mines[0]);
    assert.equal(play.score, 325);
    assert.equal(play.fireballs.length, 1);
    assert.equal(play.mines.length, 2);
});

test('magnetic mines turn towards the ship', () => {
    const play = game();
    play.invulnerable = 1e6;
    play.ship.x = 300;
    play.ship.y = 240;
    play.mines = [{ ...play.makeMine(2, 60, 240, 'magnetic', Math.PI), x: 60, y: 240 }];
    const before = play.mines[0].angle;
    play.update(50);
    assert.ok(play.mines[0].angle < before);
});

test('warp moves the ship and cannot be used again during the three-second recharge', () => {
    const play = game({ rng: () => 0.2 });
    const before = { x: play.ship.x, y: play.ship.y };
    play.press('warp');
    assert.notDeepEqual({ x: play.ship.x, y: play.ship.y }, before);
    assert.equal(play.warpAt, 2600);
    const after = { x: play.ship.x, y: play.ship.y };
    play.press('warp');
    assert.deepEqual({ x: play.ship.x, y: play.ship.y }, after);
});

test('a bonus ship is awarded at 10,000 points', () => {
    const play = game();
    play.point(9999);
    assert.equal(play.lives, 3);
    play.point(1);
    assert.equal(play.lives, 4);
});

test('a collision costs one ship and the third ends the game', () => {
    const play = game();
    play.invulnerable = 0;
    play.mines[0].x = play.ship.x;
    play.mines[0].y = play.ship.y;
    play.update(16);
    assert.equal(play.lives, 2);
    for (let life = 2; life >= 1; life--) {
        play.invulnerable = 0;
        play.mines[0].x = play.ship.x;
        play.mines[0].y = play.ship.y;
        play.update(16);
        assert.equal(play.lives, life - 1);
    }
    assert.equal(play.over, true);
});

test('clearing a field pays the field bonus and advances to four new large mines', () => {
    const play = game();
    play.mines = [];
    play.update(16);
    assert.equal(play.fieldWait, 1584);
    assert.equal(play.score, 250);
    play.update(50);
    play.fieldWait = 1;
    play.update(16);
    assert.equal(play.field, 2);
    assert.equal(play.mines.length, 4);
});
