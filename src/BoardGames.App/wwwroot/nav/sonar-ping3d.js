// Lazy-loaded 3D Babylon.js renderer for Sonar Ping (#274).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountSonarPing3D(container, onPing) {
    const views = [
        { name: 'Scope 3/4', alpha: -Math.PI / 2, beta: 0.72, radius: 11.4, targetY: 0, targetZ: 0 },
        { name: 'Top CRT', alpha: -Math.PI / 2, beta: 0.14, radius: 10.6, targetY: 0, targetZ: 0 },
        { name: 'Side Hood', alpha: -Math.PI / 2 + 0.48, beta: 1.16, radius: 10.6, targetY: 0.1, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.01, 0.04, 0.03]);
    const { B, scene, mat, box, cyl } = ctx;

    const mBrass = mat('sbrass', '#b98b37', { spec: '#fef08a', pow: 85 });
    const mCrt = mat('scrt', '#02120b', { pow: 36 });
    const mRing = mat('sring', '#34d399', { emissive: '#065f46', pow: 40 });
    const mSweep = mat('sweep', '#34d399', { emissive: '#10b981', pow: 90 });
    const mFound = mat('found', '#fde047', { emissive: '#ca8a04', pow: 100 });

    cyl('housing', 7.8, 0.75, 0, -0.3, 0, mBrass, null, 40);
    cyl('crt', 7.0, 0.16, 0, 0.06, 0, mCrt, null, 40);
    [2.2, 4.4, 6.8].forEach((d, i) => {
        const r = B.MeshBuilder.CreateTorus(`rg-${i}`, { diameter: d, thickness: 0.05, tessellation: 40 }, scene);
        r.position.y = 0.16; r.material = mRing;
    });

    const beamPivot = new B.TransformNode('beam', scene);
    beamPivot.position.y = 0.2;
    box('beamBar', 0.1, 0.08, 3.4, 0, 0, 1.7, mSweep, beamPivot);

    const to3D = (x, y) => [(x - 240) / 42, (180 - y) / 42];
    const blips = [];

    scene.onPointerDown = () => {
        const pick = scene.pick(scene.pointerX, scene.pointerY);
        if (pick?.hit && pick.pickedMesh?.metadata?.blipIdx !== undefined) onPing?.(pick.pickedMesh.metadata.blipIdx);
    };

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            beamPivot.rotation.y = Math.PI / 2 - game.angle;
            while (blips.length < game.contacts.length) {
                const i = blips.length;
                const s = B.MeshBuilder.CreateSphere(`bl-${i}`, { diameter: 0.44 }, scene);
                s.metadata = { blipIdx: i };
                s.material = mSweep;
                blips.push(s);
            }
            game.contacts.forEach((c, i) => {
                const [x, z] = to3D(c.x, c.y);
                blips[i].position.set(x, 0.26, z);
                blips[i].material = c.found ? mFound : mSweep;
                blips[i].scaling.setAll(c.found ? 1.25 : 0.75 + c.glow * 0.65);
            });
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
