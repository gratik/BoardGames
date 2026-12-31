// Shared 3D-depth Canvas rendering toolkit for Electromechanical & Coin-Op cabinets.
// Draws recessed bevelled wood frames, varnished wood-grain planks, woven baize with overhead
// pool lighting, riveted brass corner brackets, domed chrome/wood/brass spheres with cast shadows,
// multi-ring pop bumpers and incandescent marquee glow.

export function drawCabinetWell(ctx, w, h, topCol = '#2a180d', botCol = '#160c07') {
    const bg = ctx.createLinearGradient(0, 0, 0, h);
    bg.addColorStop(0, topCol);
    bg.addColorStop(0.55, botCol);
    bg.addColorStop(1, '#0e0704');
    ctx.fillStyle = bg;
    ctx.fillRect(0, 0, w, h);

    // Overhead warm incandescent spotlight pool on playfield
    const spot = ctx.createRadialGradient(w * 0.5, h * 0.24, 18, w * 0.5, h * 0.46, w * 0.85);
    spot.addColorStop(0, 'rgba(255, 232, 175, 0.18)');
    spot.addColorStop(0.55, 'rgba(255, 210, 128, 0.05)');
    spot.addColorStop(1, 'rgba(0, 0, 0, 0.48)');
    ctx.fillStyle = spot;
    ctx.fillRect(0, 0, w, h);

    // Bevelled recessed side-wall shadows
    const leftSh = ctx.createLinearGradient(0, 0, 32, 0);
    leftSh.addColorStop(0, 'rgba(0,0,0,0.68)');
    leftSh.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = leftSh;
    ctx.fillRect(0, 0, 32, h);

    const rightSh = ctx.createLinearGradient(w, 0, w - 32, 0);
    rightSh.addColorStop(0, 'rgba(0,0,0,0.68)');
    rightSh.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = rightSh;
    ctx.fillRect(w - 32, 0, 32, h);

    const topSh = ctx.createLinearGradient(0, 0, 0, 38);
    topSh.addColorStop(0, 'rgba(0,0,0,0.65)');
    topSh.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = topSh;
    ctx.fillRect(0, 0, w, 38);
}

export function drawWoodPlanks(ctx, x, y, w, h, base = '#7a4b24', dark = '#4c2c14') {
    const g = ctx.createLinearGradient(x, y, x, y + h);
    g.addColorStop(0, dark);
    g.addColorStop(0.45, base);
    g.addColorStop(1, '#9c6738');
    ctx.fillStyle = g;
    ctx.fillRect(x, y, w, h);

    ctx.save();
    ctx.beginPath();
    ctx.rect(x, y, w, h);
    ctx.clip();
    const plankW = 36;
    for (let px = x; px < x + w; px += plankW) {
        ctx.fillStyle = ((px / plankW) | 0) % 2 === 0 ? 'rgba(255,220,165,0.055)' : 'rgba(20,8,0,0.06)';
        ctx.fillRect(px, y, plankW, h);
        ctx.strokeStyle = 'rgba(24,10,0,0.34)';
        ctx.lineWidth = 1.5;
        ctx.beginPath();
        ctx.moveTo(px, y);
        ctx.lineTo(px, y + h);
        ctx.stroke();
        // Fine grain lines
        ctx.strokeStyle = 'rgba(255,232,190,0.08)';
        ctx.lineWidth = 1;
        for (let i = 1; i <= 3; i++) {
            const gx = px + i * (plankW / 4);
            ctx.beginPath();
            ctx.moveTo(gx, y);
            ctx.bezierCurveTo(gx + 3, y + h * 0.3, gx - 3, y + h * 0.7, gx + 1, y + h);
            ctx.stroke();
        }
    }
    ctx.restore();

    // Subtle lacquer gloss across top half of wooden bed
    const gloss = ctx.createLinearGradient(x, y, x + w, y + h * 0.65);
    gloss.addColorStop(0, 'rgba(255,244,214,0.16)');
    gloss.addColorStop(0.35, 'rgba(255,244,214,0.03)');
    gloss.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = gloss;
    ctx.fillRect(x, y, w, h);
}

export function drawBaize(ctx, x, y, w, h, hi = '#266849', lo = '#0d2c1e') {
    const g = ctx.createRadialGradient(x + w * 0.5, y + h * 0.36, 16, x + w * 0.5, y + h * 0.5, Math.max(w, h) * 0.78);
    g.addColorStop(0, hi);
    g.addColorStop(0.65, '#174632');
    g.addColorStop(1, lo);
    ctx.fillStyle = g;
    ctx.fillRect(x, y, w, h);

    // Subtle woven diagonal grain
    ctx.strokeStyle = 'rgba(255,255,255,0.025)';
    ctx.lineWidth = 1;
    for (let i = -h; i < w + h; i += 14) {
        ctx.beginPath();
        ctx.moveTo(x + i, y);
        ctx.lineTo(x + i - h * 0.3, y + h);
        ctx.stroke();
    }
}

