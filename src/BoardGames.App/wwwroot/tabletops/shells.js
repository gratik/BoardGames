// Authentic hardware cabinet themes for all 21 VFD/Tabletop arcade consoles, matching their
// original 1978–1986 makers & silhouettes (Coleco Mini-Arcade, Nintendo Tabletop, Panorama Screen
// clamshell, Micro Vs. System dual-pad case, Tomy/Gakken/Entex/Epoch sloped VFD hoods).

const SHELLS = {
    // ── Coleco Mini-Arcade Uprights (1982–1983) ────────────────────────
    'munch-vault': {
        type: 'coleco', label: 'COLECO MINI-ARCADE · 1982',
        body: '#e6b800', bodyDark: '#b38b00', trim: '#c92a22',
        marqueeBg: 'linear-gradient(90deg, #b91c1c 0 14%, #fde047 14% 17%, #1e293b 17% 83%, #fde047 83% 86%, #b91c1c 86%)',
        marqueeText: '#fde047', deck: '#24272c', accent: '#ef4444', coin: true,
    },
    'rivet-run': {
        type: 'coleco', label: 'COLECO MINI-ARCADE · 1982',
        body: '#b4231e', bodyDark: '#781410', trim: '#f5b025',
        marqueeBg: 'linear-gradient(90deg, #1d4ed8 0 14%, #facc15 14% 17%, #7f1d1d 17% 83%, #facc15 83% 86%, #1d4ed8 86%)',
        marqueeText: '#fff3c4', deck: '#1e1f24', accent: '#f5b025', coin: true,
    },
    'sky-raid': {
        type: 'coleco', label: 'COLECO MINI-ARCADE · 1983',
        body: '#1d3b66', bodyDark: '#102340', trim: '#38bdf8',
        marqueeBg: 'linear-gradient(90deg, #0ea5e9 0 14%, #f97316 14% 17%, #0f172a 17% 83%, #f97316 83% 86%, #0ea5e9 86%)',
        marqueeText: '#e0f2fe', deck: '#171c26', accent: '#38bdf8', coin: true,
    },

    // ── Nintendo Tabletop Mini-Uprights (1983) ─────────────────────────
    'treble-trouble': {
        type: 'nintendo-tabletop', label: 'NINTENDO TABLETOP · 1983',
        body: '#d8cfb8', bodyDark: '#b3a588', trim: '#92400e',
        marqueeBg: 'linear-gradient(90deg, #78350f 0 16%, #f59e0b 16% 19%, #fef3c7 19% 81%, #f59e0b 81% 84%, #78350f 84%)',
        marqueeText: '#451a03', deck: '#3b332b', accent: '#d97706', coin: false,
    },
    'quay-bout': {
        type: 'nintendo-tabletop', label: 'NINTENDO TABLETOP · 1983',
        body: '#1f5b99', bodyDark: '#133d69', trim: '#f59e0b',
        marqueeBg: 'linear-gradient(90deg, #0f3b6b 0 16%, #fbbf24 16% 19%, #dbeafe 19% 81%, #fbbf24 81% 84%, #0f3b6b 84%)',
        marqueeText: '#0f2f57', deck: '#243244', accent: '#f59e0b', coin: false,
    },
    'fuse-sprint': {
        type: 'nintendo-tabletop', label: 'NINTENDO TABLETOP · 1983',
        body: '#d44820', bodyDark: '#9c3012', trim: '#fde68a',
        marqueeBg: 'linear-gradient(90deg, #9a3412 0 16%, #fde047 16% 19%, #fff7ed 19% 81%, #fde047 81% 84%, #9a3412 84%)',
        marqueeText: '#7c2d12', deck: '#322925', accent: '#f59e0b', coin: false,
    },

    // ── Nintendo Panorama Screen Clamshells (1984) ─────────────────────
    'juggle-ring': {
        type: 'panorama', label: 'PANORAMA SCREEN · 1984',
        body: '#1e508f', bodyDark: '#133560', trim: '#93c5fd',
        marqueeBg: 'linear-gradient(90deg, #172554 0 16%, #60a5fa 16% 19%, #eff6ff 19% 81%, #60a5fa 81% 84%, #172554 84%)',
        marqueeText: '#1e3a8a', deck: '#f1ece0', accent: '#2563eb', coin: false,
    },
    'barrel-top': {
        type: 'panorama', label: 'PANORAMA SCREEN · 1984',
        body: '#c95c1e', bodyDark: '#8f3b0e', trim: '#fcd34d',
        marqueeBg: 'linear-gradient(90deg, #7c2d12 0 16%, #fbbf24 16% 19%, #fffbeb 19% 81%, #fbbf24 81% 84%, #7c2d12 84%)',
        marqueeText: '#78350f', deck: '#f1ece0', accent: '#d97706', coin: false,
    },

    // ── Nintendo Micro Vs. System (1984) ───────────────────────────────
    'corner-clash': {
        type: 'micro-vs', label: 'MICRO VS. SYSTEM · 1984',
        body: '#8e242a', bodyDark: '#5b1217', trim: '#d4d8de',
        marqueeBg: 'linear-gradient(90deg, #450a0a 0 16%, #cbd5e1 16% 19%, #d9d6cf 19% 81%, #cbd5e1 81% 84%, #450a0a 84%)',
        marqueeText: '#2b1b1c', deck: '#2e2a2c', accent: '#e11d48', coin: false,
    },
    'mist-match': {
        type: 'micro-vs', label: 'MICRO VS. SYSTEM · 1984',
        body: '#1e5e46', bodyDark: '#123d2d', trim: '#d4d8d2',
        marqueeBg: 'linear-gradient(90deg, #064e3b 0 16%, #a7f3d0 16% 19%, #d7dcd7 19% 81%, #a7f3d0 81% 84%, #064e3b 84%)',
        marqueeText: '#064e3b', deck: '#22332c', accent: '#10b981', coin: false,
    },
    'rink-rivals': {
        type: 'micro-vs', label: 'MICRO VS. SYSTEM · 1984',
        body: '#1e467a', bodyDark: '#112c50', trim: '#cbd5e1',
        marqueeBg: 'linear-gradient(90deg, #0c4a6e 0 16%, #bae6fd 16% 19%, #d6dde4 19% 81%, #bae6fd 81% 84%, #0c4a6e 84%)',
        marqueeText: '#0f2947', deck: '#202b38', accent: '#38bdf8', coin: false,
    },

    // ── Classic Sloped VFD Tabletops (1978–1983) ───────────────────────
    'lantern-deep': {
        type: 'vfd-classic', label: 'TOMY / KONAMI VFD · 1982',
        body: '#5a6470', bodyDark: '#363d45', trim: '#f97316',
        marqueeBg: 'linear-gradient(90deg, #334155 0 15%, #f97316 15% 18%, #0f172a 18% 82%, #f97316 82% 85%, #334155 85%)',
        marqueeText: '#ffedd5', deck: '#252a30', accent: '#f97316', coin: false,
    },
    'frost-watch': {
        type: 'vfd-classic', label: 'TAITO / EPOCH VFD · 1978',
        body: '#2f343c', bodyDark: '#1a1d22', trim: '#22d3ee',
        marqueeBg: 'linear-gradient(90deg, #0e7490 0 15%, #67e8f9 15% 18%, #0f172a 18% 82%, #67e8f9 82% 85%, #0e7490 85%)',
        marqueeText: '#cffafe', deck: '#1e2228', accent: '#22d3ee', coin: false,
    },
    'firefox-f7': {
        type: 'vfd-cockpit', label: 'GAKKEN / CGL VFD · 1983',
        body: '#cfd4dc', bodyDark: '#9ba3af', trim: '#dc2626',
        marqueeBg: 'linear-gradient(90deg, #b91c1c 0 16%, #facc15 16% 19%, #1f2937 19% 81%, #facc15 81% 84%, #b91c1c 84%)',
        marqueeText: '#fee2e2', deck: '#292e36', accent: '#ef4444', coin: false,
    },
    'sentinel-drift': {
        type: 'vfd-classic', label: 'ENTEX VFD · 1982',
        body: '#1d3c68', bodyDark: '#102340', trim: '#94a3b8',
        marqueeBg: 'linear-gradient(90deg, #1e3a8a 0 15%, #e2e8f0 15% 18%, #0b1526 18% 82%, #e2e8f0 82% 85%, #1e3a8a 85%)',
        marqueeText: '#e0f2fe', deck: '#182233', accent: '#60a5fa', coin: false,
    },
    'circuit-trace': {
        type: 'vfd-classic', label: 'GAKKEN VFD · 1982',
        body: '#d8ceb8', bodyDark: '#b0a287', trim: '#d9531e',
        marqueeBg: 'linear-gradient(90deg, #c2410c 0 15%, #fbbf24 15% 18%, #292524 18% 82%, #fbbf24 82% 85%, #c2410c 85%)',
        marqueeText: '#fef3c7', deck: '#2d2926', accent: '#ea580c', coin: false,
    },
    'high-noon-lane': {
        type: 'vfd-wood', label: 'EPOCH / TOMY VFD · 1980',
        body: '#6e472b', bodyDark: '#472a16', trim: '#d4a64c',
        marqueeBg: 'linear-gradient(90deg, #451a03 0 15%, #d4a64c 15% 18%, #2c170b 18% 82%, #d4a64c 82% 85%, #451a03 85%)',
        marqueeText: '#fde68a', deck: '#3b2414', accent: '#d4a64c', coin: false,
    },
    'redline-run': {
        type: 'vfd-cockpit', label: 'TOMY RACING VFD · 1978',
        body: '#a81f24', bodyDark: '#6d1013', trim: '#f8fafc',
        marqueeBg: 'linear-gradient(90deg, #111827 0 14%, #f8fafc 14% 17%, #7f1d1d 17% 83%, #f8fafc 83% 86%, #111827 86%)',
        marqueeText: '#fef2f2', deck: '#18181b', accent: '#ef4444', coin: false,
    },
    'egg-guard': {
        type: 'vfd-classic', label: 'TOMY CAVEMAN VFD · 1982',
        body: '#2d5a3b', bodyDark: '#1c3b25', trim: '#f59e0b',
        marqueeBg: 'linear-gradient(90deg, #14532d 0 15%, #f59e0b 15% 18%, #1c2419 18% 82%, #f59e0b 82% 85%, #14532d 85%)',
        marqueeText: '#fef3c7', deck: '#1f2b22', accent: '#f59e0b', coin: false,
    },
    'grid-trio': {
        type: 'vfd-tron', label: 'TOMY TRON VFD · 1982',
        body: '#161922', bodyDark: '#0b0d12', trim: '#00e5ff',
        marqueeBg: 'linear-gradient(90deg, #083344 0 15%, #00e5ff 15% 18%, #070b14 18% 82%, #00e5ff 82% 85%, #083344 85%)',
        marqueeText: '#67e8f9', deck: '#10141c', accent: '#00e5ff', coin: false,
    },

    // ── Famicom Crystal/New Wide Edition (1986) ────────────────────────
    'pipe-leap': {
        type: 'famicom-pocket', label: 'FAMICOM EDITION · 1986',
        body: '#7a1f24', bodyDark: '#4f1114', trim: '#d4af37',
        marqueeBg: 'linear-gradient(90deg, #6b141a 0 16%, #d4af37 16% 19%, #f3ead3 19% 81%, #d4af37 81% 84%, #6b141a 84%)',
        marqueeText: '#6b141a', deck: '#e9dfc4', accent: '#c9a336', coin: false,
    },
};

export function tabletopShellFor(game) {
    return SHELLS[game.id] ?? {
        type: 'vfd-classic',
        label: 'VFD TABLETOP · 1982',
        body: '#34383f',
        bodyDark: '#17191d',
        trim: '#f0a32e',
        marqueeBg: 'linear-gradient(90deg, #0d5c6b 0 16%, #15869a 16% 19%, #f0a32e 19% 21%, #12323d 21% 79%, #f0a32e 79% 81%, #15869a 81% 84%, #0d5c6b 84%)',
        marqueeText: '#fff6dc',
        deck: '#2a2e34',
        accent: '#f0a32e',
        coin: false,
    };
}
