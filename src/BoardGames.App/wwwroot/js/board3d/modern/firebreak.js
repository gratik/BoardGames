export const roads = '0-1 0-8 1-2 1-9 2-3 2-10 3-11 8-9 8-16 9-10 9-17 10-11 10-19 11-19 16-17 17-18 18-19 18-10 11-12 19-20 4-5 4-12 5-6 5-13 6-7 6-13 7-15 12-13 12-20 13-14 13-21 14-15 14-22 15-23 20-21 21-22 22-23 17-25 19-27 22-30 24-25 24-32 25-26 25-34 26-27 27-35 32-33 32-40 33-34 33-41 34-35 34-42 35-43 40-41 41-42 42-43 35-36 43-44 28-29 28-36 29-30 29-37 30-31 30-38 31-39 36-37 36-44 37-38 37-45 38-39 38-47 39-47 44-45 45-46 46-47';
// The roads of Veyra. FirebreakRules uses an 18-cell stride on the server.
import { startBoard, speckle, slab, text, swapPieces, flyIn } from './kit.js';

const places = ('Orrel Keld Venn Mallow Torva Skerr Hurn Rusk ' +
    'Weyle Darn Sedge Brin Crag Fell Pika Knoll ' +
    'Lume Moss Eider Rill Tarn Lark Spur Cairn ' +
    'Rye Wisp Glen Flax Silt Dun Shell Drift ' +
    'Pale Hay Oat Wren Dune Hake Gull Foam ' +
    'Mere Sloe Dell Bee Cove Salt Kelp Shoal').split(' ');
const regions = ['#a9dad1', '#b7d29b', '#f0d690', '#e6b5a2'];
const sites = [
    [-5.3,3.5],[-3.7,4],[-2.2,3.6],[-.7,4],[1,3.6],[2.5,4],[4,3.6],[5.5,3],
    [-5.9,2],[-4.3,2.5],[-2.6,1.9],[-1,2.5],[.65,2],[2.2,2.5],[3.7,1.9],[5.4,1.4],
    [-5.4,.45],[-3.9,1],[-2.35,.35],[-.7,.9],[.9,.45],[2.5,1],[4,.35],[5.9,0],
    [-5.95,-1],[-4.45,-.5],[-2.78,-.7],[-1.2,-.65],[.55,-1.1],[2.1,-.55],[3.6,-1.15],[5.2,-1.55],
    [-5.55,-2.45],[-4.12,-2.22],[-2.25,-2.6],[-.65,-2.1],[1,-2.6],[2.55,-2.05],[4.1,-2.7],[5.8,-3],
    [-4.85,-3.9],[-3.3,-3.5],[-1.75,-4.05],[-.2,-3.6],[1.4,-4.1],[3,-3.6],[4.39,-4.51],[6,-4.55]
];
const jobs = ['Link rider','Survey lead','Pump chief','Works lead','Trail scout'];
const events = ['Cloudburst','Night dew','Relief shift','Field shed','Bucket run'];
const region = i => (i >= 24 ? 2 : 0) + (i % 8 >= 4 ? 1 : 0);
const ink = '#183331';
const label = (c, value, x, y, size, color = ink) => text(c, String(value), x, y, size, color, {font:'sans-serif'});

function build(B, scene, mats, s) {
    const n = s.players || 2, lift = n * .55 - .9;
    const board = startBoard(B, scene, mats, {
        name: 'veyra-' + n, w: 14, d: 12.5 + n * 1.1, beta: .18,
        draw(ctx, px, res) {
            speckle(ctx, 14*res, (12.5+n*1.1)*res, '#194552','rgba(0,0,0,.12)','rgba(255,255,255,.1)',20000);
            const point = (x,z) => px(x,z+lift);
            ctx.save();
            ctx.beginPath();
            for (const [x,z] of [[-6.8,2],[-6,4.3],[-3.6,4.95],[-2.1,4.4],[-.4,5],[1,4.35],[2.6,5],[4.7,4.35],[6.65,3],[6.15,1.6],[6.9,.2],[6,-1.2],[6.95,-3],[6.8,-5.35],[4,-4.85],[3,-4.35],[1.2,-5],[-.4,-4.4],[-2,-5],[-3.5,-4.25],[-5,-4.9],[-6.5,-3.25],[-6.95,-1],[-6.25,.3]])
                ctx.lineTo(...point(x,z));
            ctx.closePath();
            ctx.strokeStyle='#8cc9c3'; ctx.lineWidth=res*.27; ctx.stroke();
            ctx.strokeStyle='#fff0bf'; ctx.lineWidth=res*.12; ctx.stroke();
            ctx.clip();
            const [cx,cy]=point(0,0);
            ['#71aaa1','#537953','#d7b85e','#c78962'].forEach((color,r)=>{
                ctx.fillStyle=color;
                ctx.fillRect(cx-(r%2?0:8*res),cy-(r<2?8*res:0),8*res,8*res);
            });
            for(let k=0;k<750;k++){
                const x=6.8*Math.sin(k*73), z=5*Math.cos(k*53);
                const r=(x>0?1:0)+(z<0?2:0);
                label(ctx,['≈','▲','〃','✤'][r],...point(x,z),res*(.14+k%5*.05),['#427776','#244e39','#997934','#804835'][r]);
            }
            for(const edge of roads.split(' ')){
                const [a,b]=edge.split('-').map(Number);
                ctx.beginPath(); ctx.moveTo(...point(...sites[a])); ctx.lineTo(...point(...sites[b]));
                ctx.strokeStyle='#533b2a'; ctx.lineWidth=.17*res; ctx.stroke();
                ctx.strokeStyle='#fff2cd'; ctx.lineWidth=.085*res; ctx.stroke();
            }
            ctx.restore();
        }
    });
    sites.forEach(([x,z],i)=>board.spot(Math.floor(i/8)*18+i%8,x,z+lift,1.47,1.32));
    board.spot(178,0,6.12+lift,13.8,1.88);
    for(let p=0;p<n;p++){
        const z=lift-5.92-p*1.1;
        for(let k=0;k<8;k++) board.spot(p*18+8+k,-3.86+k*1.43,z,1.4,1.04);
        board.spot(163+p,-5.8,z,2.2,1);
    }
    return board;
}

