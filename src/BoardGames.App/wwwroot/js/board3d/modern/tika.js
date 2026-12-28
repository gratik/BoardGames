import { startBoard, speckle, text } from './kit.js';
import { run } from './tikaPhysics.js';

const colours = ['#125b9c', '#bd3021'];
const end = c => c[28] % 2 ? 1 : -1;

function build(B, scene, mats) {
    const board = startBoard(B, scene, mats, {
        name: 'tika', w: 18, d: 32, margin: 0, beta: 0.8, res: 64, gloss: 0.02,
        draw(ctx, px, res) {
            speckle(ctx, 1152, 2048, '#819945', '#39582c66', '#efdf7844', 72000);
            const lane = ctx.createLinearGradient(410, 0, 742, 0);
            ['#96703400', '#b88a4c', '#d9b778', '#b88a4c', '#96703400']
                .forEach((colour, i) => lane.addColorStop(i / 4, colour));
            ctx.fillStyle = lane;
            ctx.fillRect(410, 0, 332, 2048);
            for (let i = 0; i < 18000; i++) {
                ctx.fillStyle = i % 2 ? '#54341124' : '#ffefaa44';
                ctx.fillRect(410 + i * 89 % 332, i * 619 % 2048, 3, 3 + i % 11);
            }
            ctx.strokeStyle = '#fff1b2';
            ctx.lineWidth = 5;
            ctx.strokeRect(...px(-2, 13), 4 * res, 26 * res);
        },
    });
    board.root.getChildMeshes()[0].setEnabled(false);
    function mesh(m, parent, x, y, z, colour) {
        m.parent = parent;
        m.position.set(x, y, z);
        m.material = mats.plastic(colour);
        m.isPickable = false;
        return m;
    }
    for (const sign of [-1, 1]) for (let i = 0; i < 11; i++) {
        const x = sign * (8 + 0.35 * Math.sin(i)), z = i * 2.8 - 14;
        mesh(B.MeshBuilder.CreateCylinder('pole', { diameter: 0.11, height: 2.6 }, scene),
            board.root, x, 1.3, z, '#76522d');
        for (let j = 0; j < 7; j++) {
            const leaf = B.MeshBuilder.CreateSphere('vine', { diameterX: 0.83, diameterY: 0.13, diameterZ: 0.54, segments: 5 }, scene);
            mesh(leaf, board.root, x + 0.31 * Math.sin(j * 2), 0.3 + j * 0.35,
                z + 0.31 * Math.cos(j * 2), j % 2 ? '#397031' : '#739935');
            leaf.rotation.z = Math.sin(j * 2) * 0.6;
        }
    }
    // Reuse the signs so a new distance does not allocate another material each throw.
    function sign(w, d, x, z, tilt = 0) {
        const face = B.MeshBuilder.CreateGround('sign', { width: w, height: d }, scene);
        face.parent = board.root;
        face.position.set(x, 0.04 + Math.sin(tilt) * d / 2, z);
        face.rotation.x = -tilt;
        const mat = new B.StandardMaterial('paint', scene);
        const map = new B.DynamicTexture('sign', { width: w * 96, height: d * 96 }, scene, false);
        mat.diffuseTexture = map;
        mat.specularColor = B.Color3.Black();
        face.material = mat;
        face.onDisposeObservable.add(() => mat.dispose(false, true));
        return (words, colour, at = z) => {
            face.setEnabled(!!words);
            face.position.z = at;
            const ctx = map.getContext();
            ctx.fillStyle = colour;
            ctx.fillRect(0, 0, w * 96, d * 96);
            text(ctx, words, w * 48, d * 48, Math.min(d * 65, 140 * w / Math.max(1, words.length)), '#fff9de');
            map.update();
        };
    }
    board.scores = [sign(5, 2, -5.2, -10), sign(5, 2, 5.2, -10)];
    board.strings = [-5.6, 5.6].map(x => sign(4, 1.4, x, -12));
    board.launch = sign(4, 1.5, 5.6, 0);
    board.wind = sign(10, 2.4, 0, 14.6, 0.95); // stands up, to be read from the near end
    // The metres are counted from the end thrown from, so they move over when the parties change ends.
    board.metres = [-2.75, 2.75].flatMap(x => Array.from({ length: 6 }, (_, i) => ({ at: 5 * i, show: sign(1.2, 1, x, 0) })));
    board.best = sign(6, 2, 0, -14.6);
    board.ring = mesh(B.MeshBuilder.CreateTorus('leader', {
        diameter: 1.25, thickness: 0.09, tessellation: 36,
    }, scene), board.root, 0, 0.08, 0, '#fff9bd');
    board.ring.setEnabled(false);
    board.reeds = Array.from({ length: 8 }, (_, i) => {
        const root = new B.TransformNode('reed', scene);
        root.parent = board.root;
        function cane(z, length, diameter, colour) {
            const m = B.MeshBuilder.CreateCylinder('cane', { height: length, diameter, tessellation: 10 }, scene);
            mesh(m, root, 0, 0, z, colour);
            m.rotation.x = Math.PI / 2;
            return m;
        }
        cane(0, 2.4, 0.24, '#ffe193');
        cane(-0.94, 0.48, 0.34, colours[i >> 2]);
        const knots = Array.from({ length: 7 }, (_, j) => cane(-0.53 + j * 0.26, 0.1, 0.31, '#673919'));
        const count = sign(1, 1, (i < 4 ? -7.5 : 3.9) + i % 4 * 1.2, -8);
        const path = Array.from({ length: 65 }, (_, n) => new B.Vector3(
            0.22 * Math.cos(n * Math.PI / 8), 0.22 * Math.sin(n * Math.PI / 8), -0.82 + n * 0.012));
        const cord = mesh(B.MeshBuilder.CreateTube('string', { path, radius: 0.065, tessellation: 6 }, scene),
            root, 0, 0, 0, '#00f5da');
        return { root, knots, count, cord };
    });
    return board;
}

