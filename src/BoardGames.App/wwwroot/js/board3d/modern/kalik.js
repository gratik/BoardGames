import { startBoard, speckle, slab, text, swapPieces } from './kit.js';
import { nearest } from './toys.js';
import { bean, run } from './kalikPhysics.js';

const cell = k => 78 + k * 28, AIM = 21, HOLE = 94;
const read = n => n < 10 ? bean(1000, 2300, n || 3) : bean(Math.floor((n - 10) / 10000), (n - 10) % 10000);
const at = b => [b.X / 100 - 10, b.Y / 100 - 11.5];
const beans = s => Array.from({ length: s.players }, (_, k) => read(s.counts[cell(k)]));
const line = (k, n) => bean(1000 + 150 * (2 * k + 1 - n), 300); // round the middle of the line
const grid = i => bean(i % 28 * 100, 2600 - Math.floor(i / 28) * 100);

const lying = s => beans(s).map((a, k) => at(a.State ? line(k, s.players) : a));

function positions(board, s) {
    lying(s).forEach(([x,z], k) => board.cells.get(cell(k)).pos.set(x, 0, z));
}

// Where a name plate can lie from its bean, best first.
const PLATE = [2.85, 0.94];
const PLACES = [[0,1.1],[0,-1.1],[2.1,0],[-2.1,0],[1.7,1.05],[-1.7,1.05],[1.7,-1.05],[-1.7,-1.05],
    [0,2.15],[0,-2.15],[2.6,2.1],[-2.6,2.1],[2.6,-2.1],[-2.6,-2.1],[0,3.2],[0,-3.2]];

/** An offset for each bean's name plate, clear of the other plates, the beans and the hole. */
export function plates(spots) {
    const shared = (x,z,w,d,a,b,v,u) => Math.max(0,(w+v)/2-Math.abs(x-a)) * Math.max(0,(d+u)/2-Math.abs(z-b));
    const chosen = spots.map(() => null);
    // The second round lets the first plates make room for the later ones.
    for (let round=0; round<2; round++) spots.forEach(([x,z],k) => {
        let best = Infinity;
        PLACES.forEach(([dx,dz],i) => {
            const X=x+dx, Z=z+dz;
            let cost = i*0.02;
            if (Math.abs(X)>9.5 || Z>14.6 || Z<-11.6) cost += 50;
            spots.forEach(([a,b],j) => {
                cost += 20*shared(X,Z,...PLATE,a,b,1,0.94);
                if (j!==k && chosen[j]) cost += 40*shared(X,Z,...PLATE,a+chosen[j][0],b+chosen[j][1],PLATE[0]+0.1,PLATE[1]+0.08);
            });
            cost += 10*shared(X,Z,...PLATE,0,11.5,1.4,1.4);
            if (cost<best) { best=cost; chosen[k]=[dx,dz]; }
        });
    });
    return chosen;
}

