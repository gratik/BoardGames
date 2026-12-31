// Real 3D Babylon.js renderer for Mole Patrol (#196): TOGO green carnival deck, yellow/red T-molding,
// 3x3 moulded black rubber collars, popping hard-hat moles / golden crown moles / red decoys, and red mallet.
import { createEMScene } from './em3d-utils.js';

const VIEWS = [
    { name: 'Player Deck', alpha: -Math.PI / 2, beta: 0.92, radius: 8.6, targetY: 0.1, targetZ: 0.15 },
    { name: 'Low Arcade', alpha: -Math.PI / 2, beta: 1.18, radius: 7.4, targetY: 0.3, targetZ: 0.35 },
    { name: 'Top Grid', alpha: -Math.PI / 2, beta: 0.32, radius: 9.2, targetY: 0.0, targetZ: 0.05 },
];

const HOLES = Array.from({ length: 9 }, (_, i) => ({
    x: -1.65 + (i % 3) * 1.65,
    z: 1.55 - Math.floor(i / 3) * 1.55,
}));

export async function mountMole3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.06, 0.09, 0.05]);
    const { B, scene, mat, box, cyl } = ctx;

    const mDeck = mat('mdeck', '#3b8c42', { spec: '#a8e6aa', pow: 24 });
    const mYellow = mat('myellow', '#facc15', { spec: '#fff9c4', pow: 48 });
    const mRed = mat('mred', '#b91c1c', { spec: '#fecaca', pow: 56 });
    const mRubber = mat('mrub', '#27272a', { spec: '#52525b', pow: 18 });
    const mHole = mat('mhole', '#09090b', { spec: '#000000', pow: 4 });
    const mBrown = mat('mbrown', '#9c5a2c', { spec: '#deb38c', pow: 22 });
    const mGold = mat('mgold', '#f5b82e', { spec: '#fff7cc', pow: 96, emissive: '#5a3d06' });
    const mDecoy = mat('mdecoy', '#dc2626', { spec: '#ffc4c4', pow: 40, emissive: '#3d0808' });
    const mWood = mat('mwood', '#d97706', { spec: '#fde68a', pow: 28 });

    // Cabinet deck + T-molding trim + back marquee headboard
    box('deck', 5.2, 0.32, 5.2, 0, -0.16, 0, mDeck);
    box('trimL', 0.22, 0.44, 5.4, -2.65, 0.04, 0, mYellow);
    box('trimR', 0.22, 0.44, 5.4, 2.65, 0.04, 0, mYellow);
    box('trimF', 5.52, 0.44, 0.22, 0, 0.04, -2.65, mYellow);
    box('trimB', 5.52, 0.44, 0.22, 0, 0.04, 2.65, mYellow);
    box('marquee', 5.4, 1.0, 0.28, 0, 0.72, 2.65, mRed);
    box('marqueeTrim', 5.5, 0.14, 0.34, 0, 1.24, 2.65, mYellow);

    // 3x3 collars + popping 3D moles
    const moles = HOLES.map((p, i) => {
        const collar = B.MeshBuilder.CreateTorus(`col${i}`, { diameter: 1.05, thickness: 0.22, tessellation: 24 }, scene);
        collar.position.set(p.x, 0.08, p.z);
        collar.material = mRubber;
        cyl(`pit${i}`, 0.92, 0.04, p.x, 0.02, p.z, mHole, null, 20);

        const root = new B.TransformNode(`mroot${i}`, scene);
        root.position.set(p.x, -0.35, p.z);
        const body = cyl(`mbod${i}`, 0.72, 0.85, 0, 0.42, 0, mBrown, root, 18);
        const head = B.MeshBuilder.CreateSphere(`mhd${i}`, { diameter: 0.72, segments: 14 }, scene);
        head.position.set(0, 0.82, 0);
        head.material = mBrown;
        head.parent = root;
        const hat = B.MeshBuilder.CreateSphere(`mhat${i}`, { diameter: 0.74, segments: 14, slice: 0.5 }, scene);
        hat.position.set(0, 0.90, 0);
        hat.material = mYellow;
        hat.parent = root;
        const brim = cyl(`mbrim${i}`, 0.88, 0.06, 0, 0.88, 0, mYellow, root, 16);
        return { root, body, head, hat, brim };
    });

    // Cushioned red rubber carnival mallet
    const mallet = new B.TransformNode('mallet', scene);
    const mHead = cyl('malHead', 0.58, 0.96, 0, 0, 0, mRed, mallet, 18);
    mHead.rotation.z = Math.PI / 2;
    const mHandle = cyl('malHandle', 0.14, 1.3, 0, 0, -0.8, mWood, mallet, 12);
    mHandle.rotation.x = Math.PI / 2;
    mallet.setEnabled(false);

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            for (let i = 0; i < 9; i++) {
                const h = game.holes[i];
                const m = moles[i];
                const up = h.kind !== 'none' && !h.hit;
                m.root.position.y = up ? 0.02 : -1.25;
                m.root.setEnabled(up);
                const matUse = h.kind === 'gold' ? mGold : h.kind === 'decoy' ? mDecoy : mBrown;
                m.body.material = matUse;
                m.head.material = matUse;
                m.hat.setEnabled(h.kind !== 'decoy');
                m.brim.setEnabled(h.kind !== 'decoy');
                m.hat.material = h.kind === 'gold' ? mGold : mYellow;
                m.brim.material = h.kind === 'gold' ? mGold : mYellow;
            }
            if (game.malletFlash) {
                const p = HOLES[game.malletFlash.index];
                mallet.setEnabled(true);
                mallet.position.set(p.x, 1.15, p.z - 0.15);
                mallet.rotation.x = 0.35;
            } else {
                mallet.setEnabled(false);
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
