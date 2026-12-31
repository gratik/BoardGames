// Real 3D Babylon.js WebGL renderer for Shove Ha'penny (#211): incised Welsh slate beds & brass coins.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Pub View', alpha: -Math.PI / 2, beta: 0.90, radius: 8.8, targetY: 0.0, targetZ: 0.0 },
    { name: 'Low Slate', alpha: -Math.PI / 2, beta: 1.18, radius: 7.4, targetY: 0.2, targetZ: 0.2 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.22, radius: 9.4, targetY: 0.0, targetZ: 0.0 },
];

const mx = (x) => ((x - 260) / 188) * 2.15;
const mz = (y) => ((260 - y) / 240) * 2.75;

export async function mountShove3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.10, 0.06, 0.04]);
    const { B, scene, mat, box, cyl } = ctx;

    const mOak = mat('shOak', '#4a2a14', { spec: '#b87d44', pow: 28 });
    const mBrass = mat('shBrass', '#e5b94c', { spec: '#fff9d6', pow: 112 });
    const mSlate = mat('shSlate', '#23282e', { spec: '#64748b', pow: 18 });
    const mLine = mat('shLine', '#cbd5e1', { spec: '#ffffff', pow: 24 });

    box('oakFrame', 5.1, 0.28, 6.2, 0, -0.18, 0, mOak);
    box('slate', 4.35, 0.14, 5.5, 0, -0.02, 0, mSlate);
    box('railL', 0.34, 0.38, 6.2, -2.35, 0.10, 0, mOak);
    box('railR', 0.34, 0.38, 6.2, 2.35, 0.10, 0, mOak);
    box('railT', 5.04, 0.38, 0.34, 0, 0.10, 2.94, mOak);

    for (let b = 0; b <= 9; b++) {
        const y = 64 + b * 42;
        box(`ln${b}`, 4.3, 0.025, 0.04, 0, 0.06, mz(y), mLine);
    }

    const pool = Array.from({ length: 24 }, (_, i) => {
        const c = cyl(`shc${i}`, 0.36, 0.07, 0, 0.10, 0, mBrass, null, 22);
        c.setEnabled(false);
        return c;
    });

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const coins = game.coins ?? [];
            for (let i = 0; i < pool.length; i++) {
                const m = pool[i];
                if (i < coins.length) {
                    m.setEnabled(true);
                    m.position.set(mx(coins[i].x), 0.10, mz(coins[i].y));
                } else {
                    m.setEnabled(false);
                }
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
