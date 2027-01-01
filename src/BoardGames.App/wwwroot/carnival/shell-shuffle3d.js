// Lazy-loaded 3D Babylon.js renderer for Three Shells (#257).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountShellShuffle3D(container, onPickShell) {
    const views = [
        { name: 'Table 3/4', alpha: -Math.PI / 2, beta: 0.92, radius: 10.6, targetY: 0.4, targetZ: 0 },
        { name: 'Top Down', alpha: -Math.PI / 2, beta: 0.25, radius: 10.8, targetY: 0, targetZ: 0 },
        { name: 'Low Table', alpha: -Math.PI / 2 + 0.35, beta: 1.24, radius: 9.8, targetY: 0.5, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.11, 0.04, 0.06]);
    const { B, scene, mat, box } = ctx;

    const mFelt = mat('sfelt', '#1e4231', { pow: 14 });
    const mRim = mat('srim', '#78350f', { pow: 28 });
    const mShell = mat('shell', '#92400e', { spec: '#f59e0b', pow: 48 });
    const mPearl = mat('pearl', '#fef08a', { emissive: '#ca8a04', spec: '#ffffff', pow: 120 });

    box('table', 10.2, 0.45, 5.4, 0, -0.25, 0, mFelt);
    box('rimF', 10.6, 0.65, 0.35, 0, -0.18, -2.7, mRim);
    box('rimB', 10.6, 0.65, 0.35, 0, -0.18, 2.7, mRim);

    const xs = [-2.7, 0, 2.7];
    const pearl = B.MeshBuilder.CreateSphere('pearl', { diameter: 0.72 }, scene);
    pearl.position.set(0, 0.36, 0); pearl.material = mPearl;

    const shells = xs.map((x, i) => {
        const cup = B.MeshBuilder.CreateCylinder(`cup-${i}`, { diameterTop: 0.92, diameterBottom: 1.85, height: 1.55, tessellation: 28 }, scene);
        cup.position.set(x, 0.78, 0);
        cup.material = mShell;
        cup.metadata = { shellIdx: i };
        return cup;
    });

    scene.onPointerDown = () => {
        const pick = scene.pick(scene.pointerX, scene.pointerY);
        if (pick?.hit && pick.pickedMesh?.metadata?.shellIdx !== undefined) {
            onPickShell?.(pick.pickedMesh.metadata.shellIdx);
        }
    };

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            pearl.position.x = xs[game.pearlAt] ?? 0;
            pearl.setEnabled(game.phase === 'peek' || game.phase === 'reveal');
            shells.forEach((cup, i) => {
                const lift = (game.phase === 'peek' || game.phase === 'reveal') && (i === game.pearlAt || i === game.picked);
                const targetY = lift ? 2.15 : 0.78;
                cup.position.y += (targetY - cup.position.y) * 0.22;
            });
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