function build(B, scene, mats, s) {
    const w = 22, d = 31;
    const board = startBoard(B, scene, mats, {
        name: 'kalik', w, d, beta: 0.36, res: 64, gloss: 0.03, margin: 0.03,
        wood: ['#97502a', '#713716', 34],
        draw(ctx, px, res) {
            speckle(ctx, w*res, d*res, '#d99a60', '#78411730', '#fff2cc3a', 55000);
            // Fans of broom strokes, as in the yard around it.
            ctx.lineWidth = 2;
            for (let j = 0; j < 60; j++) {
                const x = (j*577)%(w*res), y = (j*719)%(d*res), turn = j*2.4;
                for (let k = 0; k < 10; k++) {
                    ctx.strokeStyle = k%2 ? '#6837131c' : '#fff2bc24';
                    ctx.beginPath(); ctx.arc(x,y,130+k*9,turn,turn+1.1); ctx.stroke();
                }
            }
            ctx.strokeStyle = '#82431e88';
            ctx.lineWidth = 3;
            ctx.strokeRect(res,res,20*res,26*res);
            for (let j = 0; j < 3; j++) {
                ctx.strokeStyle = ['#ffe1ac','#663514','#a35728'][j];
                ctx.beginPath();
                for (let x=64; x<=1344; x+=8) ctx.lineTo(x,24*res+j*3+Math.sin(x)*1.4);
                ctx.stroke();
            }
            const [x,y] = px(0,11.5);
            const earth = ctx.createRadialGradient(x,y-8,14,x,y,74);
            ['#1f1008','#452411','#87411f','#ffd592','#d9985d00'].forEach((c,k)=>earth.addColorStop(k/4,c));
            ctx.fillStyle = earth;
            ctx.fillRect(x-80,y-80,160,160);
        },
    });
    // Sink the ground mesh itself under the lip. Keep the painted surface and its UVs.
    const [base, surface] = board.root.getChildMeshes();
    base.position.y -= 0.61;
    const data = B.VertexData.CreateGround({ width:w, height:d, subdivisions:144 });
    for (let j=0; j<data.positions.length; j+=3) {
        const radius = Math.hypot(data.positions[j], data.positions[j+2]-11.5);
        data.positions[j+1] = -0.59*Math.max(0,1-radius*radius/0.72);
    }
    B.VertexData.ComputeNormals(data.positions, data.indices, data.normals);
    data.applyToMesh(surface);
    for (let row=0; row<=26; row++) for (let c=0; c<=20; c++) {
        const i = row*28+c;
        board.spot(i,...at(grid(i)),i===HOLE ? 2.1 : 1,i===HOLE ? 2.1 : 1,i===HOLE ? 0.02 : 0);
    }
    for (let k=0; k<s.players; k++) {
        board.cells.set(cell(k), { pos: B.Vector3.Zero() });
        board.cells.set(cell(k)+1, { pos: new B.Vector3((k-(s.players-1)/2)*4.3,0,-13.63) });
    }
    board.cells.set(AIM,{ pos:B.Vector3.Zero() });
    positions(board,s);
    return board;
}

function piece(f, kind, owner, variant) {
    const B = f.B, [type, n, name] = JSON.parse(variant);
    if (type === 'score') {
        const colour = f.ownerHex(owner);
        return slab(f,variant+colour,{ w:4.1,d:2.9,h:0.08,body:colour,draw(ctx,w,h) {
            ctx.fillStyle='#44271e'; ctx.fillRect(0,0,w,h);
            ctx.fillStyle=colour; ctx.fillRect(0,0,w,h*0.12);
            text(ctx,name.slice(0,9),w/2,h*0.38,Math.min(h*0.34,w/(0.76*Math.min(9,name.length))),'#ffebca');
            text(ctx,String(n),w/2,h*0.76,h*0.45,'#fff');
        }});
    }
    const root = f.root('kalik-'+type);
    if (type === 'bean') {
        const nut = B.MeshBuilder.CreateSphere('seed',{ diameterX:1,diameterY:0.33,diameterZ:0.94 },f.scene);
        nut.parent=root; nut.position.y=0.15;
        nut.material=f.mats.plastic('#5b2515',{gloss:0.86});
        const spot = B.MeshBuilder.CreateSphere('paint',{ diameterX:0.63,diameterY:0.12,diameterZ:0.58 },f.scene);
        spot.parent=root; spot.position.y=0.27; spot.material=f.mats.plastic(f.ownerHex(owner));
        const label=slab(f,'kalik-name-'+name+f.ownerHex(owner),{w:PLATE[0],d:PLATE[1],h:0.03,body:'#502c1a',draw(ctx,w,h){
            ctx.fillStyle='#402114'; ctx.fillRect(0,0,w,h);
            // The bean's colour, as a plate can lie nearer to another bean.
            ctx.fillStyle=f.ownerHex(owner); ctx.fillRect(0,0,w*0.07,h);
            text(ctx,name.slice(0,7),w*0.535,h/2,Math.min(h*0.8,w*0.91/(0.76*Math.min(7,name.length))),'#fff4d8');
        }});
        label.parent=root; label.position.set(n[0],0.05,n[1]);
        label.getChildMeshes().forEach(m=>m.isPickable=false);
    } else if (n) {
        const [x,z,ox,oz,target,ex,ez] = n;
        const ring = (x,z,diameter,colour) => {
            const m=B.MeshBuilder.CreateTorus('range',{diameter,thickness:0.09,tessellation:56},f.scene);
            m.parent=root; m.position.set(x,0.06,z); m.material=f.mats.plastic(colour);
        };
        ring(x,z,target ? 6.096 : 1.44,'#fff2c6');
        ring(ex,ez,1.07,'#aa1628');
        const length=Math.hypot(x-ox,z-oz);
        for (let t=0.64; t<length-0.35; t+=0.67) {
            const m=B.MeshBuilder.CreateBox('path',{width:0.1,height:0.03,depth:0.38},f.scene);
            m.parent=root; m.position.set(ox+(x-ox)*t/length,0.04,oz+(z-oz)*t/length);
            m.rotation.y=Math.atan2(x-ox,z-oz); m.material=f.mats.plastic('#fff4d5');
        }
        root.getChildMeshes().forEach(m=>m.isPickable=false);
    }
    return root;
}

