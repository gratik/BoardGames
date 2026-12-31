// Real 3D Babylon.js WebGL renderer for Skee-Roll (#190): boardwalk maple lane alley,
// speckled cork jump hump, angled crimson/cream target hood with recessed 3D pockets,
// steel protective wire cage bars, right-side ball return chute, and rolling resin balls.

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

const mapX = (x) => ((x - 240) / 170) * 1.95;
const mapZ = (y) => (420 - y) * 0.015;

const CUPS_3D = [
    { x: 108, y: 112, r: 0.34, col: '#f5cb5c' },
    { x: 372, y: 112, r: 0.34, col: '#f5cb5c' },
    { x: 240, y: 138, r: 0.36, col: '#d84b36' },
    { x: 240, y: 196, r: 0.36, col: '#e59f34' },
    { x: 240, y: 256, r: 0.38, col: '#2b8a63' },
    { x: 240, y: 316, r: 0.39, col: '#3b73b5' },
];

const VIEWS = [
    { name: 'Alley View', alpha: -Math.PI / 2, beta: 1.08, radius: 9.2, targetY: 0.75, targetZ: 1.2 },
    { name: 'Side Ramp', alpha: -0.35, beta: 1.18, radius: 9.6, targetY: 0.9, targetZ: 1.1 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.30, radius: 10.6, targetY: 0.0, targetZ: 1.3 },
];

