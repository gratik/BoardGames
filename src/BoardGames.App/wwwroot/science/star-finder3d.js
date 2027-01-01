// Lazy-loaded 3D Babylon.js renderer for Constellation (#272).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountStarFinder3D(container, onPickStar) {
    const views = [
        { name: 'Dome 3/4', alpha: -Math.PI / 2, beta: 0.85, radius: 12.2, targetY: 0, targetZ: 0 },
        { name: 'Zenith', alpha: -Math.PI / 2, beta: 0.18, radius: 11.8, targetY: 0, targetZ: 0 },
        { name: 'Horizon', alpha: -Math.PI / 2 + 0.4, beta: 1.25, radius: 11.0, targetY: 0.2, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.02, 0.04, 0.10]);
    const { B, scene, mat, cyl } = ctx;

    const mDome = mat('dome', '#061226', { pow: 18 });
    const mRim = mat('rim', '#334155', { pow: 44 });
    const mStar = mat('star', '#e2e8f0', { emissive: '#bae6fd', pow: 90 });
    const mNext = mat('next', '#fde047', { emissive: '#f59e0b', pow: 100 });
    const mDone = mat('done', '#38bdf8', { emissive: '#0284c7', pow: 95 });
    const mLine = mat('line', '#7dd3fc', { emissive: '#38bdf8', pow: 80 });

    cyl('base', 10.6, 0.35, 0, -0.35, 0, mDome, null, 40);
    B.MeshBuilder.CreateTorus('rim', { diameter: 10.6, thickness: 0.25, tessellation: 40 }, scene).material = mRim;

    const to3D = (x, y) => [(x - 240) / 48, (180 - y) / 48];
    const starMeshes = Array.from({ length: 8 }, (_, i) => {
        const s = B.MeshBuilder.CreateSphere(`st-${i}`, { diameter: 0.52 }, scene);
        s.material = mStar; s.setEnabled(false); s.metadata = { starIdx: i }; return s;
    });
    const lineMeshes = [];

    scene.onPointerDown = () => {
        const pick = scene.pick(scene.pointerX, scene.pointerY);
        if (pick?.hit && pick.pickedMesh?.metadata?.starIdx !== undefined) {
            onPickStar?.(pick.pickedMesh.metadata.starIdx);
        }
    };

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const stars = game.cur?.stars ?? [];
            starMeshes.forEach((m, i) => {
                m.setEnabled(i < stars.length);
                if (i < stars.length) {
                    const [x, z] = to3D(stars[i][0], stars[i][1]);
                    m.position.set(x, 0.35 + Math.sin(i * 1.4) * 0.18, z);
                    const done = game.over || i < game.step;
                    const next = !game.over && i === game.step;
                    m.material = done ? mDone : next ? mNext : mStar;
                    m.scaling.setAll(next ? 1.35 : 1.0);
                }
            });
            while (lineMeshes.length) lineMeshes.pop().dispose();
            const lim = game.over ? stars.length : game.step;
            if (lim > 1) {
                const pts = [];
                for (let i = 0; i < lim; i++) {
                    const [x, z] = to3D(stars[i][0], stars[i][1]);
                    pts.push(new B.Vector3(x, 0.35 + Math.sin(i * 1.4) * 0.18, z));
                }
                const l = B.MeshBuilder.CreateTube('constline', { path: pts, radius: 0.06, tessellation: 8 }, scene);
                l.material = mLine;
                lineMeshes.push(l);
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
