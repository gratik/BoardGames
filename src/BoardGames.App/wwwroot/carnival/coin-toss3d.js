// Lazy-loaded 3D Babylon.js renderer for Plate Toss (#258).
import { createEMScene } from '../electromech/em3d-utils.js';

const PLATES_2D = [
    { x: 120, y: 120, r: 34, pts: 100, col: '#38bdf8' },
    { x: 240, y: 92, r: 28, pts: 250, col: '#fde047' },
    { x: 360, y: 120, r: 34, pts: 100, col: '#f472b6' },
    { x: 180, y: 210, r: 36, pts: 75, col: '#4ade80' },
    { x: 300, y: 210, r: 36, pts: 75, col: '#fb923c' },
];

export async function mountCoinToss3D(container, onToss) {
    const views = [
        { name: 'Booth 3/4', alpha: -Math.PI / 2, beta: 0.85, radius: 12.2, targetY: 0, targetZ: 0.3 },
        { name: 'Top Aim', alpha: -Math.PI / 2, beta: 0.18, radius: 12.0, targetY: 0, targetZ: 0 },
        { name: 'Counter Low', alpha: -Math.PI / 2 + 0.38, beta: 1.18, radius: 11.4, targetY: 0, targetZ: 0.2 },
    ];
    const ctx = await createEMScene(container, views, [0.12, 0.04, 0.06]);
    const { B, scene, mat, box, cyl } = ctx;

    const mCounter = mat('ccnt', '#1e293b', { pow: 24 });
    const mRim = mat('crim', '#78350f', { pow: 30 });
    const mPorcelain = mat('porc', '#fff7ed', { spec: '#ffffff', pow: 96 });
    const mCoin = mat('coin', '#e2e8f0', { spec: '#ffffff', pow: 120 });
    const mMiss = mat('miss', '#64748b', { pow: 40 });

    const table = box('table', 10.6, 0.4, 7.6, 0, -0.22, 0, mCounter);
    box('rimL', 0.45, 0.65, 8.0, -5.4, -0.1, 0, mRim);
    box('rimR', 0.45, 0.65, 8.0, 5.4, -0.1, 0, mRim);
    box('rimB', 11.2, 0.65, 0.45, 0, -0.1, 3.85, mRim);

    const to3D = (x2, y2) => [(x2 - 240) / 48, (180 - y2) / 48];
    PLATES_2D.forEach((p, i) => {
        const [px, pz] = to3D(p.x, p.y);
        const rim = cyl(`pr-${i}`, (p.r / 48) * 2.1, 0.14, px, 0.07, pz, mat(`pc-${i}`, p.col, { spec: '#ffffff', pow: 90 }), null, 32);
        const inner = cyl(`pi-${i}`, (p.r / 48) * 1.45, 0.17, px, 0.085, pz, mPorcelain, null, 28);
        rim.metadata = { x2: p.x, y2: p.y };
        inner.metadata = { x2: p.x, y2: p.y };
    });
    table.metadata = { isTable: true };

    const coinMeshes = [];
    scene.onPointerDown = () => {
        const pick = scene.pick(scene.pointerX, scene.pointerY);
        if (!pick?.hit) return;
        const p = pick.pickedPoint;
        if (p) onToss?.(p.x * 48 + 240, 180 - p.z * 48);
    };

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            while (coinMeshes.length < game.landed.length) {
                const c = game.landed[coinMeshes.length];
                const [cx, cz] = to3D(c.x, c.y);
                const m = cyl(`coin-${coinMeshes.length}`, 0.36, 0.06, cx, c.hit ? 0.22 : 0.05, cz, c.hit ? mCoin : mMiss, null, 20);
                coinMeshes.push(m);
            }
            while (coinMeshes.length > game.landed.length) {
                coinMeshes.pop().dispose();
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
