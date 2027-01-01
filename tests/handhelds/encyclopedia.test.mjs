import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { GENRES } from '../../src/BoardGames.App/wwwroot/encyclopedia/genres.js';

const WEBROOT = path.resolve('src/BoardGames.App/wwwroot');

test('encyclopedia contains 10 cited genre monographs with SVG diagrams and timelines', () => {
    assert.equal(GENRES.length, 10);
    const seen = new Set();
    for (const g of GENRES) {
        assert.ok(g.id && !seen.has(g.id), `duplicate or missing id: ${g.id}`);
        seen.add(g.id);
        assert.ok(g.title && g.span && g.region && g.lead && g.lore, g.id);
        assert.ok(Array.isArray(g.paragraphs) && g.paragraphs.length >= 1, g.id);
        assert.ok(g.diagramSvg.includes('<svg') && g.diagramCaption, `${g.id}: missing diagram`);
        assert.ok(Array.isArray(g.timeline) && g.timeline.length >= 4, `${g.id}: timeline too short`);
        assert.ok(Array.isArray(g.sources) && g.sources.length >= 2, `${g.id}: needs at least 2 citations`);
        assert.ok(Array.isArray(g.games) && g.games.length >= 4, `${g.id}: needs >= 4 playable links`);
        for (const gm of g.games) {
            assert.ok(gm.name && gm.href && gm.img, `${g.id}/${gm.name}: incomplete link`);
            const diskImg = path.join(WEBROOT, gm.img.replace(/^\//, ''));
            assert.ok(fs.existsSync(diskImg), `Missing preview image referenced by ${g.id}: ${gm.img}`);
        }
    }
});
