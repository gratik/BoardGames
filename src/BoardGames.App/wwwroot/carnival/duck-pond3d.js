// Lazy-loaded 3D Babylon.js renderer for Lucky Duck Pond (#254).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountDuckPond3D(container, onPickDuck) {
    const views = [
        { name: 'Booth 3/4', alpha: -Math.PI / 2, beta: 0.72, radius: 13.5, targetY: 0.2, targetZ: 0 },
        { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.22, radius: 13.0, targetY: 0, targetZ: 0 },
        { name: 'Rim Low', alpha: -Math.PI / 2 + 0.45, beta: 1.05, radius: 11.2, targetY: 0.2, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.11, 0.04, 0.06]);
    const { B, scene, mat, cyl } = ctx;

    const mWood = mat('wood', '#8c4414', { pow: 28 });
    const mWater = mat('water', '#0284c7', { spec: '#bae6fd', pow: 96 });
    const mIsland = mat('island', '#fef3c7', { pow: 24 });
    const mPost = mat('post', '#dc2626', { pow: 40 });
    const mYellow = mat('duck', '#facc15', { spec: '#fef08a', pow: 64 });
    const mGold = mat('gold', '#fde047', { emissive: '#ca8a04', pow: 96 });
    const mBeak = mat('beak', '#ea580c', { pow: 42 });
    const mEye = mat('eye', '#0f172a', { pow: 80 });
    const mPicked = mat('picked', '#334155', { pow: 16 });

    // Wooden carnival trough + water + central fountain island
    const outer = cyl('tub', 10.6, 1.35, 0, -0.35, 0, mWood, null, 40);
    outer.scaling.set(1.1, 1, 0.78);
    const water = cyl('water', 9.7, 0.2, 0, 0.26, 0, mWater, null, 40);
    water.scaling.set(1.1, 1, 0.78);
    const island = cyl('island', 4.1, 0.55, 0, 0.35, 0, mIsland, null, 32);
    island.scaling.set(1.08, 1, 0.74);
    cyl('fountain-col', 0.45, 1.5, 0, 1.0, 0, mPost, null, 18);
    const cap = B.MeshBuilder.CreateSphere('fcap', { diameter: 0.72 }, scene);
    cap.position.set(0, 1.85, 0); cap.material = mGold;

    const ducks = Array.from({ length: 8 }, (_, i) => {
        const root = new B.TransformNode(`duck-${i}`, scene);
        const body = B.MeshBuilder.CreateSphere(`db-${i}`, { diameterX: 1.05, diameterY: 0.62, diameterZ: 0.78 }, scene);
        body.position.set(0, 0.24, 0); body.material = mYellow; body.parent = root;
        const head = B.MeshBuilder.CreateSphere(`dh-${i}`, { diameter: 0.56 }, scene);
        head.position.set(0.36, 0.58, 0); head.material = mYellow; head.parent = root;
        const beak = B.MeshBuilder.CreateCylinder(`dk-${i}`, { diameterTop: 0.02, diameterBottom: 0.24, height: 0.32, tessellation: 12 }, scene);
        beak.rotation.z = -Math.PI / 2; beak.position.set(0.66, 0.54, 0); beak.material = mBeak; beak.parent = root;
        const eyeL = B.MeshBuilder.CreateSphere(`el-${i}`, { diameter: 0.08 }, scene);
        eyeL.position.set(0.56, 0.66, 0.14); eyeL.material = mEye; eyeL.parent = root;
        const eyeR = eyeL.clone(`er-${i}`); eyeR.position.z = -0.14; eyeR.parent = root;
        [body, head, beak].forEach((m) => { m.metadata = { duckIdx: i }; });
        return { root, body, head };
    });

    scene.onPointerDown = () => {
        const pick = scene.pick(scene.pointerX, scene.pointerY);
        if (pick?.hit && pick.pickedMesh?.metadata?.duckIdx !== undefined) {
            onPickDuck?.(pick.pickedMesh.metadata.duckIdx);
        }
    };

    const t0 = performance.now();
    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const elapsed = (performance.now() - t0) / 1000;
            game.ducks.forEach((d, i) => {
                const dm = ducks[i];
                if (!dm) return;
                const x = Math.cos(d.angle) * 3.75;
                const z = Math.sin(d.angle) * 2.55;
                const bob = Math.sin(elapsed * 3.5 + i) * 0.05;
                dm.root.position.set(x, 0.28 + bob + (d.picked ? 0.45 : 0), z);
                dm.root.rotation.y = -d.angle - Math.PI / 2;
                dm.root.rotation.x = d.picked ? Math.PI : 0;
                const useMat = d.picked ? (d.prize >= 250 ? mGold : mPicked) : mYellow;
                dm.body.material = useMat;
                dm.head.material = useMat;
            });
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
