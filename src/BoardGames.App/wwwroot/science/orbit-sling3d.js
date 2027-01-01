// Lazy-loaded 3D Babylon.js renderer for Orbit Sling (#269).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountOrbitSling3D(container) {
    const views = [
        { name: 'Orbital 3/4', alpha: -Math.PI / 2, beta: 0.78, radius: 13.5, targetY: 0, targetZ: 0 },
        { name: 'Top Map', alpha: -Math.PI / 2, beta: 0.16, radius: 13.0, targetY: 0, targetZ: 0 },
        { name: 'Star Grazing', alpha: -Math.PI / 2 + 0.55, beta: 1.15, radius: 10.6, targetY: 0, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.02, 0.04, 0.08]);
    const { B, scene, mat } = ctx;

    const mStar = mat('star', '#fde047', { emissive: '#f59e0b', pow: 100 });
    const mGlow = mat('glow', '#f59e0b', { emissive: '#b45309', pow: 30 });
    mGlow.alpha = 0.22;
    const mPlanet = mat('planet', '#14b8a6', { spec: '#99f6e4', pow: 64 });
    const mRing = mat('ring', '#99f6e4', { emissive: '#0f766e', pow: 48 });
    const mProbe = mat('probe', '#f8fafc', { emissive: '#38bdf8', pow: 90 });
    const mDot = mat('dot', '#38bdf8', { emissive: '#0ea5e9', pow: 40 });
    const mPad = mat('pad', '#cbd5e1', { pow: 60 });

    const to3D = (x, y) => [(x - 240) / 42, (180 - y) / 42];
    const star = B.MeshBuilder.CreateSphere('star', { diameter: 1.18 }, scene);
    star.material = mStar;
    const halo = B.MeshBuilder.CreateSphere('halo', { diameter: 1.95 }, scene);
    halo.material = mGlow;

    const planet = B.MeshBuilder.CreateSphere('planet', { diameter: 0.88 }, scene);
    planet.material = mPlanet;
    const ring = B.MeshBuilder.CreateTorus('ring', { diameter: 1.55, thickness: 0.08, tessellation: 36 }, scene);
    ring.rotation.x = 0.35; ring.rotation.z = -0.22; ring.material = mRing; ring.parent = planet;

    const [lx, lz] = to3D(64, 240);
    const pad = B.MeshBuilder.CreateSphere('pad', { diameter: 0.34 }, scene);
    pad.position.set(lx, 0, lz); pad.material = mPad;

    const probe = B.MeshBuilder.CreateSphere('probe', { diameter: 0.28 }, scene);
    probe.material = mProbe;

    const trailMeshes = Array.from({ length: 24 }, (_, i) => {
        const d = B.MeshBuilder.CreateSphere(`tr-${i}`, { diameter: 0.1 }, scene);
        d.material = mDot; d.setEnabled(false); return d;
    });

    // Aim guide arrow
    const aim = B.MeshBuilder.CreateCylinder('aim', { diameter: 0.06, height: 1.3 }, scene);
    aim.rotation.z = Math.PI / 2; aim.material = mDot;

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const [sx, sz] = to3D(game.star.x, game.star.y);
            star.position.set(sx, 0, sz); halo.position.set(sx, 0, sz);
            const [tx, tz] = to3D(game.target.x, game.target.y);
            planet.position.set(tx, 0, tz);
            planet.rotation.y += 0.015;
            const rad = (game.angle * Math.PI) / 180;
            aim.position.set(lx + Math.cos(rad) * 0.75, 0, lz - Math.sin(rad) * 0.75);
            aim.rotation.y = rad;
            aim.setEnabled(!game.probe);
            probe.setEnabled(!!game.probe);
            if (game.probe) {
                const [px, pz] = to3D(game.probe.x, game.probe.y);
                probe.position.set(px, 0, pz);
            }
            const step = Math.max(1, Math.floor(game.trail.length / trailMeshes.length));
            trailMeshes.forEach((m, i) => {
                const pt = game.trail[i * step];
                m.setEnabled(!!pt);
                if (pt) { const [x, z] = to3D(pt.x, pt.y); m.position.set(x, 0, z); }
            });
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
