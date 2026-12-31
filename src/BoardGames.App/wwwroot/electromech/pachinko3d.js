// Real 3D Babylon.js renderer for Pachinko (#195): Showa vertical cabinet, brass pins,
// chrome shooter arch, hinged red-enamel tulip jackpot pocket, and rolling steel bearings.
import { createEMScene } from './em3d-utils.js';

const VIEWS = [
    { name: 'Parlour View', alpha: -Math.PI / 2, beta: 1.32, radius: 9.2, targetY: 0.2, targetZ: 0.0 },
    { name: 'Angled Side', alpha: -0.95, beta: 1.24, radius: 9.6, targetY: 0.2, targetZ: 0.0 },
    { name: 'Close Tulip', alpha: -Math.PI / 2, beta: 1.40, radius: 6.2, targetY: 0.1, targetZ: 0.0 },
];

const px = (x) => ((x - 240) / 240) * 2.5;
const py = (y) => ((300 - y) / 300) * 3.1;

function makePins() {
    const pins = [];
    for (let row = 0; row < 8; row++) {
        const y = 148 + row * 46;
        const count = row % 2 === 0 ? 7 : 6;
        const startX = row % 2 === 0 ? 78 : 108;
        for (let i = 0; i < count; i++) pins.push({ x: startX + i * 54, y });
    }
    return pins;
}

export async function mountPachinko3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.10, 0.05, 0.03]);
    const { B, scene, mat, box, cyl } = ctx;

    const mCream = mat('pcream', '#e9d8b4', { spec: '#fff8e0', pow: 18 });
    const mWood = mat('pwood', '#4a2414', { spec: '#b87d44', pow: 28 });
    const mRed = mat('pred', '#c42e26', { spec: '#ffc4bd', pow: 44 });
    const mJade = mat('pjade', '#1e7660', { spec: '#b7f5e4', pow: 44 });
    const mBlue = mat('pblue', '#3b73b5', { spec: '#d2e6ff', pow: 44 });
    const mBrass = mat('pbrass', '#e2b652', { spec: '#fff7cc', pow: 96 });
    const mChrome = mat('pchrome', '#d6dde5', { spec: '#ffffff', pow: 128 });
    const mGold = mat('pgold', '#f3cb60', { spec: '#fffbe0', pow: 96, emissive: '#593d08' });

    // Cabinet frame + upright backplate
    box('back', 5.2, 6.4, 0.25, 0, 0, 0.28, mCream);
    box('frameL', 0.34, 6.6, 0.72, -2.65, 0, 0.05, mWood);
    box('frameR', 0.34, 6.6, 0.72, 2.65, 0, 0.05, mWood);
    box('frameT', 5.64, 0.36, 0.72, 0, 3.25, 0.05, mWood);
    box('frameB', 5.64, 0.42, 0.85, 0, -3.22, -0.02, mWood);

    // Rising Showa decorative rings behind center tulip
    const ring = B.MeshBuilder.CreateTorus('medallion', { diameter: 2.35, thickness: 0.08, tessellation: 40 }, scene);
    ring.rotation.x = Math.PI / 2;
    ring.position.set(0, py(318), 0.14);
    ring.material = mRed;
    const innerRing = B.MeshBuilder.CreateTorus('innerMedallion', { diameter: 1.45, thickness: 0.06, tessellation: 32 }, scene);
    innerRing.rotation.x = Math.PI / 2;
    innerRing.position.set(0, py(318), 0.14);
    innerRing.material = mJade;

    // Chrome curved upper shooter arch (Y-up: sin(0..PI) >= 0 arches cleanly overhead!)
    const archPts = [];
    for (let i = 0; i <= 24; i++) {
        const a = (i / 24) * Math.PI;
        archPts.push(new B.Vector3(Math.cos(a) * 2.22, py(250) + Math.sin(a) * 2.20, 0.05));
    }
    const arch = B.MeshBuilder.CreateTube('arch', { path: archPts, radius: 0.065, tessellation: 12 }, scene);
    arch.material = mChrome;

    // Brass pin forest
    for (const [i, p] of makePins().entries()) {
        const pin = cyl(`pin${i}`, 0.12, 0.38, px(p.x), py(p.y), 0.02, mBrass, null, 12);
        pin.rotation.x = Math.PI / 2;
    }

    // Hinged chrome/red Tulip Jackpot pocket
    const tulipBase = cyl('tulipCup', 0.48, 0.34, 0, py(318), 0.02, mRed, null, 16);
    tulipBase.rotation.x = Math.PI / 2;
    const petalL = box('petalL', 0.10, 0.56, 0.36, -0.32, py(310), -0.02, mChrome);
    const petalR = box('petalR', 0.10, 0.56, 0.36, 0.32, py(310), -0.02, mChrome);

    // Lower scoring pockets
    for (const [x, m] of [[96, mBlue], [184, mJade], [296, mJade], [384, mBlue]]) {
        box(`pkt${x}`, 0.68, 0.36, 0.36, px(x), py(540), 0.02, m);
        box(`rim${x}`, 0.72, 0.06, 0.40, px(x), py(526), 0.0, mChrome);
    }

    // Spring tension bar gauge on right rail
    box('gaugeBg', 0.18, 1.3, 0.2, px(452), py(505), 0.04, mWood);
    const gaugeFill = box('gaugeFill', 0.12, 1.0, 0.24, px(452), py(545), 0.02, mGold);

    const ballPool = Array.from({ length: 8 }, (_, i) => {
        const s = B.MeshBuilder.CreateSphere(`pb${i}`, { diameter: 0.22, segments: 16 }, scene);
        s.material = mChrome;
        s.setEnabled(false);
        return s;
    });

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const ang = game.tulipOpen ? 0.55 : 0.12;
            petalL.rotation.z = ang;
            petalL.position.x = game.tulipOpen ? -0.36 : -0.22;
            petalR.rotation.z = -ang;
            petalR.position.x = game.tulipOpen ? 0.36 : 0.22;

            const t = Math.max(0.05, game.tension);
            gaugeFill.scaling.y = t;
            gaugeFill.position.y = py(555) + t * 0.52;

            const balls = game.balls ?? [];
            for (let i = 0; i < ballPool.length; i++) {
                const m = ballPool[i];
                if (i < balls.length) {
                    m.setEnabled(true);
                    m.position.set(px(balls[i].x), py(balls[i].y), -0.02);
                } else {
                    m.setEnabled(false);
                }
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
