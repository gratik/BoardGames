// Lazy-loaded 3D Babylon.js renderer for Prism Ray (#270).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountPrismRay3D(container, onFlipMirror) {
    const views = [
        { name: 'Bench 3/4', alpha: -Math.PI / 2, beta: 0.74, radius: 10.6, targetY: 0, targetZ: 0 },
        { name: 'Top Down', alpha: -Math.PI / 2, beta: 0.14, radius: 10.2, targetY: 0, targetZ: 0 },
        { name: 'Low Optics', alpha: -Math.PI / 2 + 0.45, beta: 1.18, radius: 9.8, targetY: 0.2, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.02, 0.05, 0.09]);
    const { scene, mat, box, cyl } = ctx;

    const mBase = mat('base', '#0f253d', { pow: 28 });
    const mCell = mat('cell', '#122e4a', { pow: 32 });
    const mLit = mat('lit', '#0ea5e9', { emissive: '#0284c7', pow: 64 });
    const mGlass = mat('glass', '#bae6fd', { emissive: '#38bdf8', spec: '#ffffff', pow: 120 });
    const mSrc = mat('src', '#fbbf24', { emissive: '#d97706', pow: 80 });
    const mDst = mat('dst', '#34d399', { emissive: '#059669', pow: 80 });

    box('bench', 7.4, 0.4, 7.4, 0, -0.35, 0, mBase);

    const cells = {};
    const mirrorMeshes = {};
    for (let r = 0; r < 5; r++) {
        for (let c = 0; c < 5; c++) {
            const x = (c - 2) * 1.32;
            const z = (2 - r) * 1.32;
            const tile = box(`tile-${r}-${c}`, 1.16, 0.14, 1.16, x, 0, z, mCell);
            tile.metadata = { r, c };
            cells[`${r},${c}`] = tile;
        }
    }

    const srcOrb = cyl('src', 0.65, 0.52, -2 * 1.32, 0.35, 2 * 1.32, mSrc, null, 20);
    const dstOrb = cyl('dst', 0.65, 0.52, 2 * 1.32, 0.35, -2 * 1.32, mDst, null, 20);
    srcOrb.metadata = {}; dstOrb.metadata = {};

    scene.onPointerDown = () => {
        const pick = scene.pick(scene.pointerX, scene.pointerY);
        const md = pick?.pickedMesh?.metadata;
        if (pick?.hit && md?.r !== undefined) onFlipMirror?.(md.r, md.c);
    };

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const lit = game.lit;
            for (let r = 0; r < 5; r++) {
                for (let c = 0; c < 5; c++) {
                    const k = `${r},${c}`;
                    const tile = cells[k];
                    const isSrc = r === game.src[0] && c === game.src[1];
                    const isDst = r === game.dst[0] && c === game.dst[1];
                    tile.material = isSrc ? mSrc : isDst ? mDst : lit.has(k) ? mLit : mCell;
                    if (k in game.mirrors) {
                        if (!mirrorMeshes[k]) {
                            const x = (c - 2) * 1.32, z = (2 - r) * 1.32;
                            const m = box(`mir-${k}`, 1.05, 0.72, 0.14, x, 0.44, z, mGlass);
                            m.metadata = { r, c };
                            mirrorMeshes[k] = m;
                        }
                        mirrorMeshes[k].rotation.y = game.mirrors[k] === '/' ? -Math.PI / 4 : Math.PI / 4;
                    }
                }
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
