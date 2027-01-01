// Lazy-loaded 3D Babylon.js renderer for Cyclone Stop (#277).
import { createEMScene } from '../electromech/em3d-utils.js';

const BULBS = 20;

export async function mountWhirlStop3D(container) {
    const views = [
        { name: 'Cabinet 3/4', alpha: -Math.PI / 2, beta: 0.72, radius: 12.2, targetY: 0, targetZ: 0 },
        { name: 'Top Ring', alpha: -Math.PI / 2, beta: 0.16, radius: 11.4, targetY: 0, targetZ: 0 },
        { name: 'Bulb Low', alpha: -Math.PI / 2 + 0.45, beta: 1.16, radius: 10.6, targetY: 0.1, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.06, 0.04, 0.08]);
    const { B, scene, mat, cyl } = ctx;

    const mBase = mat('cbase', '#1e1628', { pow: 28 });
    const mRim = mat('crim', '#3b2e4d', { pow: 48 });
    const mOff = mat('boff', '#2d2636', { pow: 24 });
    const mTop = mat('btop', '#22c55e', { emissive: '#15803d', pow: 90 });
    const mOn = mat('bon', '#fbbf24', { emissive: '#d97706', pow: 100 });

    cyl('deck', 9.2, 0.65, 0, -0.35, 0, mBase, null, 40);
    B.MeshBuilder.CreateTorus('trim', { diameter: 9.2, thickness: 0.28, tessellation: 40 }, scene).material = mRim;
    cyl('hub', 2.4, 0.36, 0, 0.12, 0, mRim, null, 28);

    const bulbs = Array.from({ length: BULBS }, (_, i) => {
        const a = Math.PI / 2 - (i / BULBS) * Math.PI * 2;
        const s = B.MeshBuilder.CreateSphere(`bulb-${i}`, { diameter: 0.72 }, scene);
        s.position.set(Math.cos(a) * 3.5, 0.26, Math.sin(a) * 3.5);
        s.material = i === 0 ? mTop : mOff;
        return s;
    });

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const active = Math.floor(game.pos) % BULBS;
            bulbs.forEach((b, i) => {
                b.material = i === active ? mOn : i === 0 ? mTop : mOff;
                b.scaling.setAll(i === active ? 1.28 : 1.0);
            });
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
