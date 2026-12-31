// Shared lightweight helpers for lazy-loaded Babylon.js electromechanical 3D cabinets.
export function loadBabylon() {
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

export async function createEMScene(container, views, clearHex = [0.08, 0.04, 0.02]) {
    const B = await loadBabylon();
    const glCanvas = document.createElement('canvas');
    glCanvas.className = 'claw3d-canvas';
    glCanvas.setAttribute('aria-hidden', 'true');
    container.prepend(glCanvas);

    const engine = new B.Engine(glCanvas, true, { preserveDrawingBuffer: true, stencil: false, antialias: true });
    const scene = new B.Scene(engine);
    scene.clearColor = new B.Color4(clearHex[0], clearHex[1], clearHex[2], 1);

    const cam = new B.ArcRotateCamera('emcam', views[0].alpha, views[0].beta, views[0].radius, new B.Vector3(0, views[0].targetY, views[0].targetZ), scene);
    cam.fov = 0.62;
    cam.minZ = 0.2;

    const hemi = new B.HemisphericLight('hemi', new B.Vector3(0, 1, 0), scene);
    hemi.intensity = 0.90;
    hemi.groundColor = new B.Color3(0.45, 0.30, 0.18);
    const key = new B.DirectionalLight('key', new B.Vector3(-0.3, -1, 0.45), scene);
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

    const box = (n, w, h, d, x, y, z, m, parent = null) => {
        const mesh = B.MeshBuilder.CreateBox(n, { width: w, height: h, depth: d }, scene);
        mesh.position.set(x, y, z);
        mesh.material = m;
        if (parent) mesh.parent = parent;
        return mesh;
    };

    const cyl = (n, diameter, height, x, y, z, m, parent = null, tess = 20) => {
        const mesh = B.MeshBuilder.CreateCylinder(n, { diameter, height, tessellation: tess }, scene);
        mesh.position.set(x, y, z);
        mesh.material = m;
        if (parent) mesh.parent = parent;
        return mesh;
    };

    const onResize = () => engine.resize();
    window.addEventListener('resize', onResize);

    let viewIdx = 0;
    const applyView = () => {
        const v = views[viewIdx];
        cam.setTarget(new B.Vector3(0, v.targetY, v.targetZ));
        cam.alpha = v.alpha;
        cam.beta = v.beta;
        cam.radius = v.radius;
        cam.getViewMatrix(true);
        scene.render();
    };
    applyView();

    return {
        B, engine, scene, cam, mat, box, cyl,
        get cameraName() { return views[viewIdx].name; },
        cycleCamera() { viewIdx = (viewIdx + 1) % views.length; applyView(); return views[viewIdx].name; },
        dispose() { window.removeEventListener('resize', onResize); scene.dispose(); engine.dispose(); glCanvas.remove(); },
    };
}
