// Real 3D Babylon.js renderer for Gallery Shot (#199): 1950s boardwalk shooting gallery with
// striped awning, rolling green hills, riveted conveyor rails, mallard ducks, bullseyes, brass bell & cedar counter.
import { createEMScene } from './em3d-utils.js';

const VIEWS = [
    { name: 'Booth View', alpha: -Math.PI / 2, beta: 1.40, radius: 9.0, targetY: 0.4, targetZ: 0.0 },
    { name: 'Side Rail', alpha: -1.12, beta: 1.28, radius: 9.6, targetY: 0.5, targetZ: 0.0 },
    { name: 'Sniper Zoom', alpha: -Math.PI / 2, beta: 1.46, radius: 6.4, targetY: 0.65, targetZ: 0.2 },
];

const gx = (x) => ((x - 240) / 220) * 3.1;
const gy = (y) => ((320 - y) / 260) * 2.5;

export async function mountGallery3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.18, 0.28, 0.40]);
    const { B, scene, mat, box, cyl } = ctx;

    const mSky = mat('gsky', '#7fb0d6', { emissive: '#22384c', pow: 4 });
    const mHill = mat('ghill', '#4e7c44', { spec: '#6c9c60', pow: 8 });
    const mRed = mat('gred', '#b42318', { spec: '#fecaca', pow: 24 });
    const mCream = mat('gcream', '#f8f0dc', { spec: '#ffffff', pow: 18 });
    const mSteel = mat('gsteel', '#475569', { spec: '#cbd5e1', pow: 64 });
    const mCedar = mat('gcedar', '#7c4c26', { spec: '#deb38c', pow: 22 });
    const mBrass = mat('gbrass', '#c89b44', { spec: '#ffe99c', pow: 72 });
    const mDuck = mat('gduck', '#facc15', { spec: '#fef9c3', pow: 48 });
    const mMallard = mat('gmallard', '#166534', { spec: '#86efac', pow: 40 });
    const mBull = mat('gbull', '#dc2626', { spec: '#fecaca', pow: 44 });
    const mSight = mat('gsight', '#fde047', { emissive: '#d4a10f', pow: 4 });

    // Back sky panel + rolling hills + striped red/cream awning valance
    box('sky', 8.0, 5.4, 0.2, 0, 1.0, 1.6, mSky);
    box('hill1', 8.0, 2.2, 0.26, 0, -0.5, 1.35, mHill);
    for (let i = -4; i <= 4; i++) {
        box(`awn${i}`, 0.78, 0.65, 0.5, i * 0.78, 2.85, 0.4, Math.abs(i) % 2 === 0 ? mRed : mCream);
    }

    // Conveyor target tracks + cedar foreground counter
    box('trackDuck', 7.4, 0.22, 0.28, 0, gy(266), 0.42, mSteel);
    box('trackBull', 7.4, 0.22, 0.28, 0, gy(400), 0.16, mSteel);
    box('bellBar', 7.2, 0.14, 0.16, 0, gy(96), 0.5, mRed);
    box('counter', 7.6, 0.85, 1.6, 0, -2.05, -0.65, mCedar);
    box('counterTrim', 7.6, 0.12, 1.64, 0, -1.62, -0.65, mBrass);

    // Build 3D targets matching game.targets indices
    const meshes = [];
    for (let i = 0; i < 7; i++) {
        const root = new B.TransformNode(`gtgt${i}`, scene);
        if (i === 0) {
            const bell = cyl('gbell', 0.66, 0.72, 0, 0, 0, mBrass, root, 18);
            bell.scaling.y = 0.85;
            cyl('gbhat', 0.14, 0.38, 0, 0.42, 0, mSteel, root, 10);
        } else if (i <= 3) {
            const body = B.MeshBuilder.CreateSphere(`gd${i}`, { diameter: 0.64, segments: 12 }, scene);
            body.scaling.set(1.2, 0.72, 0.35);
            body.material = mDuck;
            body.parent = root;
            const head = B.MeshBuilder.CreateSphere(`gdh${i}`, { diameter: 0.34, segments: 10 }, scene);
            head.position.set(0.36, 0.24, 0);
            head.material = mMallard;
            head.parent = root;
            const beak = box(`gdb${i}`, 0.22, 0.09, 0.12, 0.56, 0.22, 0, mat(`gbk${i}`, '#f97316', { pow: 20 }), root);
            void beak;
        } else {
            const outer = cyl(`gbo${i}`, 0.72, 0.12, 0, 0, 0, mCream, root, 20);
            outer.rotation.x = Math.PI / 2;
            const mid = cyl(`gbm${i}`, 0.48, 0.15, 0, 0, -0.02, mBull, root, 18);
            mid.rotation.x = Math.PI / 2;
            const ctr = cyl(`gbc${i}`, 0.24, 0.18, 0, 0, -0.04, mBrass, root, 14);
            ctr.rotation.x = Math.PI / 2;
        }
        meshes.push(root);
    }

    // Iron bead crosshair sight ring
    const sight = B.MeshBuilder.CreateTorus('gsightRing', { diameter: 0.46, thickness: 0.05, tessellation: 20 }, scene);
    sight.rotation.x = Math.PI / 2;
    sight.material = mSight;

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            game.targets.forEach((t, i) => {
                const m = meshes[i];
                if (!m) return;
                m.position.set(gx(t.x), gy(t.y), i === 0 ? 0.5 : i <= 3 ? 0.3 : 0.0);
                m.rotation.x = t.up ? 0 : Math.PI / 2.2;
            });
            sight.position.set(gx(game.aimX), gy(game.aimY), -0.45);
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
