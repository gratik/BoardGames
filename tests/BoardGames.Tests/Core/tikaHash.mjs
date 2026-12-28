import { run } from '../../../src/BoardGames.App/wwwroot/js/board3d/modern/tikaPhysics.js';
import assert from 'node:assert/strict';

let hash = 2166136261;
const bytes = new DataView(new ArrayBuffer(8));
for (let e = -10; e <= 10; e++) for (let w = -2; w <= 2; w++)
    for (let p = 0; p < 5; p++) for (let k = 3; k <= 7; k++)
        run(k, -w, p, e, w, (x, z) => p < 3 && z > 22, (...frame) => {
            for (const v of frame) {
                bytes.setFloat64(0, v, true);
                for (let j = 0; j < 8; j++) hash = Math.imul(hash ^ bytes.getUint8(j), 16777619) >>> 0;
            }
        });
assert.equal(hash, 690407551);
