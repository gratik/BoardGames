// Lazy-loaded rotatable 3D Babylon.js conservatory piano keyboard for Scale Builder (#302).
import { createEMScene } from '../electromech/em3d-utils.js';

const WHITE_NOTES = [
    { name: 'C', freq: 261.63 }, { name: 'D', freq: 293.66 }, { name: 'E', freq: 329.63 },
    { name: 'F', freq: 349.23 }, { name: 'G', freq: 392.00 }, { name: 'A', freq: 440.00 },
    { name: 'B', freq: 493.88 }, { name: 'C5', freq: 523.25 },
];
const BLACK_OFFSETS = [-3.0, -2.0, 0.0, 1.0, 2.0];

export async function mountPiano3D(container, onKey) {
    const views = [
        { name: 'Pianist 3/4', alpha: -Math.PI / 2, beta: 0.92, radius: 10.6, targetY: 0.1, targetZ: 0 },
        { name: 'Top Keys', alpha: -Math.PI / 2, beta: 0.35, radius: 10.2, targetY: 0, targetZ: 0 },
        { name: 'Side Case', alpha: -Math.PI / 2 + 0.65, beta: 1.12, radius: 10.8, targetY: 0.1, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.05, 0.03, 0.02]);
    const { scene, mat, box } = ctx;

    const mWood = mat('walnut', '#3b2113', { pow: 36 });
    const mBrass = mat('brass', '#c99d42', { spec: '#fef08a', pow: 92 });
    const mIvory = mat('ivory', '#f8f3e6', { spec: '#ffffff', pow: 72 });
    const mGold = mat('gold', '#fbbf24', { emissive: '#ca8a04', pow: 90 });
    const mEbony = mat('iron', '#18181b', { spec: '#52525b', pow: 48 });

    box('case', 9.0, 0.95, 4.2, 0, -0.45, 0.3, mWood);
    box('fallboard', 9.0, 0.12, 0.18, 0, 0.12, 1.45, mBrass);

    const whiteMeshes = WHITE_NOTES.map((note, i) => {
        const x = (i - 3.5) * 1.02;
        const m = box(`wk-${note.name}`, 0.94, 0.36, 3.0, x, 0.22, -0.15, mIvory);
        m.metadata = { note };
        return { note, mesh: m };
    });
    BLACK_OFFSETS.forEach((x, i) => {
        box(`bk-${i}`, 0.56, 0.48, 1.85, x, 0.48, 0.45, mEbony);
    });

    scene.onPointerDown = () => {
        const pick = scene.pick(scene.pointerX, scene.pointerY);
        if (pick?.hit && pick.pickedMesh?.metadata?.note) onKey?.(pick.pickedMesh.metadata.note);
    };

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            whiteMeshes.forEach(({ note, mesh }) => {
                const on = game?.picked?.has(note.name);
                mesh.material = on ? mGold : mIvory;
                mesh.position.y = on ? 0.12 : 0.22;
            });
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
