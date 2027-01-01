// Lazy-loaded 3D Babylon.js renderer for Horizon Gauge (#276).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountHorizonGauge3D(container) {
    const views = [
        { name: 'Cockpit Front', alpha: -Math.PI / 2, beta: 1.48, radius: 10.2, targetY: 0.4, targetZ: 0 },
        { name: 'Panel 3/4', alpha: -Math.PI / 2 + 0.4, beta: 1.24, radius: 10.8, targetY: 0.4, targetZ: 0 },
        { name: 'Low Gimbal', alpha: -Math.PI / 2, beta: 1.62, radius: 9.2, targetY: 0.5, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.02, 0.05, 0.09]);
    const { B, scene, mat, box } = ctx;

    const mBrass = mat('hbrass', '#b98b37', { spec: '#fef08a', pow: 92 });
    const mSky = mat('sky', '#0284c7', { emissive: '#0369a1', pow: 60 });
    const mEarth = mat('earth', '#78350f', { pow: 32 });
    const mLevel = mat('lvl', '#4ade80', { emissive: '#15803d', pow: 90 });
    const mWarn = mat('warn', '#fde047', { emissive: '#a16207', pow: 90 });
    const mWhite = mat('wbar', '#f8fafc', { emissive: '#cbd5e1', pow: 50 });

    const ring = B.MeshBuilder.CreateTorus('bezel', { diameter: 6.4, thickness: 0.45, tessellation: 40 }, scene);
    ring.rotation.x = Math.PI / 2; ring.position.set(0, 0.4, -0.35); ring.material = mBrass;

    const ball = new B.TransformNode('ball', scene);
    ball.position.set(0, 0.4, 0.2);
    const sky = B.MeshBuilder.CreateSphere('skyHemi', { diameter: 5.7, slice: 0.5 }, scene);
    sky.material = mSky; sky.parent = ball;
    const earth = B.MeshBuilder.CreateSphere('earthHemi', { diameter: 5.7, slice: 0.5 }, scene);
    earth.rotation.x = Math.PI; earth.material = mEarth; earth.parent = ball;
    const line = B.MeshBuilder.CreateTorus('hline', { diameter: 5.74, thickness: 0.11, tessellation: 40 }, scene);
    line.material = mWhite; line.parent = ball;

    // Fixed wings reticle
    const wL = box('wL', 1.45, 0.16, 0.16, -1.25, 0.4, -2.85, mLevel);
    const wR = box('wR', 1.45, 0.16, 0.16, 1.25, 0.4, -2.85, mLevel);
    const dot = B.MeshBuilder.CreateSphere('centerDot', { diameter: 0.28 }, scene);
    dot.position.set(0, 0.4, -2.85); dot.material = mWarn;

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            ball.rotation.z = -(game.bank * Math.PI) / 180;
            const wm = Math.abs(game.bank) <= 12 ? mLevel : mWarn;
            wL.material = wm; wR.material = wm;
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
