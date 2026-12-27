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

const shore = [[-6.8,2],[-6,4.3],[-3.6,4.95],[-2.1,4.4],[-.4,5],[1,4.35],[2.6,5],[4.7,4.35],[6.65,3],[6.15,1.6],[6.9,.2],[6,-1.2],[6.95,-3],[6.8,-5.35],[4,-4.85],[3,-4.35],[1.2,-5],[-.4,-4.4],[-2,-5],[-3.5,-4.25],[-5,-4.9],[-6.5,-3.25],[-6.95,-1],[-6.25,.3]];

/** The coastline: a smooth curve through the shore points. */
function coast(ctx, point) {
    const at = k => shore[(k + shore.length) % shore.length];
    ctx.beginPath();
    ctx.moveTo(...point(...shore[0]));
    for (let k = 0; k < shore.length; k++) {
        const [p, q, r, s] = [at(k - 1), at(k), at(k + 1), at(k + 2)];
        ctx.bezierCurveTo(...point(q[0] + (r[0] - p[0]) / 6, q[1] + (r[1] - p[1]) / 6),
            ...point(r[0] - (s[0] - q[0]) / 6, r[1] - (s[1] - q[1]) / 6), ...point(...r));
    }
    ctx.closePath();
}

/** The four landscapes. Each spot belongs to the region of its nearest town, so the borders wander between them. */
function country(ctx, point, res) {
    const land = [['#78b0a5', '#82b8ad'], ['#5b8455', '#648d5d'], ['#d9bd68', '#dfc474'], ['#ca8e68', '#d19873']], step = .1;
    const near = (x, z) => {
        const u = x + .22 * Math.sin(z * 3.1) + .1 * Math.sin(z * 8.3), v = z + .22 * Math.sin(x * 2.7) + .1 * Math.sin(x * 7.1);
        let best = 0, least = 1e9;
        sites.forEach(([a, b], i) => { const m = (a - u) ** 2 + (b - v) ** 2; if (m < least) { least = m; best = i; } });
        return region(best);
    };
    for (let x = -7.2; x < 7.2; x += step) for (let z = -5.6; z < 5.4; z += step) {
        ctx.fillStyle = land[near(x, z)][Math.sin(x * 1.9 + Math.sin(z * 1.4) * 2) > 0 ? 1 : 0];
        ctx.fillRect(...point(x, z + step), step * res + 1, step * res + 1);
    }
    const line = (colour, width, ...path) => {
        ctx.strokeStyle = colour; ctx.lineWidth = width * res; ctx.lineCap = 'round';
        ctx.beginPath(); path.forEach((q, k) => k ? ctx.lineTo(...point(...q)) : ctx.moveTo(...point(...q))); ctx.stroke();
    };
    for (let k = 0; k < 620; k++) {
        const x = ((k * .61803) % 1 - .5) * 13.8, z = 5 - ((k * .75488) % 1) * 10.4, h = .13 + k % 4 * .025, r = near(x, z);
        if (r === 0) { // pools and reeds
            ctx.fillStyle = 'rgba(48,104,112,.45)'; ctx.beginPath(); ctx.ellipse(...point(x, z), h * 1.3 * res, h * .5 * res, 0, 0, 7); ctx.fill();
            if (k % 2) for (const d of [-.05, 0, .05]) line('#3d6b55', .022, [x + d, z], [x + d * 1.6, z + h]);
        } else if (r === 1) { // pines
            line('#4b3825', .035, [x, z - h * .7], [x, z]);
            for (const [y, w] of [[-.4, .75], [.15, .55], [.65, .35]]) {
                ctx.fillStyle = k % 3 ? '#2f5a3c' : '#3a6a44'; ctx.beginPath();
                ctx.moveTo(...point(x - h * w, z + h * y)); ctx.lineTo(...point(x + h * w, z + h * y)); ctx.lineTo(...point(x, z + h * (y + .85))); ctx.fill();
            }
        } else if (r === 2) for (const d of [-.07, 0, .07]) line(k % 2 ? '#a98a37' : '#f0dc99', .024, [x + d * .4, z], [x + d, z + h]); // grass
        else { // scrub
            ctx.fillStyle = 'rgba(80,45,30,.25)'; ctx.beginPath(); ctx.ellipse(...point(x + .03, z - .04), h * .8 * res, h * .4 * res, 0, 0, 7); ctx.fill();
            for (const d of [-.06, .06, 0]) { ctx.fillStyle = d ? '#7d6a3f' : '#92803f'; ctx.beginPath(); ctx.arc(...point(x + d, z + (d ? 0 : .05)), h * .42 * res, 0, 7); ctx.fill(); }
        }
    }
}

