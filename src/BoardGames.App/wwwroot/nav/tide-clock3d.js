// Lazy-loaded 3D Babylon.js renderer for Tide Clock (#275).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountTideClock3D(container) {
    const views = [
        { name: 'Clock 3/4', alpha: -Math.PI / 2, beta: 0.74, radius: 10.6, targetY: 0, targetZ: 0 },
        { name: 'Top Dial', alpha: -Math.PI / 2, beta: 0.14, radius: 10.0, targetY: 0, targetZ: 0 },
        { name: 'Brass Bezel', alpha: -Math.PI / 2 + 0.42, beta: 1.18, radius: 9.8, targetY: 0.1, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.02, 0.05, 0.09]);
    const { B, scene, mat, box, cyl } = ctx;

    const mBrass = mat('tbrass', '#b98b37', { spec: '#fef08a', pow: 92 });
    const mFace = mat('tface', '#082032', { pow: 36 });
    const mWater = mat('twater', '#38bdf8', { emissive: '#0284c7', pow: 80 });
    const mHand = mat('thand', '#fde047', { emissive: '#ca8a04', pow: 95 });

    cyl('case', 7.2, 0.85, 0, -0.35, 0, mBrass, null, 40);
    cyl('dial', 6.4, 0.16, 0, 0.05, 0, mFace, null, 40);
    B.MeshBuilder.CreateTorus('rim', { diameter: 6.7, thickness: 0.36, tessellation: 40 }, scene).material = mBrass;
    box('highZone', 1.4, 0.12, 0.36, 0, 0.16, 2.75, mWater);
    box('lowZone', 1.4, 0.12, 0.36, 0, 0.16, -2.75, mWater);

    const handPivot = new B.TransformNode('hand', scene);
    handPivot.position.y = 0.28;
    box('ptr', 0.22, 0.14, 2.55, 0, 0, 1.15, mHand, handPivot);
    cyl('hub', 0.56, 0.3, 0, 0.32, 0, mBrass, null, 20);

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            handPivot.rotation.y = game.angle;
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
