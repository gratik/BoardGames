// Real 3D Babylon.js renderer for Bagatelle Brass (#197): heirloom oak frame, green baize bed,
// curved brass arch rail, ivory-rimmed cups, brass pins, coiled plunger, and cobalt marble.
import { createEMScene } from './em3d-utils.js';

const VIEWS = [
    { name: 'Table View', alpha: -Math.PI / 2, beta: 0.90, radius: 9.2, targetY: 0.25, targetZ: 0.2 },
    { name: 'Arch Side', alpha: -0.65, beta: 1.05, radius: 9.4, targetY: 0.3, targetZ: 0.2 },
    { name: 'Top Down', alpha: -Math.PI / 2, beta: 0.26, radius: 9.8, targetY: 0.0, targetZ: 0.1 },
];

const NAILS = [
    { x: 140, y: 185 }, { x: 240, y: 170 }, { x: 340, y: 185 },
    { x: 108, y: 255 }, { x: 192, y: 245 }, { x: 288, y: 245 }, { x: 372, y: 255 },
    { x: 148, y: 325 }, { x: 240, y: 318 }, { x: 332, y: 325 },
    { x: 112, y: 400 }, { x: 200, y: 392 }, { x: 280, y: 392 }, { x: 368, y: 400 },
    { x: 162, y: 465 }, { x: 240, y: 465 }, { x: 318, y: 465 },
];
const CUPS = [
    { x: 240, y: 138, r: 22 }, { x: 148, y: 214, r: 20 }, { x: 332, y: 214, r: 20 },
    { x: 240, y: 284, r: 22 }, { x: 148, y: 362, r: 21 }, { x: 332, y: 362, r: 21 }, { x: 240, y: 428, r: 22 },
];

const mx = (x) => ((x - 240) / 210) * 2.35;
const mz = (y) => ((320 - y) / 240) * 2.85;

export async function mountBagatelle3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.09, 0.05, 0.02]);
    const { B, scene, mat, box, cyl } = ctx;

    const mOak = mat('boak', '#6b3e1b', { spec: '#c98e4e', pow: 28 });
    const mFelt = mat('bfelt', '#1e5b3a', { spec: '#4f9c6e', pow: 10 });
    const mBrass = mat('bbrass', '#d9ad4f', { spec: '#fff7cc', pow: 96 });
    const mIvory = mat('bivory', '#f4ecd6', { spec: '#ffffff', pow: 36 });
    const mHole = mat('bhole', '#08180f', { spec: '#000000', pow: 4 });
    const mMarble = mat('bmarble', '#2563eb', { spec: '#e0f2fe', pow: 128 });

    const root = new B.TransformNode('bagTable', scene);
    root.rotation.x = -0.14;

    box('oakBed', 5.3, 0.28, 6.4, 0, -0.18, 0, mOak, root);
    box('felt', 4.7, 0.08, 5.8, 0, -0.02, 0, mFelt, root);
    box('railL', 0.34, 0.44, 6.4, -2.52, 0.14, 0, mOak, root);
    box('railR', 0.34, 0.44, 6.4, 2.52, 0.14, 0, mOak, root);
    box('railF', 5.38, 0.44, 0.34, 0, 0.14, -3.12, mOak, root);
    box('railB', 5.38, 0.44, 0.34, 0, 0.14, 3.12, mOak, root);
    box('divider', 0.10, 0.34, 3.6, mx(416), 0.15, -1.0, mBrass, root);

    // Curved brass top arch (mz increases toward far top end!)
    const archPts = [];
    for (let i = 0; i <= 20; i++) {
        const a = (i / 20) * Math.PI;
        archPts.push(new B.Vector3(Math.cos(a) * 2.24, 0.18, mz(230) + Math.sin(a) * 2.05));
    }
    const arch = B.MeshBuilder.CreateTube('barch', { path: archPts, radius: 0.09, tessellation: 12 }, scene);
    arch.material = mBrass;
    arch.parent = root;

    for (const [i, n] of NAILS.entries()) cyl(`bn${i}`, 0.14, 0.36, mx(n.x), 0.16, mz(n.y), mBrass, root, 12);
    for (const [i, c] of CUPS.entries()) {
        const rim = B.MeshBuilder.CreateTorus(`bcrim${i}`, { diameter: c.r * 0.024, thickness: 0.07, tessellation: 20 }, scene);
        rim.position.set(mx(c.x), 0.05, mz(c.y));
        rim.material = mIvory;
        rim.parent = root;
        cyl(`bcpit${i}`, c.r * 0.021, 0.04, mx(c.x), 0.02, mz(c.y), mHole, root, 16);
    }

    const plunger = cyl('bplunger', 0.24, 0.65, mx(434), 0.18, mz(555), mBrass, root, 14);
    plunger.rotation.x = Math.PI / 2;

    const marble = B.MeshBuilder.CreateSphere('bball', { diameter: 0.28, segments: 18 }, scene);
    marble.material = mMarble;
    marble.parent = root;

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const x = game.ball ? game.ball.x : 434;
            const y = game.ball ? game.ball.y : 520;
            marble.position.set(mx(x), 0.16, mz(y));
            plunger.position.z = mz(555) - (game.charging ? game.power * 0.28 : 0);
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