function build(B, scene, mats, s) {
    const n = s.players || 2, lift = n * .55 - .9;
    const board = startBoard(B, scene, mats, {
        name: 'veyra-' + n, w: 14, d: 12.5 + n * 1.1, beta: .18,
        draw(ctx, px, res) {
            speckle(ctx, 14*res, (12.5+n*1.1)*res, '#194552','rgba(0,0,0,.12)','rgba(255,255,255,.1)',20000);
            const point = (x,z) => px(x,z+lift);
            ctx.save();
            coast(ctx, point);
            // Shallows, surf and sand, each narrower than the one below.
            for (const [colour, width] of [['rgba(140,201,195,.22)', .75], ['rgba(140,201,195,.45)', .42], ['#f3e3b3', .17]]) {
                ctx.strokeStyle = colour; ctx.lineWidth = res * width; ctx.lineJoin = 'round'; ctx.stroke();
            }
            ctx.clip();
            // The land is painted on a canvas of its own and cut to the coastline once. Cutting each of its thousands of
            // shapes froze Edge for seconds on a computer without a graphics card.
            const land = document.createElement('canvas');
            land.width = ctx.canvas.width; land.height = ctx.canvas.height;
            country(land.getContext('2d'), point, res);
            ctx.drawImage(land, 0, 0);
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
        return slab(f,job?variant+f.ownerHex(i):'veyra-card-'+n,{w:job?2.18:1.36,d:1,body,draw(c,w,h){
            c.fillStyle=body;c.fillRect(0,0,w,h);
            if(job){
                c.fillStyle=f.ownerHex(i);c.fillRect(0,0,w*.08,h);
                label(c,'Crew '+i,w/2,h*.24,h*.32);
                label(c,jobs[n],w/2,h*.69,h*.33);
            }else if(n){
                const words=(places[id]||events[id-48]).split(' ');
                words.forEach((word,k)=>label(c,word,w/2,h*(words.length===1?.5:.3+k*.4),Math.min(h*.38,w/word.length*1.55)));
            }
        }});
    }
    const tint = regions[region(i)], station = n & 4, fires = n & 3;
    const town = slab(f, `veyra-town-${i}`, {
        w: 1.34, d: .85, h: 0.07, body: tint, res: 150,
        draw(ctx, w, h) {
            ctx.fillStyle = tint; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = 'rgba(20,47,44,.55)'; ctx.lineWidth = 4; ctx.strokeRect(3, 3, w - 6, h - 6);
            text(ctx, places[i], w / 2, h * 0.27, Math.min(h * 0.45, w * 1.6 / places[i].length), '#142f2c', { font: 'sans-serif' });
        }
    });
    // The camera looks almost straight down, so standing figures lean back to show their shape.
    const stand = (x, z, lean) => {
        const node = new f.B.TransformNode('veyra-stand', f.scene);
        node.position.set(x, .12, z); node.rotation.x = lean; node.parent = town;
        return (make, options, y, material, dx = 0) => {
            const m = f.B.MeshBuilder[make]('veyra-part', options, f.scene);
            m.position.set(dx, y, 0); m.material = material; m.parent = node;
            return m;
        };
    };
    if (station) { // a hut with a pitched roof and a door
        const add = stand(-.45, -.36, 1.05);
        add('CreateBox', { width: .27, height: .17, depth: .2 }, .08, f.mats.plastic('#fbf5e4', { gloss: .3 }));
        add('CreateCylinder', { height: .24, diameter: .42, tessellation: 3 }, .23, f.mats.plastic('#1f5f8b', { gloss: .3 })).rotation.set(Math.PI / 2, 0, Math.PI / 6 + Math.PI);
        add('CreateBox', { width: .08, height: .12, depth: .22 }, .06, f.mats.plastic('#5a3a22', { gloss: .3 }));
    }
    for (let k = 0; k < fires; k++) { // an orange flame with a bright heart
        const add = stand((k - (fires - 1) / 2) * .3 + (station ? .2 : 0), -.27, 1.05);
        const [outer, inner] = [f.mats.plastic('#e8430c', { gloss: .4, emissive: .35 }), f.mats.plastic('#ffc93c', { gloss: .3, emissive: .7 })];
        add('CreateSphere', { diameter: .25, segments: 12 }, .06, outer);
        add('CreateCylinder', { height: .3, diameterBottom: .235, diameterTop: 0, tessellation: 14 }, .24, outer);
        for (const [y, d, h] of [[.03, .13, 0], [.12, .115, .16]]) {
            const heart = h ? add('CreateCylinder', { height: h, diameterBottom: d, diameterTop: 0, tessellation: 12 }, y, inner) : add('CreateSphere', { diameter: d, segments: 10 }, y, inner);
            heart.position.z = -.1;
        }
    }
    const crew = [1, 2, 3, 4].filter(k => n & (4 << k));
    crew.forEach((k, j) => { // a figure in the player's colour, on the town's upper edge
        const add = stand((j - (crew.length - 1) / 2) * .32, .54, .95), colour = f.mats.plastic(f.ownerHex(k), { gloss: .6 });
        add('CreateCylinder', { height: .34, diameterBottom: .29, diameterTop: .1, tessellation: 16 }, .14, colour);
        add('CreateSphere', { diameter: .21, segments: 12 }, .36, colour);
    });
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
    mark(r, i) {
        // An oval round the town or card, above the tiles and clear of the name.
        const town = i % 18 < 8 && i < 108, ring = r.ring(i, r.colours.valid, 1.22, 0.07);
        ring.position.y += town ? 0.09 : 0.06;
        ring.scaling.set(town ? 1.14 : 1.08, 1, town ? 0.76 : 0.8);
    }
};
