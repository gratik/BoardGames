// Real 3D Babylon.js WebGL renderer for Ring Toss (#228): boardwalk cedar deck, brass pegs & rope rings.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Booth View', alpha: -Math.PI / 2, beta: 0.96, radius: 9.0, targetY: 0.2, targetZ: 0.2 },
    { name: 'Side Arc', alpha: -0.68, beta: 1.12, radius: 9.0, targetY: 0.3, targetZ: 0.2 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.24, radius: 9.6, targetY: 0.0, targetZ: 0.0 },
];

const PEGS = [
    { x: 140, y: 120 }, { x: 260, y: 105 }, { x: 380, y: 120 },
    { x: 195, y: 215 }, { x: 325, y: 215 }, { x: 260, y: 310 },
];
const mx = (x) => ((x - 260) / 210) * 2.4;
const mz = (y) => ((260 - y) / 210) * 2.4;

export async function mountRing3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.09, 0.05, 0.02]);
    const { B, scene, mat, box, cyl } = ctx;

    const mCedar = mat('rtCedar', '#7c4c26', { spec: '#deb38c', pow: 22 });
    const mBrass = mat('rtBrass', '#e5b94c', { spec: '#fff7cc', pow: 96 });
    const mRed = mat('rtRed', '#dc2626', { spec: '#fecaca', pow: 36 });
    const mMiss = mat('rtMiss', '#cbd5e1', { spec: '#ffffff', pow: 20 });

    box('deck', 5.8, 0.28, 5.8, 0, -0.18, 0, mCedar);
    PEGS.forEach((p, i) => cyl(`rtpeg${i}`, 0.22, 0.88, mx(p.x), 0.38, mz(p.y), mBrass, null, 14));

    const flying = B.MeshBuilder.CreateTorus('rtFly', { diameter: 0.56, thickness: 0.09, tessellation: 24 }, scene);
    flying.material = mRed;
    flying.setEnabled(false);

    const pool = Array.from({ length: 14 }, (_, i) => {
        const t = B.MeshBuilder.CreateTorus(`rtl${i}`, { diameter: 0.56, thickness: 0.09, tessellation: 20 }, scene);
        t.material = mRed;
        t.setEnabled(false);
        return t;
    });

    const ready = B.MeshBuilder.CreateTorus('rtReady', { diameter: 0.62, thickness: 0.10, tessellation: 24 }, scene);
    ready.material = mRed;
    ready.position.set(0, 0.10, mz(468));

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const landed = game.landed ?? [];
            for (let i = 0; i < pool.length; i++) {
                if (i < landed.length) {
                    pool[i].setEnabled(true);
                    pool[i].material = landed[i].hit ? mRed : mMiss;
                    pool[i].position.set(mx(landed[i].x), 0.06, mz(landed[i].y));
                } else {
                    pool[i].setEnabled(false);
                }
            }
            if (game.ring) {
                ready.setEnabled(false);
                flying.setEnabled(true);
                flying.position.set(mx(game.ring.x), 0.14 + game.ring.z * 0.012, mz(game.ring.y));
            } else {
                flying.setEnabled(false);
                ready.setEnabled(!game.over && game.left > 0);
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
