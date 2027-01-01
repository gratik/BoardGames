// Rotatable full-3D Babylon.js brass horizontal sundial with gnomon & sweeping shadow (#308).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountSundial3D(container) {
    const views = [
        { name: 'Garden 3/4', alpha: -Math.PI / 2 + 0.52, beta: 0.96, radius: 10.6, targetY: 0.25, targetZ: 0 },
        { name: 'Noon Top', alpha: -Math.PI / 2, beta: 0.38, radius: 10.8, targetY: 0.0, targetZ: 0 },
        { name: 'Gnomon Side', alpha: 0.1, beta: 1.24, radius: 9.8, targetY: 0.5, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.06, 0.07, 0.09]);
    const { B, scene, mat, cyl, box } = ctx;
    ctx.addGround?.(-1.2, 24);

    // Carved stone plinth & engraved brass dial plate
    const plinth = cyl('stone-plinth', 6.4, 0.72, 0, -0.58, 0, mat('slate-stone', '#6b7280'), null, 32);
    ctx.castShadow?.(plinth);
    const plate = cyl('brass-dial', 5.2, 0.16, 0, -0.14, 0, mat('brass-plate', '#d4a84b'), null, 48);
    ctx.castShadow?.(plate);
    const rim = B.MeshBuilder.CreateTorus('brass-rim', { diameter: 5.22, thickness: 0.2, tessellation: 48 }, scene);
    rim.position.y = -0.06; rim.material = mat('gold-rim', '#f0c766');

    // Hour tick marks around the northern semicircle (6 AM .. 6 PM)
    const mTick = mat('iron-tick', '#1f1810');
    for (let h = 6; h <= 18; h++) {
        const ang = ((h - 12) / 6) * (Math.PI / 2);
        const tick = box(`hr-${h}`, 0.08, 0.05, h % 3 === 0 ? 0.65 : 0.42, Math.sin(ang) * 2.05, -0.04, Math.cos(ang) * 2.05, mTick);
        tick.rotation.y = ang;
    }

    // Angled triangular brass gnomon pointing toward true north
    const gnomon = box('brass-gnomon', 0.14, 2.3, 0.62, 0, 0.65, -0.25, mat('gold-gnomon', '#e5b95b'));
    gnomon.rotation.x = -0.45;
    ctx.castShadow?.(gnomon);

    // Dynamic shadow wedge & glowing sun orb that orbit according to the game's solar hour
    const shadow = box('shadow-ray', 0.14, 0.025, 1.88, 0, -0.035, 0, mat('felt-shadow', '#1c1917'));
    shadow.setPivotPoint(new B.Vector3(0, 0, -0.94));
    const sunOrb = B.MeshBuilder.CreateSphere('sun-orb', { diameter: 0.56 }, scene);
    sunOrb.material = mat('sun-gold', '#fef08a', { emissive: '#f59e0b' });

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const hour = game?.hour ?? 12;
            const ang = ((hour - 12) / 6) * (Math.PI / 2);
            shadow.rotation.y = ang;
            shadow.position.set(Math.sin(ang) * 0.94, -0.035, Math.cos(ang) * 0.94);
            const elev = Math.max(0.2, Math.cos(((hour - 12) / 6) * (Math.PI * 0.42)));
            sunOrb.position.set(-Math.sin(ang) * 5.2, 1.4 + elev * 3.8, -Math.cos(ang) * 4.4);
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