export async function mountSkee3D(container) {
    const B = await loadBabylon();
    const glCanvas = document.createElement('canvas');
    glCanvas.className = 'claw3d-canvas';
    glCanvas.setAttribute('aria-hidden', 'true');
    container.prepend(glCanvas);

    const engine = new B.Engine(glCanvas, true, { preserveDrawingBuffer: true, stencil: false, antialias: true });
    const scene = new B.Scene(engine);
    scene.clearColor = new B.Color4(0.08, 0.04, 0.02, 1);

    let viewIdx = 0;
    const cam = new B.ArcRotateCamera('scam', VIEWS[0].alpha, VIEWS[0].beta, VIEWS[0].radius, new B.Vector3(0, VIEWS[0].targetY, VIEWS[0].targetZ), scene);
    cam.fov = 0.62;
    cam.minZ = 0.2;

    const hemi = new B.HemisphericLight('hemi', new B.Vector3(0, 1, 0), scene);
    hemi.intensity = 0.88;
    hemi.groundColor = new B.Color3(0.45, 0.28, 0.16);
    const key = new B.DirectionalLight('key', new B.Vector3(-0.3, -1, 0.4), scene);
    key.position = new B.Vector3(3, 9, -5);
    key.intensity = 0.72;

    const mat = (name, hex, opts = {}) => {
        const m = new B.StandardMaterial(name, scene);
        m.diffuseColor = B.Color3.FromHexString(hex);
        m.specularColor = opts.spec ? B.Color3.FromHexString(opts.spec) : new B.Color3(0.35, 0.3, 0.22);
        m.specularPower = opts.pow ?? 36;
        if (opts.emissive) m.emissiveColor = B.Color3.FromHexString(opts.emissive);
        return m;
    };

    const mMaple = mat('maple', '#8c5a2b', { spec: '#f3d280', pow: 36 });
    const mOak = mat('oak', '#4a2510', { spec: '#b87d44', pow: 22 });
    const mCork = mat('cork', '#6e4926', { spec: '#3a2410', pow: 6 });
    const mCrimson = mat('crimson', '#8f221b', { spec: '#ffcec7', pow: 36 });
    const mCream = mat('cream', '#f2e8cf', { spec: '#ffffff', pow: 20 });
    const mHole = mat('hole', '#0d0704', { spec: '#000000', pow: 4 });
    const mSteel = mat('steel', '#cbd5e1', { spec: '#ffffff', pow: 96 });
    const mBall = mat('resin', '#4a2614', { spec: '#ffd7b3', pow: 96 });
    const mBrass = mat('brass', '#d9ad4f', { spec: '#fff7cc', pow: 96 });

    const box = (n, w, h, d, x, y, z, m) => {
        const mesh = B.MeshBuilder.CreateBox(n, { width: w, height: h, depth: d }, scene);
        mesh.position.set(x, y, z);
        mesh.material = m;
        return mesh;
    };

    // Long varnished maple lane + oak side cheeks + steel guard rails
    box('lane', 4.1, 0.20, 3.6, 0, -0.10, -0.70, mMaple);
    box('railL', 0.34, 0.52, 7.6, -2.22, 0.16, 1.30, mOak);
    box('railR', 0.34, 0.52, 7.6, 2.22, 0.16, 1.30, mOak);
    box('capL', 0.10, 0.10, 7.6, -2.06, 0.44, 1.30, mSteel);
    box('capR', 0.10, 0.10, 7.6, 2.06, 0.44, 1.30, mSteel);

    // Cork ski-jump ramp ("hump") leading up to the target board
    const ramp = box('corkRamp', 4.1, 0.24, 1.15, 0, 0.14, 1.18, mCork);
    ramp.rotation.x = -0.34;

    // Angled boardwalk crimson & cream target board (tilted toward the player!)
    const targetNode = new B.TransformNode('targetBoard', scene);
    targetNode.position.set(0, 1.35, 2.55);
    targetNode.rotation.x = -0.82;
    const hoodBack = box('hoodBack', 4.2, 0.24, 4.3, 0, 0, 0.4, mCrimson);
    hoodBack.parent = targetNode;
    const hoodFace = box('hoodFace', 3.7, 0.08, 3.85, 0, 0.15, 0.4, mCream);
    hoodFace.parent = targetNode;

    // Concentric red raised scoring rings + recessed 3D target pockets
    for (const rad of [1.45, 1.05, 0.66]) {
        const ring = B.MeshBuilder.CreateTorus('ring', { diameter: rad * 2, thickness: 0.07, tessellation: 32 }, scene);
        ring.position.set(0, 0.20, 0.38);
        ring.material = mCrimson;
        ring.parent = targetNode;
    }
    const cupMeshes = [];
    for (const c of CUPS_3D) {
        const cx = mapX(c.x);
        const cz = (240 - c.y) * 0.0155 + 0.35;
        const rim = B.MeshBuilder.CreateTorus('cupRim', { diameter: c.r * 2, thickness: 0.09, tessellation: 24 }, scene);
        rim.position.set(cx, 0.22, cz);
        rim.material = mat(`cr_${c.x}_${c.y}`, c.col, { spec: '#fff5cf', pow: 72 });
        rim.parent = targetNode;
        const well = B.MeshBuilder.CreateCylinder('cupWell', { height: 0.08, diameter: c.r * 1.9, tessellation: 24 }, scene);
        well.position.set(cx, 0.19, cz);
        well.material = mHole;
        well.parent = targetNode;
        cupMeshes.push(rim);
    }

    // Protective wire-mesh safety cage bars across the front of the target hood
    for (let gx = -1.7; gx <= 1.7; gx += 0.56) {
        const bar = B.MeshBuilder.CreateCylinder('cage', { height: 4.1, diameter: 0.032 }, scene);
        bar.rotation.x = Math.PI / 2;
        bar.position.set(gx, 0.78, 0.4);
        bar.material = mSteel;
        bar.parent = targetNode;
    }

    // Ball waiting / rolling in 3D space!
    const ballMesh = B.MeshBuilder.CreateSphere('skeeBall', { diameter: 0.46, segments: 18 }, scene);
    ballMesh.material = mBall;

    // Power aiming laser/guide strip on lane
    const guide = box('guide', 0.10, 0.03, 2.4, 0, 0.03, -0.7, mBrass);

    // Waiting reserve balls tucked along the right-side gravity return chute
    const reserve = [];
    for (let i = 0; i < 6; i++) {
        const rb = B.MeshBuilder.CreateSphere(`res_${i}`, { diameter: 0.32 }, scene);
        rb.position.set(2.22, 0.56, -2.0 + i * 0.42);
        rb.material = mBall;
        reserve.push(rb);
    }

    function sync(game) {
        if (!game) return;
        for (let i = 0; i < reserve.length; i++) reserve[i].setEnabled(i < Math.max(0, game.ballsLeft - 1));
        if (game.ball) {
            const b = game.ball;
            const z = mapZ(b.y);
            const yArc = b.y < 365 ? 0.35 + Math.sin(Math.min(1, (365 - b.y) / 260) * Math.PI) * 1.15 : 0.23;
            ballMesh.position.set(mapX(b.x), yArc, z);
            ballMesh.rotation.x -= 0.28;
            ballMesh.setEnabled(true);
            guide.setEnabled(false);
        } else if (!game.over) {
            ballMesh.position.set(mapX(game.aimX), 0.23, mapZ(536));
            ballMesh.setEnabled(true);
            guide.position.x = mapX(game.aimX);
            guide.setEnabled(true);
        } else {
            ballMesh.setEnabled(false);
            guide.setEnabled(false);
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
