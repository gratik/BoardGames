// Lazy-loaded 3D Babylon.js renderer for Stack Tower (#278).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountStackTower3D(container) {
    const views = [
        { name: 'Tower 3/4', alpha: -Math.PI / 2 + 0.42, beta: 1.15, radius: 13.8, targetY: 2.0, targetZ: 0 },
        { name: 'Front Align', alpha: -Math.PI / 2, beta: 1.42, radius: 13.0, targetY: 2.0, targetZ: 0 },
        { name: 'Top Drop', alpha: -Math.PI / 2, beta: 0.35, radius: 13.2, targetY: 2.4, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.06, 0.04, 0.08]);
    const { scene, mat, box } = ctx;

    const mFloor = mat('sfloor', '#1e1628', { pow: 28 });
    const mCur = mat('scur', '#38bdf8', { spec: '#ffffff', pow: 64 });
    const pal = ['#f59e0b', '#ec4899', '#22c55e', '#8b5cf6', '#38bdf8', '#f97316'].map((h, i) =>
        mat(`sb-${i}`, h, { spec: '#ffffff', pow: 48 }));

    box('floor', 9.8, 0.3, 4.2, 0, -0.25, 0, mFloor);
    const meshes = [];
    const curMesh = box('curSlab', 3.0, 0.42, 1.8, 0, 0.5, 0, mCur);

    const to3D = (x, w) => [(x + w / 2 - 240) / 48, w / 48];
    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const bh = 0.46;
            const offset = Math.max(0, (game.blocks.length - 8) * bh);
            while (meshes.length < game.blocks.length) {
                const i = meshes.length;
                const b = game.blocks[i];
                const [bx, bw] = to3D(b.x, b.w);
                const m = box(`slab-${i}`, bw, bh - 0.04, 1.8, bx, 0.22 + i * bh - offset, 0, pal[i % pal.length]);
                meshes.push(m);
            }
            while (meshes.length > game.blocks.length) meshes.pop().dispose();
            game.blocks.forEach((b, i) => {
                meshes[i].position.y = 0.22 + i * bh - offset;
            });
            curMesh.setEnabled(!game.over);
            if (!game.over) {
                const [cx, cw] = to3D(game.cur.x, game.cur.w);
                curMesh.scaling.x = cw / 3.0;
                curMesh.position.set(cx, 0.22 + game.blocks.length * bh - offset, 0);
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
