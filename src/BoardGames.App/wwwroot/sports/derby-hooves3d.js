// Real 3D Babylon.js WebGL renderer for Derby Hooves (#229): carnival slot-track horse derby.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Grandstand', alpha: -Math.PI / 2, beta: 1.00, radius: 10.6, targetY: 0.25, targetZ: 0.0 },
    { name: 'Finish Line', alpha: -0.42, beta: 1.16, radius: 8.4, targetY: 0.3, targetZ: 0.0 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.26, radius: 9.6, targetY: 0.0, targetZ: 0.0 },
];

const mx = (x) => ((x - 260) / 210) * 2.5;

export async function mountDerby3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.06, 0.12, 0.07]);
    const { B, scene, mat, box, cyl } = ctx;

    const mTurf = mat('dbTurf', '#245d31', { spec: '#60a870', pow: 10 });
    const mSlot = mat('dbSlot', '#1f160e', { spec: '#000000', pow: 4 });
    const mOak = mat('dbOak', '#4a2a14', { spec: '#b87d44', pow: 24 });
    const mWhite = mat('dbWht', '#f8fafc', { spec: '#ffffff', pow: 32 });
    const mGold = mat('dbGold', '#facc15', { spec: '#fff7cc', pow: 96 });

    box('frame', 6.0, 0.28, 4.8, 0, -0.18, 0, mOak);
    box('turf', 5.5, 0.10, 4.3, 0, -0.02, 0, mTurf);

    const laneZ = [1.45, 0.48, -0.48, -1.45];
    laneZ.forEach((z, i) => box(`slot${i}`, 5.2, 0.04, 0.12, 0, 0.04, z, mSlot));

    // Finish line arch posts
    cyl('fpL', 0.14, 1.4, mx(458), 0.7, 2.0, mWhite, null, 12);
    cyl('fpR', 0.14, 1.4, mx(458), 0.7, -2.0, mWhite, null, 12);
    box('fpTop', 0.22, 0.22, 4.2, mx(458), 1.4, 0, mGold);

    const cols = ['#2563eb', '#dc2626', '#ca8a04', '#16a34a'];
    const racers = cols.map((hex, i) => {
        const root = new B.TransformNode(`hr${i}`, scene);
        const m = mat(`hmat${i}`, hex, { spec: '#fff', pow: 64 });
        const body = B.MeshBuilder.CreateSphere(`hb${i}`, { diameter: 0.44, segments: 12 }, scene);
        body.scaling.set(1.45, 0.72, 0.65); body.position.set(0, 0.34, 0); body.material = m; body.parent = root;
        const neck = box(`hn${i}`, 0.18, 0.38, 0.18, 0.26, 0.56, 0, m, root);
        neck.rotation.z = -0.35;
        const jockey = B.MeshBuilder.CreateSphere(`hj${i}`, { diameter: 0.24, segments: 10 }, scene);
        jockey.position.set(-0.02, 0.68, 0); jockey.material = i === 0 ? mGold : mWhite; jockey.parent = root;
        return root;
    });

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            (game.horses ?? []).forEach((hr, i) => {
                const bob = game.over ? 0 : Math.abs(Math.sin((game.elapsed ?? 0) * 10 + i)) * 0.08;
                racers[i].position.set(mx(hr.x), 0.04 + bob, laneZ[i]);
            });
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
