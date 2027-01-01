// Rotatable full-3D Babylon.js brass mechanical solar system orrery (B-082).
import { createEMScene } from '../electromech/em3d-utils.js';

const BODIES = [
    { name: 'Mercury', r: 1.5, d: 0.24, hex: '#a8a29e', spd: 1.55 },
    { name: 'Venus', r: 2.1, d: 0.34, hex: '#fcd34d', spd: 1.1 },
    { name: 'Earth', r: 2.75, d: 0.38, hex: '#38bdf8', spd: 0.85 },
    { name: 'Mars', r: 3.35, d: 0.28, hex: '#f97316', spd: 0.62 },
    { name: 'Jupiter', r: 4.15, d: 0.62, hex: '#fbbf24', spd: 0.36 },
];

export async function mountOrrery3D(container) {
    const views = [
        { name: 'Dome 3/4', alpha: -Math.PI / 2 + 0.48, beta: 0.94, radius: 12.2, targetY: 0.2, targetZ: 0 },
        { name: 'Ecliptic Top', alpha: -Math.PI / 2, beta: 0.25, radius: 12.6, targetY: 0.0, targetZ: 0 },
        { name: 'Gear Base', alpha: 0.12, beta: 1.28, radius: 10.6, targetY: 0.1, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.02, 0.03, 0.08]);
    const { B, scene, mat, cyl } = ctx;
    ctx.addGround?.(-1.6, 26);

    const base = cyl('wood-pedestal', 3.4, 0.62, 0, -1.25, 0, mat('wood-mahogany', '#2e180c'), null, 32);
    ctx.castShadow?.(base);
    cyl('bronze-collar', 3.55, 0.14, 0, -0.92, 0, mat('slate-bronze', '#6e5225'), null, 32);
    cyl('brass-stem', 0.22, 1.3, 0, -0.25, 0, mat('brass-stem', '#b08434'), null, 16);

    const sun = B.MeshBuilder.CreateSphere('sun', { diameter: 0.98 }, scene);
    sun.position.set(0, 0.45, 0);
    sun.material = mat('gold-sun', '#f59e0b', { emissive: '#b45309' });

    const planets = BODIES.map((b, i) => {
        const track = B.MeshBuilder.CreateTorus(`trk-${b.name}`, { diameter: b.r * 2, thickness: 0.04, tessellation: 64 }, scene);
        track.position.y = 0.45;
        track.material = mat('brass-track', '#8a6d33');
        const sphere = B.MeshBuilder.CreateSphere(`pl-${b.name}`, { diameter: b.d }, scene);
        sphere.material = mat(`porcelain-${b.name}`, b.hex);
        return { ...b, sphere, phase: i * 1.18 + 0.4 };
    });

    const ring = B.MeshBuilder.CreateTorus('highlight-ring', { diameter: 0.72, thickness: 0.055, tessellation: 32 }, scene);
    ring.material = mat('gold-ring', '#fef08a', { emissive: '#fbbf24' });

    let t = 0;
    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            t += 0.016;
            const targetName = game?.current?.name;
            for (const p of planets) {
                const a = p.phase + t * p.spd;
                p.sphere.position.set(Math.cos(a) * p.r, 0.45, Math.sin(a) * p.r);
                if (p.name === targetName) {
                    ring.position.copyFrom(p.sphere.position);
                    ring.scaling.setAll(p.d * 2.2);
                }
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
