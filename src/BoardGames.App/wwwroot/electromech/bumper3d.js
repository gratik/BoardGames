// Real 3D Babylon.js WebGL renderer for Bumper Table (#191): 1960s Gottlieb EM pinball cabinet
// with tilted maple playfield, stainless side rails, domed pop bumpers, rubber-banded triangular
// slingshots, amber drop targets, cream-and-red-rubber flippers, and chrome steel pinball.

function loadBabylon() {
    if (window.BABYLON) return Promise.resolve(window.BABYLON);
    return new Promise((resolve, reject) => {
        const s = document.createElement('script');
        s.src = '/lib/babylonjs/babylon.js';
        s.async = true;
        s.onload = () => (window.BABYLON ? resolve(window.BABYLON) : reject(new Error('Babylon missing')));
        s.onerror = () => reject(new Error('Failed to load Babylon'));
        document.head.appendChild(s);
    });
}

const mapX = (x) => ((x - 240) / 200) * 2.2;
const mapZ = (y) => (300 - y) * 0.0112;

const VIEWS = [
    { name: 'Player View', alpha: -Math.PI / 2, beta: 0.78, radius: 8.8, targetY: 0.25, targetZ: -0.25 },
    { name: 'Side Tilt', alpha: -0.35, beta: 1.05, radius: 9.2, targetY: 0.2, targetZ: -0.1 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.24, radius: 9.2, targetY: 0.0, targetZ: -0.05 },
];

