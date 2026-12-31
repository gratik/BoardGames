// Real 3D Babylon.js WebGL renderer for Crokinole (#210): circular waxed-maple deck,
// recessed dark octagonal ditch, 8 gleaming brass pegs, recessed 20-hole, and beveled discs.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Player View', alpha: -Math.PI / 2, beta: 0.78, radius: 9.2, targetY: 0.0, targetZ: 0.1 },
    { name: 'Low Flick', alpha: -Math.PI / 2, beta: 1.12, radius: 7.4, targetY: 0.2, targetZ: 0.4 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.20, radius: 9.8, targetY: 0.0, targetZ: 0.0 },
];

const mapX = (x) => ((x - 260) / 212) * 2.55;
const mapZ = (y) => ((260 - y) / 212) * 2.55;

export async function mountCrokinole3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.10, 0.05, 0.02]);
    const { B, scene, mat, cyl } = ctx;

    const mWalnut = mat('ckWalnut', '#3b200e', { spec: '#b87d44', pow: 28 });
    const mDitch = mat('ckDitch', '#160b05', { spec: '#000000', pow: 4 });
    const mBrass = mat('ckBrass', '#e0b354', { spec: '#fff7cc', pow: 96 });
    const mHole = mat('ckHole', '#090402', { spec: '#000000', pow: 4 });
    const mRed = mat('ckRed', '#b42318', { spec: '#ffc4bd', pow: 64 });
    const mCream = mat('ckCream', '#f4ebd4', { spec: '#ffffff', pow: 64 });

    // DynamicTexture painted waxed maple board with crisp scoring rings
    const tex = new B.DynamicTexture('ckBoardTex', 1024, scene, true);
    const tc = tex.getContext();
    const g = tc.createRadialGradient(460, 460, 40, 512, 512, 500);
    g.addColorStop(0, '#f0d9ad'); g.addColorStop(0.65, '#cfa66c'); g.addColorStop(1, '#a67a42');
    tc.fillStyle = g; tc.fillRect(0, 0, 1024, 1024);
    tc.strokeStyle = '#3b210e'; tc.lineWidth = 8;
    for (const [r, lbl] of [[470, '5'], [320, '10'], [165, '15']]) {
        tc.beginPath(); tc.arc(512, 512, r, 0, Math.PI * 2); tc.stroke();
        tc.fillStyle = 'rgba(59,33,14,0.68)'; tc.font = 'bold 34px Georgia, serif'; tc.textAlign = 'center';
        tc.fillText(lbl, 512, 512 - r + 42);
    }
    tex.update();
    const mMaple = new B.StandardMaterial('ckMaple', scene);
    mMaple.diffuseTexture = tex;
    mMaple.specularColor = new B.Color3(0.45, 0.36, 0.22);
    mMaple.specularPower = 48;

    cyl('outerRim', 6.2, 0.42, 0, -0.24, 0, mWalnut, null, 8);
    cyl('ditchBed', 5.75, 0.32, 0, -0.22, 0, mDitch, null, 32);
    cyl('deck', 5.1, 0.24, 0, -0.08, 0, mMaple, null, 48);
    cyl('centerHole', 0.38, 0.06, 0, 0.03, 0, mHole, null, 20);
    const holeRim = B.MeshBuilder.CreateTorus('holeRim', { diameter: 0.40, thickness: 0.04, tessellation: 24 }, scene);
    holeRim.position.set(0, 0.05, 0); holeRim.material = mBrass;

    for (let i = 0; i < 8; i++) {
        const a = (i / 8) * Math.PI * 2;
        cyl(`peg${i}`, 0.13, 0.28, Math.cos(a) * 0.82, 0.18, Math.sin(a) * 0.82, mBrass, null, 12);
    }

    const pool = Array.from({ length: 16 }, (_, i) => {
        const d = cyl(`ckd${i}`, 0.32, 0.11, 0, 0.10, 0, mRed, null, 20);
        d.setEnabled(false);
        return d;
    });

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const discs = game.discs ?? [];
            for (let i = 0; i < pool.length; i++) {
                const m = pool[i];
                if (i < discs.length) {
                    m.setEnabled(true);
                    m.material = discs[i].p === 1 ? mRed : mCream;
                    m.position.set(mapX(discs[i].x), 0.10, mapZ(discs[i].y));
                } else {
                    m.setEnabled(false);
                }
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