function variant(s,i) {
    const n=s.counts[i];
    if (i!==AIM) {
        const k=Math.floor((i-cell(0))/28);
        const name=s.beanNames?.[k] || 'P'+(k+1);
        return JSON.stringify(i%28===22 ? ['bean',plates(lying(s))[k],name,n] : ['score',n,name]);
    }
    if (!n) return '["aim",null]';
    const list=beans(s), k=s.currentPlayer-1, target=(n-1)%28===22;
    if (s.counts[23]) list[k]=line(k, s.players);
    const point=target ? read(s.counts[n-1]) : grid(n-1), origin=at(list[k]);
    run(list,k,point.X,point.Y,0,0);
    return JSON.stringify(['aim',[...at(point),...origin,target,...at(list[k])]]);
}

function sync(r,s) {
    const board=r.board;
    board.queue ??= [];
    board.queue.push(s);
    function advance() {
        if (r.disposed || r.board!==board || board.busy || !board.queue.length) return;
        const st=board.queue.shift(), old=board.shown;
        const settle=()=>{
            if (r.disposed || r.board!==board) return;
            positions(board,st);
            swapPieces(r,r.desiredPieces(st));
            beans(st).forEach((a,k)=>r.pieces.get(cell(k))?.node.position.copyFrom(r.cellPos(cell(k))));
            board.shown=st;
            board.busy=false;
            r.updateMarkers(st);
            advance();
        };
        if (!old || !r.gfx.animations || st.counts[22]!==old.counts[22]+1) return settle();
        const list=beans(old), k=st.counts[25]-1, aim=read(st.counts[26]), force=st.counts[27];
        if (old.counts[23]) list[k]=line(k, old.players);
        const frames=[];
        run(list,k,aim.X,aim.Y,force>=2100 ? 850 : 0,force%100-10,()=>frames.push(list.map(a=>({...a}))));
        if (!frames.length) return settle();
        board.busy=true;
        let struck=false;
        r.sfx('land');
        r.tweens.add({ owner:'kalik',duration:frames.length*5*r.pace/260,easing:t=>t,
            update(t) {
                const frame=frames[Math.floor(t*(frames.length-1))];
                frame.forEach((a,j)=>{
                    if (a.State===3) return;
                    const [x,z]=at(a);
                    r.pieces.get(cell(j))?.node.position.set(x,a.State ? -0.52 : 0,z);
                    if (!struck && a.Hits) { struck=true; r.sfx('capture'); r.dust(new r.B.Vector3(x,0,z)); }
                });
            }, done:settle });
    }
    advance();
    return true;
}

export default {
    build, piece, variant, sync,
    place(r,s) { r.board.shown=s; },
    pick(r) {
        if (r.board.busy) return -1;
        const spots = [];
        for (const i of r.clickable) {
            if (i === HOLE || i % 28 === 22) spots.push([i, [r.cellPos(i)]]);
        }
        const snap = nearest(r, spots, window.matchMedia?.('(pointer: coarse)').matches ? 19 : 10);
        // Leave the rest of the yard to the ordinary ground picks.
        return snap < 0 ? undefined : snap;
    },
    mark(r,i,s) {
        if (r.board.busy) return;
        const seat = i===HOLE ? s.currentPlayer-1 : Math.floor(i/28)-2;
        if ((i===HOLE || i%28===22) && !(s.counts[24] & (1<<seat)))
            r.ring(i,r.colours.valid,i===HOLE ? 1.85 : 1.26,0.05);
    },
};
