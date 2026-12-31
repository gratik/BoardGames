// Real 3D Babylon.js WebGL renderer for Kubb Table (#213): lawn felt, 5 birch kubbs, crowned King & baton.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Pitch View', alpha: -Math.PI / 2, beta: 0.96, radius: 9.0, targetY: 0.25, targetZ: 0.1 },
    { name: 'Low Toss', alpha: -Math.PI / 2, beta: 1.22, radius: 7.4, targetY: 0.4, targetZ: 0.4 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.24, radius: 9.6, targetY: 0.0, targetZ: 0.0 },
];

const mx = (x) => ((x - 260) / 210) * 2.45;
const mz = (y) => ((260 - y) / 210) * 2.45;

export async function mountKubb3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.07, 0.12, 0.06]);
    const { B, scene, mat, box, cyl } = ctx;

    const mLawn = mat('kbLawn', '#2e6e31', { spec: '#7cc980', pow: 8 });
    const mBirch = mat('kbBirch', '#e5cfa3', { spec: '#fff8e0', pow: 22 });
    const mCrown = mat('kbCrown', '#b42318', { spec: '#fecaca', pow: 48 });
    const mBaton = mat('kbBaton', '#c4965b', { spec: '#ffeed1', pow: 24 });
    const mOak = mat('kbOak', '#4a2a14', { spec: '#b87d44', pow: 22 });

    box('frame', 5.8, 0.28, 5.8, 0, -0.18, 0, mOak);
    box('lawn', 5.3, 0.10, 5.3, 0, -0.02, 0, mLawn);

    const kubbMeshes = Array.from({ length: 5 }, (_, i) => box(`kubb${i}`, 0.36, 0.72, 0.36, mx(110 + i * 75), 0.38, mz(120), mBirch));
    const king = new B.TransformNode('kbKing', scene);
    king.position.set(0, 0.02, mz(245));
    box('kBody', 0.48, 0.96, 0.48, 0, 0.48, 0, mBirch, king);
    box('kCrown', 0.50, 0.22, 0.50, 0, 1.04, 0, mCrown, king);

    const baton = cyl('kbBat', 0.18, 0.85, 0, 0.35, -2.0, mBaton, null, 12);
    baton.rotation.z = Math.PI / 2;
    baton.setEnabled(false);

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            game.kubbs.forEach((k, i) => {
                kubbMeshes[i].rotation.x = k.up ? 0 : Math.PI / 2.05;
                kubbMeshes[i].position.y = k.up ? 0.38 : 0.18;
            });
            king.rotation.x = game.kingUp ? 0 : Math.PI / 2.05;
            king.position.y = game.kingUp ? 0.02 : 0.24;
            if (game.baton) {
                baton.setEnabled(true);
                baton.position.set(mx(game.baton.x), 0.42, mz(game.baton.y));
                baton.rotation.y = game.baton.rot;
            } else {
                baton.setEnabled(false);
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