export async function mountBumper3D(container) {
    const B = await loadBabylon();
    const glCanvas = document.createElement('canvas');
    glCanvas.className = 'claw3d-canvas';
    glCanvas.setAttribute('aria-hidden', 'true');
    container.prepend(glCanvas);

    const engine = new B.Engine(glCanvas, true, { preserveDrawingBuffer: true, stencil: false, antialias: true });
    const scene = new B.Scene(engine);
    scene.clearColor = new B.Color4(0.06, 0.04, 0.03, 1);

    let viewIdx = 0;
    const cam = new B.ArcRotateCamera('bcam', VIEWS[0].alpha, VIEWS[0].beta, VIEWS[0].radius, new B.Vector3(0, VIEWS[0].targetY, VIEWS[0].targetZ), scene);
    cam.fov = 0.62;
    cam.minZ = 0.2;

    const hemi = new B.HemisphericLight('hemi', new B.Vector3(0, 1, 0), scene);
    hemi.intensity = 0.85;
    hemi.groundColor = new B.Color3(0.45, 0.36, 0.26);
    const key = new B.DirectionalLight('key', new B.Vector3(-0.35, -1, 0.45), scene);
    key.position = new B.Vector3(3, 10, -4);
    key.intensity = 0.76;

    const mat = (name, hex, opts = {}) => {
        const m = new B.StandardMaterial(name, scene);
        m.diffuseColor = B.Color3.FromHexString(hex);
        m.specularColor = opts.spec ? B.Color3.FromHexString(opts.spec) : new B.Color3(0.55, 0.5, 0.42);
        m.specularPower = opts.pow ?? 48;
        if (opts.emissive) m.emissiveColor = B.Color3.FromHexString(opts.emissive);
        return m;
    };

    const mPlayfield = mat('pf', '#cfc09c', { spec: '#f5ead2', pow: 24 });
    const mSteel = mat('steel', '#cbd5e1', { spec: '#ffffff', pow: 120 });
    const mRed = mat('red', '#c82920', { spec: '#ffdad2', pow: 72 });
    const mCream = mat('cream', '#faf5e6', { spec: '#ffffff', pow: 48 });
    const mGold = mat('gold', '#f0be4d', { spec: '#fff8cc', pow: 88 });
    const mGreen = mat('green', '#2b8a63', { spec: '#a7f3d0', pow: 72 });
    const mBlue = mat('blue', '#1d4ed8', { spec: '#bfdbfe', pow: 64 });
    const mBall = mat('ball', '#e2e8f0', { spec: '#ffffff', pow: 140 });
    const mLit = mat('lit', '#fde047', { emissive: '#f59e0b' });
    const mDim = mat('dim', '#9e9278', { pow: 12 });

    const table = new B.TransformNode('pinballTable', scene);
    table.rotation.x = -0.14; // Authentic 6.5° pinball table slope (far end raised toward player!)

    const box = (n, w, h, d, x, y, z, m) => {
        const mesh = B.MeshBuilder.CreateBox(n, { width: w, height: h, depth: d }, scene);
        mesh.position.set(x, y, z);
        mesh.material = m;
        mesh.parent = table;
        return mesh;
    };

    // Cream silk-screened playfield + stainless steel side rails
    box('pf', 4.9, 0.22, 6.6, 0, -0.11, 0, mPlayfield);
    box('railL', 0.26, 0.56, 6.8, -2.55, 0.16, 0, mSteel);
    box('railR', 0.26, 0.56, 6.8, 2.55, 0.16, 0, mSteel);
    box('topWall', 5.36, 0.56, 0.26, 0, 0.16, 3.32, mSteel);
    box('apronL', 1.15, 0.24, 0.85, -1.95, 0.12, -2.85, mRed);
    box('apronR', 1.15, 0.24, 0.85, 1.95, 0.12, -2.85, mRed);

    // Painted blue arch band behind pop bumpers
    const arch = B.MeshBuilder.CreateTorus('arch', { diameter: 3.1, thickness: 0.08, tessellation: 32 }, scene);
    arch.position.set(0, 0.02, 1.0);
    arch.material = mBlue;
    arch.parent = table;

    // 3 Pop Bumpers (domed plastic caps + chrome skirts)
    const bumpSpecs = [
        { x: 165, y: 175, m: mRed },
        { x: 315, y: 175, m: mGold },
        { x: 240, y: 268, m: mGreen },
    ];
    const bumpCaps = bumpSpecs.map((b, i) => {
        const skirt = B.MeshBuilder.CreateCylinder(`bsk_${i}`, { height: 0.22, diameter: 0.72, tessellation: 24 }, scene);
        skirt.position.set(mapX(b.x), 0.11, mapZ(b.y));
        skirt.material = mSteel; skirt.parent = table;
        const cap = B.MeshBuilder.CreateCylinder(`bcp_${i}`, { height: 0.20, diameterTop: 0.44, diameterBottom: 0.62, tessellation: 24 }, scene);
        cap.position.set(mapX(b.x), 0.32, mapZ(b.y));
        cap.material = b.m; cap.parent = table;
        return cap;
    });

    // 3 Amber Drop Targets along upper bank
    const targetMeshes = [148, 240, 332].map((tx, i) => box(`tgt_${i}`, 0.50, 0.38, 0.12, mapX(tx), 0.19, mapZ(92), mGold));

    // Multiplier diamond inserts (2x-5x)
    const multMeshes = [2, 3, 4, 5].map((m, i) => {
        const d = box(`mul_${m}`, 0.34, 0.04, 0.34, -0.78 + i * 0.52, 0.02, mapZ(382), mDim);
        d.rotation.y = Math.PI / 4;
        return d;
    });

    // Drain rails leading straight onto flippers
    const railL = box('drainL', 1.50, 0.24, 0.14, mapX(80), 0.12, mapZ(460), mSteel);
    railL.rotation.y = 0.62;
    const railR = box('drainR', 1.50, 0.24, 0.14, mapX(400), 0.12, mapZ(460), mSteel);
    railR.rotation.y = -0.62;

    // Cream & red-rubber twin flippers (pivot sits at outer edge; bat points inward)
    const buildFlipper = (px, py, isRight) => {
        const piv = new B.TransformNode('fpiv', scene);
        piv.position.set(mapX(px), 0.15, mapZ(py));
        piv.parent = table;
        const dir = isRight ? -1 : 1;
        const band = B.MeshBuilder.CreateBox('band', { width: 1.06, height: 0.22, depth: 0.24 }, scene);
        band.position.x = dir * 0.48;
        band.material = mRed; band.parent = piv;
        const bat = B.MeshBuilder.CreateBox('bat', { width: 0.96, height: 0.24, depth: 0.16 }, scene);
        bat.position.x = dir * 0.48;
        bat.material = mCream; bat.parent = piv;
        const cap = B.MeshBuilder.CreateCylinder('cap', { height: 0.28, diameter: 0.26 }, scene);
        cap.material = mRed; cap.parent = piv;
        return piv;
    };
    const flipL = buildFlipper(134, 512, false);
    const flipR = buildFlipper(346, 512, true);

    // Mirror chrome steel pinball
    const ballMesh = B.MeshBuilder.CreateSphere('pinball', { diameter: 0.26, segments: 20 }, scene);
    ballMesh.material = mBall;
    ballMesh.parent = table;

    function sync(game) {
        if (!game) return;
        for (let i = 0; i < 3; i++) {
            const fl = game.bumperFlash[i];
            const s = 1 + fl * 0.16;
            bumpCaps[i].scaling.set(s, s, s);
            targetMeshes[i].position.y = game.targets[i] ? 0.19 : -0.10;
        }
        for (let i = 0; i < 4; i++) multMeshes[i].material = game.mult >= i + 2 ? mLit : mDim;
        // Map 2D flipper angle (+downward in 2D) -> 3D XZ rotation around Y pointing inward toward drain
        flipL.rotation.y = game.leftAngle;
        flipR.rotation.y = -(Math.PI - game.rightAngle);
        if (game.ball) {
            ballMesh.position.set(mapX(game.ball.x), 0.14, mapZ(game.ball.y));
            ballMesh.setEnabled(true);
        } else {
            ballMesh.setEnabled(false);
        }
    }

    const onResize = () => engine.resize();
    window.addEventListener('resize', onResize);
    requestAnimationFrame(() => engine.resize());

    return {
        render(game) { sync(game); scene.render(); },
        cycleCamera() {
            viewIdx = (viewIdx + 1) % VIEWS.length;
            const v = VIEWS[viewIdx];
            cam.setTarget(new B.Vector3(0, v.targetY, v.targetZ));
            cam.alpha = v.alpha; cam.beta = v.beta; cam.radius = v.radius;
            cam.getViewMatrix(true); scene.render();
            return v.name;
        },
        get cameraName() { return VIEWS[viewIdx].name; },
        dispose() { window.removeEventListener('resize', onResize); engine.dispose(); glCanvas.remove(); },
    };
}
