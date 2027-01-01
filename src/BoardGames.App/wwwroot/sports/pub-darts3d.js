// Real 3D Babylon.js WebGL renderer for Pub Darts (#226): bristle sisal board & brass darts.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Throw Line', alpha: -Math.PI / 2, beta: 1.44, radius: 7.4, targetY: 0.0, targetZ: 0.0 },
    { name: 'Angle Board', alpha: -1.12, beta: 1.32, radius: 7.8, targetY: 0.0, targetZ: 0.0 },
    { name: 'Bull Close', alpha: -Math.PI / 2, beta: 1.48, radius: 4.8, targetY: 0.0, targetZ: 0.0 },
];

const SECTORS = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5];
const mx = (x) => ((x - 260) / 224) * 2.42;
const my = (y) => ((260 - y) / 224) * 2.42;

export async function mountDarts3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.11, 0.06, 0.03]);
    const { B, scene, mat, box, cyl } = ctx;

    const mWalnut = mat('dtWal', '#3a2010', { spec: '#b87d44', pow: 22 });
    const mBrass = mat('dtBrass', '#e5b94c', { spec: '#fff7cc', pow: 112 });
    const mFlight = mat('dtFlt', '#dc2626', { spec: '#fecaca', pow: 32 });
    const mSight = mat('dtSight', '#fde047', { emissive: '#e5b822', pow: 4 });

    box('wall', 7.2, 7.2, 0.25, 0, 0, 0.35, mWalnut);

    const tex = new B.DynamicTexture('dartTex', 1024, scene, true);
    const tc = tex.getContext();
    tc.save();
    tc.translate(512, 512);
    tc.scale(1, -1);
    tc.fillStyle = '#141414'; tc.beginPath(); tc.arc(0, 0, 504, 0, Math.PI * 2); tc.fill();
    const slice = (Math.PI * 2) / 20;
    SECTORS.forEach((num, i) => {
        const a0 = -Math.PI / 2 - slice / 2 + i * slice;
        const even = i % 2 === 0;
        tc.fillStyle = even ? '#1a1a1a' : '#efe3c6';
        tc.beginPath(); tc.moveTo(0, 0); tc.arc(0, 0, 438, a0, a0 + slice); tc.closePath(); tc.fill();
        tc.fillStyle = even ? '#b91c1c' : '#166534';
        tc.beginPath(); tc.arc(0, 0, 438, a0, a0 + slice); tc.arc(0, 0, 400, a0 + slice, a0, true); tc.closePath(); tc.fill();
        tc.beginPath(); tc.arc(0, 0, 288, a0, a0 + slice); tc.arc(0, 0, 252, a0 + slice, a0, true); tc.closePath(); tc.fill();
        const mid = a0 + slice / 2;
        tc.fillStyle = '#f8f0dc'; tc.font = 'bold 34px ui-monospace, monospace'; tc.textAlign = 'center'; tc.textBaseline = 'middle';
        tc.fillText(String(num), Math.cos(mid) * 470, Math.sin(mid) * 470);
    });
    tc.fillStyle = '#166534'; tc.beginPath(); tc.arc(0, 0, 68, 0, Math.PI * 2); tc.fill();
    tc.fillStyle = '#b91c1c'; tc.beginPath(); tc.arc(0, 0, 32, 0, Math.PI * 2); tc.fill();
    tc.restore();
    tex.update();

    const mBoard = new B.StandardMaterial('dartBoardMat', scene);
    mBoard.diffuseTexture = tex;
    mBoard.emissiveTexture = tex;
    mBoard.emissiveColor = new B.Color3(0.26, 0.25, 0.22);
    mBoard.specularColor = new B.Color3(0.10, 0.10, 0.10);

    const disc = B.MeshBuilder.CreateDisc('dartDisc', { radius: 2.42, tessellation: 48 }, scene);
    disc.position.set(0, 0, 0.10);
    disc.material = mBoard;
    const rim = B.MeshBuilder.CreateTorus('dartRim', { diameter: 4.92, thickness: 0.14, tessellation: 48 }, scene);
    rim.rotation.x = Math.PI / 2; rim.position.set(0, 0, 0.14); rim.material = mBrass;

    const sight = B.MeshBuilder.CreateTorus('dartSight', { diameter: 0.34, thickness: 0.04, tessellation: 20 }, scene);
    sight.rotation.x = Math.PI / 2;
    sight.material = mSight;

    const dartPool = Array.from({ length: 16 }, (_, i) => {
        const root = new B.TransformNode(`dart${i}`, scene);
        const barrel = cyl(`db${i}`, 0.08, 0.65, 0, 0, -0.32, mBrass, root, 10);
        barrel.rotation.x = Math.PI / 2;
        box(`df${i}`, 0.22, 0.03, 0.28, 0, 0, -0.62, mFlight, root);
        box(`df2_${i}`, 0.03, 0.22, 0.28, 0, 0, -0.62, mFlight, root);
        root.setEnabled(false);
        return root;
    });

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const sx = game.aimX + Math.sin(game.clock * 3.1) * 7;
            const sy = game.aimY + Math.cos(game.clock * 2.7) * 7;
            sight.position.set(mx(sx), my(sy), -0.02);
            const pins = game.pins ?? [];
            for (let i = 0; i < dartPool.length; i++) {
                if (i < pins.length) {
                    dartPool[i].setEnabled(true);
                    dartPool[i].position.set(mx(pins[i].x), my(pins[i].y), 0.10);
                } else {
                    dartPool[i].setEnabled(false);
                }
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