function track(f,key,values) {
    const [flares,level,left,threats,plans,...used]=values;
    return slab(f,key,{w:13.8,d:1.88,body:ink,draw(c,w,h){
        c.fillStyle=ink;c.fillRect(0,0,w,h);
        const u=w/13.8;
        ['Flare','Wind'].forEach((title,row)=>{
            const y=h*(.15+row*.32);
            label(c,title,.64*u,y,.36*u,'white');
            (row?[2,2,2,3,3,4,4]:[0,1,2,3,4,5,6,7,8]).forEach((v,k)=>{
                const active=k===(row?level:flares);
                const x=(1.7+k*.82)*u;
                if(active){c.fillStyle='#ffb33d';c.fillRect(x-.32*u,y-.27*u,.64*u,.54*u);}
                label(c,v,x,y,.42*u,active?ink:'white');
            });
        });
        [left,threats].forEach((v,k)=>{
            const x=(9.95+2.45*k)*u;
            c.fillStyle=k?'#efaf80':'#e5dda9'; c.fillRect(x-1.13*u,.06*u,2.26*u,1.02*u);
            label(c,k?'Threat':'Crew',x,.33*u,.36*u); label(c,v,x,.82*u,.49*u);
        });
        ['Fen','Ridge','Vale','Cape'].forEach((name,r)=>{
            c.fillStyle=regions[r];c.fillRect(r*w/4,h*.65,w/4-3,h*.35);
            label(c,((plans>>r)&1?(used[r]?'✓ ':'OUT '):'○ ')+name+' '+(24-used[r]),(r+.5)*w/4,h*.83,.39*u);
        });
    }});
}

function piece(f, kind, owner, variant) {
    const [type,...data]=variant.split('|');
    const [i,n]=data.map(Number);
    if(type==='track') return track(f,variant,data.map(Number));
    if(type==='job'||type==='card'){
        const job=type==='job', id=n-1;
        const body=job?'#ffdda1':!n?'#26515a':id>=48?'#efc5fa':regions[region(id)];
        return slab(f,variant,{w:job?2.18:1.36,d:1,body,draw(c,w,h){
            c.fillStyle=body;c.fillRect(0,0,w,h);
            if(job){
                label(c,'Crew '+i,w/2,h*.24,h*.32);
                label(c,jobs[n],w/2,h*.69,h*.33);
            }else if(n){
                const words=(places[id]||events[id-48]).split(' ');
                words.forEach((word,k)=>label(c,word,w/2,h*(words.length===1?.5:.3+k*.4),Math.min(h*.38,w/word.length*1.55)));
            }
        }});
    }
    const tint = regions[region(i)];
    const town = slab(f, 'veyra-' + variant, {
        w: 1.34, d: .85, h: 0.09, body: tint, res: 150,
        draw(ctx, w, h) {
            ctx.fillStyle = tint;
            ctx.fillRect(0, 0, w, h);
            text(ctx, places[i], w / 2, h * 0.24, Math.min(h * 0.45, w * 1.65 / places[i].length), '#142f2c', { font: 'sans-serif' });
            const crew = [1, 2, 3, 4].filter(k => n & (4 << k)).join('');
            text(ctx, (n & 4 ? '⌂ ' : '') + crew, w / 2, h * 0.61, h * 0.35, '#183e64', { font: 'sans-serif' });
        }
    });
    for (let k = 0; k < (n & 3); k++) {
        const flame = f.B.MeshBuilder.CreateCylinder('ember', { height: 0.32, diameterBottom: 0.31, diameterTop: 0.17, tessellation: 8 }, f.scene);
        flame.position.set((k - ((n & 3) - 1) / 2) * 0.38, 0.25, -0.29);
        flame.material = f.mats.plastic('#d73813', { gloss: 0.55 });
        flame.parent = town;
    }
    return town;
}

export default {
    build, piece,
    variant(s,i) {
        const c=s.counts;
        if(i===178){
            const used=[0,0,0,0];
            sites.forEach((_,j)=>used[region(j)]+=c[Math.floor(j/8)*18+j%8]&3);
            return ['track',c[172],c[171],c[174],c[175],c[173],...used].join('|');
        }
        if(i>=163) return 'job|'+(i-162)+'|'+c[i];
        if(i%18>=8) return 'card|'+i+'|'+c[i];
        return 'town|'+(Math.floor(i/18)*8+i%18)+'|'+c[i];
    },
    sync(r, s, next) {
        flyIn(r, swapPieces(r, next).filter(([, , now]) => now), v => v, { drop: 0.18, height: 0.18 });
        return true;
    },
    mark(r, i) { r.ring(i, r.colours.valid, 0.7, 0.07); }
};
