// Real 3D Babylon.js WebGL renderer for Tiddlywinks (#214): green baize, ivory cup & arcing winks.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Mat View', alpha: -Math.PI / 2, beta: 0.86, radius: 8.6, targetY: 0.1, targetZ: 0.1 },
    { name: 'Low Arc', alpha: -Math.PI / 2, beta: 1.22, radius: 7.2, targetY: 0.35, targetZ: 0.25 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.22, radius: 9.2, targetY: 0.0, targetZ: 0.0 },
];

const mx = (x) => ((x - 260) / 210) * 2.4;
const mz = (y) => ((260 - y) / 210) * 2.4;

export async function mountTiddly3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.06, 0.12, 0.08]);
    const { B, scene, mat, box, cyl } = ctx;

    const mFelt = mat('twFelt', '#1d5437', { spec: '#4e9c72', pow: 8 });
    const mGold = mat('twGold', '#e0b354', { spec: '#fff7cc', pow: 72 });
    const mIvory = mat('twIvory', '#f8f2e1', { spec: '#ffffff', pow: 44 });
    const mDark = mat('twDark', '#18120b', { spec: '#000000', pow: 4 });
    const mOak = mat('twOak', '#4a2a14', { spec: '#b87d44', pow: 22 });

    box('table', 5.6, 0.24, 5.6, 0, -0.18, 0, mOak);
    box('mat', 5.1, 0.08, 5.1, 0, -0.02, 0, mFelt);

    const ring = B.MeshBuilder.CreateTorus('twRing', { diameter: 1.94, thickness: 0.04, tessellation: 36 }, scene);
    ring.position.set(0, 0.03, mz(230)); ring.material = mGold;

    const cup = B.MeshBuilder.CreateTorus('twCup', { diameter: 0.62, thickness: 0.16, tessellation: 28 }, scene);
    cup.position.set(0, 0.14, mz(230)); cup.material = mIvory;
    cyl('twPit', 0.56, 0.04, 0, 0.04, mz(230), mDark, null, 20);

    const active = cyl('twAct', 0.26, 0.06, 0, 0.2, 0, mat('twRed', '#ef4444', { pow: 64 }), null, 18);
    active.setEnabled(false);

    const pool = Array.from({ length: 14 }, (_, i) => {
        const w = cyl(`twl${i}`, 0.24, 0.05, 0, 0.05, 0, mIvory, null, 16);
        w.setEnabled(false);
        return w;
    });

    const colorCache = new Map();
    const getCol = (hex) => {
        if (!colorCache.has(hex)) colorCache.set(hex, mat(`twc_${hex}`, hex, { spec: '#fff', pow: 64 }));
        return colorCache.get(hex);
    };

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const landed = game.landed ?? [];
            for (let i = 0; i < pool.length; i++) {
                const m = pool[i];
                if (i < landed.length) {
                    m.setEnabled(true);
                    m.material = getCol(landed[i].col);
                    m.position.set(mx(landed[i].x), 0.05, mz(landed[i].y));
                } else {
                    m.setEnabled(false);
                }
            }
            if (game.wink) {
                active.setEnabled(true);
                active.material = getCol(game.wink.col);
                active.position.set(mx(game.wink.x), 0.08 + game.wink.z * 0.012, mz(game.wink.y));
            } else {
                active.setEnabled(false);
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
