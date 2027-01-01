// Lazy-loaded 3D Babylon.js renderer for Scope Tuner (#271).
import { createEMScene } from '../electromech/em3d-utils.js';

export async function mountWaveTune3D(container) {
    const views = [
        { name: 'CRT Front', alpha: -Math.PI / 2, beta: 1.48, radius: 10.6, targetY: 0.4, targetZ: 0 },
        { name: 'Bench 3/4', alpha: -Math.PI / 2 + 0.42, beta: 1.25, radius: 11.4, targetY: 0.3, targetZ: 0 },
        { name: 'Top Scope', alpha: -Math.PI / 2, beta: 0.65, radius: 11.2, targetY: 0.2, targetZ: 0 },
    ];
    const ctx = await createEMScene(container, views, [0.02, 0.06, 0.05]);
    const { B, scene, mat, box } = ctx;

    const mCase = mat('case', '#1e293b', { pow: 28 });
    const mFace = mat('face', '#04120c', { pow: 48 });
    const mBezel = mat('bez', '#334155', { pow: 50 });
    const mTarget = mat('tgt', '#fbbf24', { emissive: '#d97706', pow: 80 });
    const mLive = mat('live', '#34d399', { emissive: '#059669', pow: 90 });

    box('cabinet', 9.2, 5.2, 2.8, 0, 0.4, 1.5, mCase);
    box('bezel', 8.4, 4.4, 0.4, 0, 0.4, 0.05, mBezel);
    box('crt', 7.8, 3.8, 0.12, 0, 0.4, -0.1, mFace);

    const N = 48;
    const mkDots = (prefix, m) => Array.from({ length: N }, (_, i) => {
        const s = B.MeshBuilder.CreateSphere(`${prefix}-${i}`, { diameter: 0.16 }, scene);
        s.material = m; return s;
    });
    const tDots = mkDots('tw', mTarget);
    const lDots = mkDots('lw', mLive);

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            for (let i = 0; i < N; i++) {
                const u = i / (N - 1);
                const x = (u - 0.5) * 7.2;
                const ty = 0.4 + Math.sin(u * Math.PI * 2 * game.target.f) * (game.target.a / 65);
                const ly = 0.4 + Math.sin(u * Math.PI * 2 * game.f) * (game.a / 65);
                tDots[i].position.set(x, ty, -0.22);
                lDots[i].position.set(x, ly, -0.32);
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
