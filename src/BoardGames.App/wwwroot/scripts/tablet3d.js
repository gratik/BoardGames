// Rotatable full-3D Babylon.js Sumerian clay tablet with recessed cuneiform wedge strokes (B-053).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountTablet3D(container) {
    const views = [
        { name: 'Tablet 3/4', alpha: -Math.PI / 2 + 0.42, beta: 1.02, radius: 10.6, targetY: 0.2, targetZ: 0 },
        { name: 'Face Close', alpha: -Math.PI / 2, beta: 1.38, radius: 9.2, targetY: 0.15, targetZ: 0 },
        { name: 'Back Clay', alpha: Math.PI / 2 - 0.35, beta: 1.15, radius: 10.8, targetY: 0.2, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.07, 0.05, 0.03]);
    const { B, scene, mat, box } = ctx;
    ctx.addGround?.(-2.1, 24);
    ctx.addContactShadow?.(5.6, -2.08, 0.42);

    const clay = box('slate-tablet', 4.6, 3.3, 0.52, 0, 0.15, 0, mat('slate-clay', '#b07b55'));
    ctx.castShadow?.(clay);
    box('slate-border', 4.2, 2.9, 0.06, 0, 0.15, -0.27, mat('slate-recess', '#8c5d3c'));

    // Dynamic inscription wedges painted crisply via DynamicTexture
    const dt = new B.DynamicTexture('cuneiform-tex', { width: 512, height: 340 }, scene, true);
    const face = B.MeshBuilder.CreatePlane('tablet-face', { width: 4.0, height: 2.66 }, scene);
    face.position.set(0, 0.15, -0.31);
    const fm = new B.StandardMaterial('face-mat', scene);
    fm.diffuseTexture = dt;
    fm.emissiveTexture = dt;
    fm.specularColor = new B.Color3(0.08, 0.06, 0.04);
    face.material = fm;

    let lastKey = '';
    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const sym = game?.current?.glyph ?? '𒀭';
            const title = game?.current?.label ?? 'Sumerian Wedge';
            const key = `${sym}|${title}`;
            if (key !== lastKey) {
                lastKey = key;
                const c = dt.getContext();
                c.fillStyle = '#9c6844';
                c.fillRect(0, 0, 512, 340);
                // Horizontal scribe register lines
                c.strokeStyle = 'rgba(58,31,14,0.45)';
                c.lineWidth = 4;
                c.beginPath(); c.moveTo(28, 70); c.lineTo(484, 70); c.moveTo(28, 270); c.lineTo(484, 270); c.stroke();
                c.fillStyle = '#2d160a';
                c.font = 'bold 148px Georgia, serif';
                c.textAlign = 'center';
                c.textBaseline = 'middle';
                c.fillText(sym, 256, 170);
                c.fillStyle = '#5c331c';
                c.font = 'bold 20px ui-monospace, monospace';
                c.fillText(`URUK · c. 3200 BCE · ${game?.roundLabel ?? ''}`, 256, 306);
                dt.update();
            }
            scene.render();
        },
        dispose() { dt.dispose(); ctx.dispose(); },
    };
}
