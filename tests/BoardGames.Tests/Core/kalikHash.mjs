import { bean, run } from '../../../src/BoardGames.App/wwwroot/js/board3d/modern/kalikPhysics.js';
import assert from 'node:assert/strict';

// Same samples and byte order as KalikTests.PhysicsHash, including glancing and chain hits.
let hash = 2166136261;
const bytes = new DataView(new ArrayBuffer(8));
for (let error=-10; error<=10; error++) for (const extra of [0,850]) for (const offset of [-60,0,60,500]) {
    const list=[bean(1000,300),bean(1000+offset,1300),bean(1000,1600)];
    run(list,0,1000,2300,extra,error,()=>{
        for (const b of list) for (const x of [b.X,b.Y,b.U,b.V,b.State,b.Hits]) {
            bytes.setFloat64(0,x,true);
            for (let k=0;k<8;k++) hash=Math.imul(hash^bytes.getUint8(k),16777619)>>>0;
        }
    });
}
assert.equal(hash,1621085633);
