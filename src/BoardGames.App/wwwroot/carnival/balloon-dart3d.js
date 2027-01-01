// Lazy-loaded 3D Babylon.js renderer for Balloon Wall (#255).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountBalloonDart3D(container, onHitBalloon) {
    const views = [
        { name: 'Midway Front', alpha: -Math.PI / 2, beta: 1.48, radius: 13.8, targetY: 1.1, targetZ: 0 },
        { name: 'Angle 3/4', alpha: -Math.PI / 2 + 0.42, beta: 1.25, radius: 14.2, targetY: 1.0, targetZ: 0 },
        { name: 'Low Shooter', alpha: -Math.PI / 2, beta: 1.62, radius: 11.4, targetY: 1.2, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.12, 0.04, 0.06]);
    const { B, scene, mat, box, cyl } = ctx;

    const mWood = mat('bwood', '#4a2117', { pow: 18 });
    const mTrim = mat('btrim', '#dc2626', { pow: 36 });
    const mGold = mat('bgold', '#fde047', { emissive: '#b45309', pow: 90 });
    const mCounter = mat('bcnt', '#fef3c7', { pow: 24 });
    const mStr = mat('bstr', '#e5e7eb', { pow: 12 });

    // Striped pegboard wall + counter ledge
    box('wall', 10.6, 6.4, 0.4, 0, 1.3, 0.6, mWood);
    for (let i = -4; i <= 4; i += 2) box(`stripe-${i}`, 0.85, 6.4, 0.44, i, 1.3, 0.6, mTrim);
    box('counter', 11.4, 0.4, 2.2, 0, -2.0, -0.4, mCounter);

    const palette = ['#ef4444', '#f59e0b', '#22c55e', '#38bdf8', '#ec4899'].map((hex, i) =>
        mat(`bal-${i}`, hex, { spec: '#ffffff', pow: 85 }));

    const meshes = Array.from({ length: 18 }, (_, idx) => {
        const r = Math.floor(idx / 6);
        const c = idx % 6;
        const bx = -3.75 + c * 1.5;
        const by = 2.95 - r * 1.55;
        const grp = new B.TransformNode(`balgrp-${idx}`, scene);
        grp.position.set(bx, by, 0.05);
        const sp = B.MeshBuilder.CreateSphere(`bal-${idx}`, { diameterX: 0.96, diameterY: 1.12, diameterZ: 0.96 }, scene);
        sp.material = palette[idx % palette.length];
        sp.parent = grp;
        sp.metadata = { balloonIdx: idx };
        const knot = cyl(`kn-${idx}`, 0.14, 0.16, 0, -0.60, 0, palette[idx % palette.length], grp, 10);
        const str = cyl(`st-${idx}`, 0.03, 0.65, 0, -0.96, 0, mStr, grp, 6);
        return { grp, sp, knot, str, bx, by };
    });

    scene.onPointerDown = () => {
        const pick = scene.pick(scene.pointerX, scene.pointerY);
        if (pick?.hit && pick.pickedMesh?.metadata?.balloonIdx !== undefined) {
            onHitBalloon?.(pick.pickedMesh.metadata.balloonIdx);
        }
    };

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            game.balloons.forEach((b, i) => {
                const m = meshes[i];
                if (!m) return;
                m.grp.setEnabled(!b.popped);
                if (b.popped) return;
                const sway = Math.sin(game.t * 2 + b.y) * (game.sway > 0 ? 0.35 : 0);
                m.grp.position.set(m.bx + sway, m.by, 0.05);
                if (b.gold) m.sp.material = mGold;
            });
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
