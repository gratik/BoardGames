import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/scripts/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing scripts game: ${id}`);
    return g;
}

test('scripts catalog has all 14 ancient writing & code games with metadata', () => {
    assert.equal(GAMES.length, 14);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('cuneiform-clay scores right logogram reading', () => {
    const g = byId('cuneiform-clay').create({ mode: 'a' });
    assert.equal(g.guess(g.current.label), true);
    assert.equal(g.score, 120);
});

test('morse-key validates decoded telegraph letters', () => {
    const g = byId('morse-key').create({ mode: 'a' });
    g.setWpm(20);
    assert.equal(g.wpm, 20);
    assert.equal(g.keySymbol('·'), true);
    assert.equal(g.keySymbol('·'), true);
    assert.equal(g.keySymbol('·'), true); // completes S
    assert.equal(g.score, 120);
    assert.equal(g.guess(g.current.ch), true);
    assert.equal(g.score, 240);
});

test('braille-cell checks six-dot tactile cell letters', () => {
    const g = byId('braille-cell').create({ mode: 'b' });
    assert.equal(g.guess(g.current.ch), true);
    assert.equal(g.score, 160);
});

test('semaphore-arms checks naval arm angle signals', () => {
    const g = byId('semaphore-arms').create({ mode: 'a' });
    assert.equal(g.guess(g.current.ch), true);
    assert.equal(g.score, 120);
});

test('rune-stone checks Elder Futhark phonetic names', () => {
    const g = byId('rune-stone').create({ mode: 'a' });
    assert.equal(g.guess(g.current.name), true);
    assert.equal(g.score, 120);
});

test('cartouche-read and maya-glyph validate hieroglyph and base-20 stone readings', () => {
    const cr = byId('cartouche-read').create({ mode: 'a' });
    assert.equal(cr.guess(cr.current.name), true);
    assert.equal(cr.score, 120);
    const mg = byId('maya-glyph').create({ mode: 'b' });
    assert.equal(mg.guess(mg.current.value), true);
    assert.equal(mg.score, 160);
});

test('attic-num and phoenician-log validate acrophonic numbers and abjad names', () => {
    const an = byId('attic-num').create({ mode: 'a' });
    assert.equal(an.guess(an.current.value), true);
    assert.equal(an.score, 120);
    const pl = byId('phoenician-log').create({ mode: 'b' });
    assert.equal(pl.guess(pl.current.name), true);
    assert.equal(pl.score, 160);
});

test('remaining #319 games (linear-tally, nato-spell, pigpen-cut, playfair-grid, rotor-step) and Braille chords work', () => {
    const bc = byId('braille-cell').create({ mode: 'a' });
    assert.equal(bc.toggleDot(0), true); // dot 1 = A
    assert.equal(bc.score, 120);

    const lt = byId('linear-tally').create({ mode: 'a' });
    assert.equal(lt.guess(lt.current.value), true);
    const ns = byId('nato-spell').create({ mode: 'a' });
    assert.equal(ns.guess(ns.current.word), true);
    const pp = byId('pigpen-cut').create({ mode: 'a' });
    assert.equal(pp.guess(pp.current.ch), true);
    const pf = byId('playfair-grid').create({ mode: 'a' });
    assert.equal(pf.guess(pf.current.answer), true);
    const rs = byId('rotor-step').create({ mode: 'a' });
    const c1 = rs.encode('A');
    const c2 = rs.encode('A');
    assert.notEqual(c1, c2, 'rotor shift must advance on every keypress');
});
