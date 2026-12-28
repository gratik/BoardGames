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

hash = 2166136261;
for (const shift of [0,2700]) for (const standing of [true,false]) for (const start of [400,1000,1600])
for (const offset of standing ? [-36,0,36] : [-45,15,-15,45])
for (let error=-10; error<=10; error++) {
    const list = standing ? [1600,1820,2040].map(y=>({...bean(1000,y),Upright:true}))
        : [3300,3700].flatMap(y=>[800,1200].map(x=>bean(x,y)));
    for (const target of list) target.Y+=shift;
    list.push(bean(start,300));
    const x = standing ? 1000 : offset===-45 || offset===15 ? 800 : 1200;
    run(list,list.length-1,x+offset,list[0].Y,1150,error,()=>{
        for (const b of list) for (const value of [b.X,b.Y,b.U,b.V,b.State,b.Hits,+b.Upright]) {
            bytes.setFloat64(0,value,true);
            for (let k=0;k<8;k++) hash=Math.imul(hash^bytes.getUint8(k),16777619)>>>0;
        }
    },4200);
}
assert.equal(hash,3311928650);
