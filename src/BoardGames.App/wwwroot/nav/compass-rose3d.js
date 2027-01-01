// Lazy-loaded 3D Babylon.js renderer for Compass Rose (#273).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountCompassRose3D(container) {
    const views = [
        { name: 'Binnacle 3/4', alpha: -Math.PI / 2, beta: 0.72, radius: 10.6, targetY: 0, targetZ: 0 },
        { name: 'Top Dial', alpha: -Math.PI / 2, beta: 0.14, radius: 10.0, targetY: 0, targetZ: 0 },
        { name: 'Brass Rim', alpha: -Math.PI / 2 + 0.45, beta: 1.15, radius: 9.8, targetY: 0.1, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.02, 0.05, 0.09]);
    const { B, scene, mat, box, cyl } = ctx;

    const mBrass = mat('brass', '#b98b37', { spec: '#fef08a', pow: 92 });
    const mDial = mat('dial', '#0b2236', { pow: 36 });
    const mRed = mat('nred', '#ef4444', { emissive: '#991b1b', pow: 64 });
    const mSilver = mat('nsil', '#e2e8f0', { spec: '#ffffff', pow: 100 });
    const mGold = mat('ntick', '#fde68a', { emissive: '#a16207', pow: 72 });

    cyl('bowl', 7.2, 0.85, 0, -0.35, 0, mBrass, null, 40);
    cyl('face', 6.4, 0.16, 0, 0.05, 0, mDial, null, 40);
    B.MeshBuilder.CreateTorus('bezel', { diameter: 6.7, thickness: 0.36, tessellation: 40 }, scene).material = mBrass;

    for (let i = 0; i < 24; i++) {
        const a = (i * 15 * Math.PI) / 180;
        const r = i % 6 === 0 ? 2.65 : 2.85;
        const t = box(`tk-${i}`, i % 6 === 0 ? 0.16 : 0.08, 0.1, i % 6 === 0 ? 0.65 : 0.32, Math.sin(a) * r, 0.16, Math.cos(a) * r, i === 0 ? mRed : mGold);
        t.rotation.y = a;
    }

    const needle = new B.TransformNode('needle', scene);
    needle.position.set(0, 0.28, 0);
    const north = box('north', 0.22, 0.12, 2.3, 0, 0, 1.05, mRed, needle);
    north.parent = needle;
    const south = box('south', 0.2, 0.11, 1.4, 0, 0, -0.65, mSilver, needle);
    south.parent = needle;
    cyl('hub', 0.56, 0.32, 0, 0.32, 0, mBrass, null, 20);

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const target = (game.heading * Math.PI) / 180;
            needle.rotation.y += (target - needle.rotation.y) * 0.25;
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