export function drawCornerRivets(ctx, w, h, inset = 12) {
    const pts = [
        [inset, inset],
        [w - inset, inset],
        [inset, h - inset],
        [w - inset, h - inset],
    ];
    for (const [x, y] of pts) {
        drawBrassPost(ctx, x, y, 5.5);
    }
}

export function drawBrassPost(ctx, x, y, r = 6) {
    ctx.fillStyle = 'rgba(0,0,0,0.52)';
    ctx.beginPath();
    ctx.ellipse(x + r * 0.35, y + r * 0.48, r * 1.05, r * 0.88, 0, 0, Math.PI * 2);
    ctx.fill();

    const g = ctx.createRadialGradient(x - r * 0.35, y - r * 0.35, r * 0.12, x, y, r);
    g.addColorStop(0, '#fff9d8');
    g.addColorStop(0.42, '#f0c869');
    g.addColorStop(0.78, '#a6741e');
    g.addColorStop(1, '#543509');
    ctx.fillStyle = g;
    ctx.beginPath();
    ctx.arc(x, y, r, 0, Math.PI * 2);
    ctx.fill();
}

export function drawSphere3D(ctx, x, y, r, hi = '#ffffff', mid = '#cbd5e1', lo = '#1e293b', shadowScale = 1) {
    if (shadowScale > 0) {
        ctx.fillStyle = 'rgba(0,0,0,0.46)';
        ctx.beginPath();
        ctx.ellipse(x + r * 0.34 * shadowScale, y + r * 0.56 * shadowScale, r * 0.96, r * 0.68, 0, 0, Math.PI * 2);
        ctx.fill();
    }
    const g = ctx.createRadialGradient(x - r * 0.34, y - r * 0.36, r * 0.1, x, y, r);
    g.addColorStop(0, hi);
    g.addColorStop(0.52, mid);
    g.addColorStop(1, lo);
    ctx.fillStyle = g;
    ctx.beginPath();
    ctx.arc(x, y, r, 0, Math.PI * 2);
    ctx.fill();

    // Subtle crisp catchlight dot
    ctx.fillStyle = 'rgba(255,255,255,0.72)';
    ctx.beginPath();
    ctx.ellipse(x - r * 0.33, y - r * 0.33, r * 0.24, r * 0.15, -0.6, 0, Math.PI * 2);
    ctx.fill();
}

export function drawBumper3D(ctx, x, y, r, color, label, flash = 0) {
    // Deep recessed base shadow
    ctx.fillStyle = 'rgba(0,0,0,0.58)';
    ctx.beginPath();
    ctx.ellipse(x + 4, y + 8, r + 5, r + 2, 0, 0, Math.PI * 2);
    ctx.fill();

    // Glowing halo ring when struck
    if (flash > 0.05) {
        const halo = ctx.createRadialGradient(x, y, r * 0.5, x, y, r + 22);
        halo.addColorStop(0, `rgba(255, 236, 150, ${0.75 * flash})`);
        halo.addColorStop(1, 'rgba(255, 190, 60, 0)');
        ctx.fillStyle = halo;
        ctx.beginPath();
        ctx.arc(x, y, r + 22, 0, Math.PI * 2);
        ctx.fill();
    }

    // Chrome/brass rubber rebound skirt
    const skirt = ctx.createRadialGradient(x - 4, y - 5, r * 0.2, x, y, r + 4);
    skirt.addColorStop(0, '#fff7dc');
    skirt.addColorStop(0.75, '#c89b44');
    skirt.addColorStop(1, '#4f3510');
    ctx.fillStyle = skirt;
    ctx.beginPath();
    ctx.arc(x, y, r + 4 + flash * 3, 0, Math.PI * 2);
    ctx.fill();

    // Domed painted cap
    const cap = ctx.createRadialGradient(x - r * 0.3, y - r * 0.32, r * 0.1, x, y, r - 2);
    cap.addColorStop(0, flash > 0.2 ? '#ffffff' : '#fff3d4');
    cap.addColorStop(0.32, flash > 0.2 ? '#ffe994' : color);
    cap.addColorStop(1, '#26100a');
    ctx.fillStyle = cap;
    ctx.beginPath();
    ctx.arc(x, y, r - 2 + flash * 2, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = '#1d1007';
    ctx.font = 'bold 13px ui-monospace, monospace';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(label, x, y + 1);
}

export function drawGlassSheen(ctx, w, h) {
    const sheen = ctx.createLinearGradient(0, 0, w, h);
    sheen.addColorStop(0, 'rgba(255, 248, 224, 0.10)');
    sheen.addColorStop(0.24, 'rgba(255, 248, 224, 0.02)');
    sheen.addColorStop(0.5, 'rgba(0,0,0,0)');
    sheen.addColorStop(1, 'rgba(0,0,0,0.22)');
    ctx.fillStyle = sheen;
    ctx.fillRect(0, 0, w, h);
}
