// Real 3D Babylon.js WebGL renderer for Tabletop Shuffleboard (#212): butcher-block alley & chrome pucks.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Alley View', alpha: -Math.PI / 2, beta: 1.02, radius: 9.0, targetY: 0.0, targetZ: 0.2 },
    { name: 'Edge Cliff', alpha: -0.58, beta: 1.08, radius: 8.6, targetY: 0.1, targetZ: 1.2 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.24, radius: 9.8, targetY: 0.0, targetZ: 0.0 },
];

const mx = (x) => ((x - 260) / 134) * 1.55;
const mz = (y) => ((260 - y) / 220) * 2.85;

export async function mountShuffle3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.09, 0.05, 0.02]);
    const { scene, mat, box, cyl } = ctx;

    const mMaple = mat('sfMaple', '#966b3a', { spec: '#f5deb3', pow: 48 });
    const mGutter = mat('sfGutter', '#1c1109', { spec: '#000000', pow: 4 });
    const mOak = mat('sfOak', '#4a2a14', { spec: '#b87d44', pow: 28 });
    const mLine = mat('sfLine', '#7f1d1d', { spec: '#fca5a5', pow: 20 });
    const mRed = mat('sfRed', '#b42318', { spec: '#ffc4bd', pow: 112 });
    const mBlue = mat('sfBlue', '#2563eb', { spec: '#e0f2fe', pow: 112 });

    box('cradle', 4.3, 0.28, 6.4, 0, -0.22, 0, mOak);
    box('gutterL', 0.44, 0.16, 6.2, -1.82, -0.06, 0, mGutter);
    box('gutterR', 0.44, 0.16, 6.2, 1.82, -0.06, 0, mGutter);
    box('alley', 3.16, 0.20, 6.0, 0, -0.02, 0, mMaple);

    for (const y of [92, 146, 210, 280]) {
        box(`sline${y}`, 3.16, 0.02, 0.05, 0, 0.09, mz(y), mLine);
    }

    const pool = Array.from({ length: 12 }, (_, i) => {
        const p = cyl(`sfp${i}`, 0.36, 0.14, 0, 0.15, 0, mRed, null, 20);
        p.setEnabled(false);
        return p;
    });

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const pucks = game.pucks ?? [];
            for (let i = 0; i < pool.length; i++) {
                const m = pool[i];
                if (i < pucks.length) {
                    m.setEnabled(true);
                    m.material = pucks[i].p === 1 ? mRed : mBlue;
                    m.position.set(mx(pucks[i].x), 0.15, mz(pucks[i].y));
                } else {
                    m.setEnabled(false);
                }
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