function place(r, s) {
    const b = r.board, c = s.counts;
    b.shown = s;
    b.reeds.forEach(({ root, knots, count, cord }, i) => {
        const d = c[8 + i], x = (i < 4 ? -7.5 : 3.9) + i % 4 * 1.2;
        root.setEnabled(!!c[i] && d !== 1);
        cord.setEnabled(c[41 + (i >> 2)] === i + 1);
        root.rotation.x = 0;
        root.position.set(d ? (c[16 + i] - 3000) / 1000 : x, 0.15,
            d ? end(c) * (d / 1000 - 13) : -6);
        knots.forEach((m, j) => m.setEnabled(j < c[i]));
        count(!d && c[i] ? String(c[i]) : '', c[30] === i + 1 ? '#996300' : colours[i >> 2]);
    });
    b.strings.forEach((show, i) => show(s.variant === 3 && c[28] && !c[41 + i] ? 'String' : '', '#00655e'));
    b.launch('', '#254935');
    b.scores.forEach((show, i) => show((i ? 'Red ' : 'Blue ') + c[24 + i], colours[i]));
    b.metres.forEach(({ at, show }) => show(String(at), '#62783a', end(c) * (at - 13)));
    const breeze = ['⇇ Left', '← Left', 'Calm', 'Right →', 'Right ⇉'][c[29]];
    b.wind(c[28] ? (end(c) > 0 ? '↑  ' : '↓  ') + breeze : 'Tika', '#254935');
    const i = c[32] - 1, d = c[8 + i] / 1000;
    b.best(i < 0 ? '' : d.toFixed(2) + ' m', colours[i >> 2]);
    b.ring.setEnabled(i >= 0);
    if (i >= 0) b.ring.position.set(b.reeds[i].root.position.x, 0.08, end(c) * (d - 13));
}

function sync(r, s) {
    const b = r.board;
    b.queue ??= [];
    b.queue.push(s);
    function advance() {
        if (r.disposed || b !== r.board || b.busy || !b.queue.length) return;
        const next = b.queue.shift(), c = next.counts, old = b.shown?.counts;
        function settle() {
            if (r.disposed || b !== r.board) return;
            place(r, next);
            b.busy = false;
            advance();
        }
        if (!old || !r.gfx.animations || c[33] !== old[33] + 1) return settle();
        const i = c[36], reed = b.reeds[i].root, frames = [];
        const pitch = Math.floor(c[38] / 100) - 3;
        b.reeds[i].cord.setEnabled(pitch === 3);
        if (next.variant === 3) b.launch(['Plain', 'String', 'Foot'][pitch - 2], colours[i >> 2], end(old) > 0 ? -3.5 : 12);
        const stops = (x, z) => b.reeds.some((_, k) => old[8 + k] > 1 &&
            Math.abs(3000 + x * 1000 - old[16 + k]) <= 100 && Math.abs(z * 1000 - old[8 + k]) <= 900);
        const [x, z] = run(old[i], c[37] - 2, pitch, c[38] % 100 - 10, old[29] - 2,
            stops, (x, z, h) => frames.push([x, h + 0.15, end(old) * (z - 13)]));
        // The last fraction of the slide can be shorter than a frame.
        if (z > 0) frames.push([x, 0.15, end(old) * (z - 13)]);
        b.busy = true;
        let hit = false;
        r.tweens.add({ owner: 'tika', duration: frames.length * 17 * r.pace / 260, easing: t => t,
            update(t) {
                const j = Math.floor(t * (frames.length - 1));
                reed.position.set(...frames[j]);
                const prev = frames[Math.max(0, j - 1)];
                reed.rotation.x = -end(old) * Math.atan2(frames[j][1] - prev[1], Math.abs(frames[j][2] - prev[2]));
                if (!hit && j >= 4) { hit = true; r.sfx('capture'); }
            },
            done() { r.sfx('land'); settle(); },
        });
    }
    advance();
    return true;
}

export default { build, place, sync, piece: () => null, variant: () => '' };
