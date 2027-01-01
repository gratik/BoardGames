// Lazy-loaded 3D Babylon.js renderer for High Striker (#256).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountHighStriker3D(container) {
    const views = [
        { name: 'Tower 3/4', alpha: -Math.PI / 2 + 0.35, beta: 1.25, radius: 13.8, targetY: 2.2, targetZ: 0 },
        { name: 'Front Bell', alpha: -Math.PI / 2, beta: 1.42, radius: 13.0, targetY: 2.4, targetZ: 0 },
        { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.55, radius: 13.2, targetY: 1.8, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.11, 0.04, 0.06]);
    const { B, scene, mat, box, cyl } = ctx;

    const mCream = mat('cream', '#fef3c7', { pow: 28 });
    const mWood = mat('hwood', '#78350f', { pow: 22 });
    const mRed = mat('hred', '#dc2626', { pow: 48 });
    const mGold = mat('hgold', '#f59e0b', { spec: '#fef08a', pow: 92 });
    const mIron = mat('iron', '#1e293b', { spec: '#94a3b8', pow: 64 });
    const mBar = mat('bar', '#ef4444', { emissive: '#991b1b', pow: 40 });
    const mPeak = mat('peak', '#fde047', { emissive: '#ca8a04', pow: 90 });

    // Wooden base & striker platform
    box('floor', 8.5, 0.35, 5.5, 0, -1.5, 0, mWood);
    cyl('pad', 1.6, 0.32, 0, -1.18, -1.3, mRed, null, 24);
    box('column', 1.5, 6.8, 0.65, 0, 2.05, 0.5, mCream);
    box('railL', 0.22, 6.8, 0.82, -0.82, 2.05, 0.5, mWood);
    box('railR', 0.22, 6.8, 0.82, 0.82, 2.05, 0.5, mWood);
    for (let i = 0; i < 10; i++) box(`tick-${i}`, 1.15, 0.08, 0.72, 0, -0.8 + i * 0.62, 0.5, i >= 8 ? mRed : mWood);

    // Rising puck + top brass bell
    const puck = cyl('puck', 0.92, 0.28, 0, -0.85, 0.06, mIron, null, 24);
    const bell = B.MeshBuilder.CreateCylinder('bell', { diameterTop: 0.42, diameterBottom: 1.38, height: 0.68, tessellation: 28 }, scene);
    bell.position.set(0, 5.8, 0.45); bell.material = mGold;

    // Live surge bar beside tower
    box('meter-bg', 0.7, 5.2, 0.35, -2.5, 1.3, 0.2, mIron);
    const bar = box('meter-fill', 0.52, 5.0, 0.42, -2.5, 1.3, 0.16, mBar);

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            puck.position.y = -0.85 + game.puck * 5.95;
            const h = Math.max(0.08, game.meter * 5.0);
            bar.scaling.y = h / 5.0;
            bar.position.y = -1.2 + h / 2;
            bar.material = game.meter >= 0.92 ? mPeak : mBar;
            bell.scaling.setAll(1 + game.bellRing * 0.16);
            bell.rotation.z = game.bellRing > 0 ? Math.sin(performance.now() * 0.05) * 0.18 * game.bellRing : 0;
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
