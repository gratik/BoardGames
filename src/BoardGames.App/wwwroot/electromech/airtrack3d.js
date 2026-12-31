// Real 3D Babylon.js WebGL renderer for Air Track (#192): 1972 Brunswick air-hockey table
// with glacier-white acrylic surface, anodized aluminum side rails, black corner bumper caps,
// recessed red-framed goal slots, ridged green/red arcade mallets, and glossy crimson puck.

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
    { name: 'Player View', alpha: -Math.PI / 2, beta: 0.72, radius: 9.8, targetY: 0.0, targetZ: -0.05 },
    { name: 'Broadcast', alpha: -0.45, beta: 0.92, radius: 9.8, targetY: 0.0, targetZ: 0.0 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.22, radius: 9.6, targetY: 0.0, targetZ: 0.0 },
];

export async function mountAirTrack3D(container) {
    const B = await loadBabylon();
    const glCanvas = document.createElement('canvas');
    glCanvas.className = 'claw3d-canvas';
    glCanvas.setAttribute('aria-hidden', 'true');
    container.prepend(glCanvas);

    const engine = new B.Engine(glCanvas, true, { preserveDrawingBuffer: true, stencil: false, antialias: true });
    const scene = new B.Scene(engine);
    scene.clearColor = new B.Color4(0.05, 0.08, 0.14, 1);

    let viewIdx = 0;
    const cam = new B.ArcRotateCamera('acam', VIEWS[0].alpha, VIEWS[0].beta, VIEWS[0].radius, new B.Vector3(0, VIEWS[0].targetY, VIEWS[0].targetZ), scene);
    cam.fov = 0.62;
    cam.minZ = 0.2;

    const hemi = new B.HemisphericLight('hemi', new B.Vector3(0, 1, 0), scene);
    hemi.intensity = 0.92;
    const key = new B.DirectionalLight('key', new B.Vector3(-0.3, -1, 0.35), scene);
    key.position = new B.Vector3(3, 9, -4);
    key.intensity = 0.95;

    const mat = (name, hex, opts = {}) => {
        const m = new B.StandardMaterial(name, scene);
        m.diffuseColor = B.Color3.FromHexString(hex);
        m.specularColor = opts.spec ? B.Color3.FromHexString(opts.spec) : new B.Color3(0.45, 0.48, 0.55);
        m.specularPower = opts.pow ?? 48;
        if (opts.emissive) m.emissiveColor = B.Color3.FromHexString(opts.emissive);
        return m;
    };

    const mIce = mat('ice', '#eef6ff', { spec: '#ffffff', pow: 96 });
    const mAlum = mat('alum', '#94a3b8', { spec: '#ffffff', pow: 120 });
    const mBlack = mat('blk', '#111827', { spec: '#374151', pow: 36 });
    const mRed = mat('red', '#dc2626', { spec: '#fecaca', pow: 88 });
    const mBlue = mat('blue', '#1d4ed8', { spec: '#bfdbfe', pow: 48 });
    const mGreen = mat('green', '#16a34a', { spec: '#bbf7d0', pow: 88 });
    const mWhite = mat('white', '#f8fafc', { spec: '#ffffff', pow: 64 });

    const box = (n, w, h, d, x, y, z, m) => {
        const mesh = B.MeshBuilder.CreateBox(n, { width: w, height: h, depth: d }, scene);
        mesh.position.set(x, y, z);
        mesh.material = m;
        return mesh;
    };

    // White acrylic air-hockey table surface + painted lines
    box('deck', 4.9, 0.24, 6.5, 0, -0.12, 0, mIce);
    box('base', 4.8, 0.72, 6.4, 0, -0.58, 0, mBlack);
    box('centerLine', 4.6, 0.02, 0.09, 0, 0.01, 0, mRed);
    box('blueTop', 4.6, 0.02, 0.06, 0, 0.01, 1.4, mBlue);
    box('blueBot', 4.6, 0.02, 0.06, 0, 0.01, -1.4, mBlue);
    const circle = B.MeshBuilder.CreateTorus('faceoff', { diameter: 1.32, thickness: 0.06, tessellation: 32 }, scene);
    circle.position.y = 0.015;
    circle.material = mRed;

    // Brushed aluminum side rails + matte black corner caps + recessed goals
    box('railL', 0.26, 0.36, 6.6, -2.52, 0.14, 0, mAlum);
    box('railR', 0.26, 0.36, 6.6, 2.52, 0.14, 0, mAlum);
    box('railTL', 1.48, 0.36, 0.26, -1.86, 0.14, 3.25, mAlum);
    box('railTR', 1.48, 0.36, 0.26, 1.86, 0.14, 3.25, mAlum);
    box('railBL', 1.48, 0.36, 0.26, -1.86, 0.14, -3.25, mAlum);
    box('railBR', 1.48, 0.36, 0.26, 1.86, 0.14, -3.25, mAlum);
    for (const [cx, cz] of [[-2.52, -3.25], [2.52, -3.25], [-2.52, 3.25], [2.52, 3.25]]) {
        box('cap', 0.42, 0.42, 0.42, cx, 0.16, cz, mBlack);
    }
    box('goalT', 2.0, 0.18, 0.32, 0, 0.02, 3.30, mBlack);
    box('goalB', 2.0, 0.18, 0.32, 0, 0.02, -3.30, mBlack);
    box('goalTrimT', 2.08, 0.08, 0.08, 0, 0.18, 3.16, mRed);
    box('goalTrimB', 2.08, 0.08, 0.08, 0, 0.18, -3.16, mRed);

    // Ergonomic arcade striker mallets
    const makeMallet = (name, mBody) => {
        const root = new B.TransformNode(name, scene);
        const brim = B.MeshBuilder.CreateCylinder('brim', { height: 0.10, diameter: 0.66, tessellation: 24 }, scene);
        brim.position.y = 0.05; brim.material = mBody; brim.parent = root;
        const ring = B.MeshBuilder.CreateCylinder('ring', { height: 0.18, diameter: 0.44, tessellation: 24 }, scene);
        ring.position.y = 0.16; ring.material = mWhite; ring.parent = root;
        const knob = B.MeshBuilder.CreateCylinder('knob', { height: 0.26, diameterTop: 0.22, diameterBottom: 0.26, tessellation: 20 }, scene);
        knob.position.y = 0.30; knob.material = mBody; knob.parent = root;
        return root;
    };
    const p1Mesh = makeMallet('p1', mGreen);
    const p2Mesh = makeMallet('p2', mRed);

    // Glossy crimson arcade puck
    const puckMesh = B.MeshBuilder.CreateCylinder('puck', { height: 0.08, diameter: 0.34, tessellation: 24 }, scene);
    puckMesh.material = mRed;

    function sync(game) {
        if (!game) return;
        p1Mesh.position.set(mapX(game.p1x), 0.01, mapZ(600 - 72));
        p2Mesh.position.set(mapX(game.p2x), 0.01, mapZ(72));
        puckMesh.position.set(mapX(game.puck.x), 0.045, mapZ(game.puck.y));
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
