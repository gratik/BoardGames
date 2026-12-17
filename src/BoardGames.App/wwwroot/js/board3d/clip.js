// Replay clips: plays a game's positions through a hidden 3D board and records them as a video,
// with a caption under each move, then downloads it. Everything happens in the browser.

import { createBoardRenderer } from './boardRenderer.js';

const W = 1280, H = 720, CAPTION = 64;

function videoType() {
    if (typeof MediaRecorder === 'undefined') return null;
    for (const t of ['video/mp4;codecs=avc1', 'video/webm;codecs=vp9', 'video/webm;codecs=vp8', 'video/webm', 'video/mp4']) {
        if (MediaRecorder.isTypeSupported(t)) return t;
    }
    return null;
}

/** Whether this browser can make a clip (a recorder and a canvas stream). */
export function supported() {
    return !!videoType() && !!HTMLCanvasElement.prototype.captureStream;
}

const wait = ms => new Promise(res => setTimeout(res, ms));

/**
 * Records the frames ({ json, caption }[]) at `delayMs` a move and downloads the clip as
 * `fileName` (the extension follows the format the browser records). Returns the file's name,
 * or null if it couldn't be made.
 */
export async function record(frames, delayMs, fileName) {
    const dark = document.documentElement.getAttribute('data-theme') === 'dark';
    const type = videoType();
    if (!type || !frames?.length) return null;

    // The 3D board draws on a hidden canvas; each frame is copied onto a second canvas with the
    // caption beneath, and that one is recorded.
    const board = document.createElement('canvas');
    board.width = W;
    board.height = H - CAPTION;
    board.style.cssText = `position:fixed;left:-10000px;top:0;width:${W}px;height:${H - CAPTION}px;pointer-events:none`;
    const out = document.createElement('canvas');
    out.width = W;
    out.height = H;
    document.body.appendChild(board);
    const ctx = out.getContext('2d');
    const r = createBoardRenderer(board, null, null);
    r.preview = true;    // no sounds, no quality changes
    r.keepPixels = true; // so the frame can be copied onto the captioned canvas at any time
    let caption = '';
    let drawing = true;
    const paint = () => {
        if (!drawing) return;
        ctx.fillStyle = dark ? '#14161c' : '#f4f1ea';
        ctx.fillRect(0, 0, W, H);
        ctx.drawImage(board, 0, 0);
        ctx.fillStyle = dark ? '#e8e6e1' : '#23252b';
        ctx.font = '600 30px system-ui, -apple-system, "Segoe UI", sans-serif';
        ctx.textBaseline = 'middle';
        ctx.fillText(caption, 28, H - CAPTION / 2, W - 56);
        requestAnimationFrame(paint);
    };
    try {
        if (!(await r.start(frames[0].json))) return null;
        r.engine.setHardwareScalingLevel(1);
        await new Promise(res => r.scene.executeWhenReady(res));
        caption = frames[0].caption;
        paint();
        await wait(600); // let the camera settle

        const stream = out.captureStream(30);
        const rec = new MediaRecorder(stream, { mimeType: type, videoBitsPerSecond: 5_000_000 });
        const chunks = [];
        rec.ondataavailable = e => { if (e.data.size) chunks.push(e.data); };
        const stopped = new Promise(res => (rec.onstop = res));
        rec.start(500);
        await wait(1200); // the opening position
        for (let i = 1; i < frames.length; i++) {
            r.update(frames[i].json);
            caption = frames[i].caption;
            await wait(delayMs);
        }
        await wait(2500); // the final position, with the result
        rec.stop();
        await stopped;

        const ext = type.startsWith('video/mp4') ? 'mp4' : 'webm';
        const name = `${fileName}.${ext}`;
        const blob = new Blob(chunks, { type: type.split(';')[0] });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = name;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 60_000);
        return name;
    } catch (err) {
        console.warn('[clip] recording failed:', err);
        return null;
    } finally {
        drawing = false;
        r.dispose();
        board.remove();
    }
}
