// Lazy-loaded rotatable 3D Babylon.js brass globe for Latitude Dial (#293).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountGlobe3D(container) {
    const views = [
        { name: 'Globe 3/4', alpha: -Math.PI / 2, beta: 1.18, radius: 9.8, targetY: 0.2, targetZ: 0 },
        { name: 'Polar North', alpha: -Math.PI / 2, beta: 0.42, radius: 9.8, targetY: 0.2, targetZ: 0 },
        { name: 'Equator', alpha: -Math.PI / 2 + 0.65, beta: 1.52, radius: 9.2, targetY: 0.2, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.02, 0.05, 0.08]);
    const { B, scene, mat, cyl } = ctx;

    const mOcean = mat('ocean', '#0e4c6b', { spec: '#7dd3fc', pow: 64 });
    const mBrass = mat('brass', '#c99d42', { spec: '#fef08a', pow: 92 });
    const mWood = mat('wood', '#6e3d19', { pow: 30 });
    const mRing = mat('gold', '#fde047', { emissive: '#ca8a04', pow: 95 });
    const mEq = mat('eq', '#99f6e4', { emissive: '#0f766e', pow: 50 });

    const sphere = B.MeshBuilder.CreateSphere('earth', { diameter: 4.4, segments: 32 }, scene);
    sphere.position.y = 0.25; sphere.material = mOcean;
    const meridian = B.MeshBuilder.CreateTorus('meridian', { diameter: 4.95, thickness: 0.14, tessellation: 44 }, scene);
    meridian.rotation.x = Math.PI / 2; meridian.rotation.z = Math.PI / 2; meridian.position.y = 0.25; meridian.material = mBrass;
    const eq = B.MeshBuilder.CreateTorus('equator', { diameter: 4.46, thickness: 0.05, tessellation: 40 }, scene);
    eq.position.y = 0.25; eq.material = mEq;

    // Live latitude indicator band
    const marker = B.MeshBuilder.CreateTorus('latMarker', { diameter: 4.5, thickness: 0.12, tessellation: 40 }, scene);
    marker.material = mRing;

    cyl('stand-base', 2.9, 0.36, 0, -2.25, 0, mWood, null, 32);
    cyl('stand-post', 0.32, 0.85, 0, -1.85, 0, mBrass, null, 20);

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const rad = ((game?.guess ?? 0) * Math.PI) / 180;
            const r = 2.22;
            marker.position.y = 0.25 + Math.sin(rad) * r;
            marker.scaling.x = marker.scaling.z = Math.max(0.18, Math.cos(rad));
            sphere.rotation.y += 0.004;
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
