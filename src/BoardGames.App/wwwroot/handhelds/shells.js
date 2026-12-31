// Authentic hardware console shell themes for all 43 LCD handhelds, mapped to the original
// Game & Watch series (Silver, Gold, Wide Screen, New Wide Screen, Multi Screen clamshell,
// Super Color, and Pocket Extra editions) documented in ArcadeGuideCatalog.cs.

const SHELLS = {
    // ── Silver Series (1980) ───────────────────────────────────────────
    'flying-lessons': { type: 'silver', label: 'SILVER SERIES · 1980', body: '#6e737b', plate: '#d7dbe0', accent: '#c92f28', btn: '#3d3632', btnEdge: '#211c19', btnText: '#efeae2' },
    'hot-potatoes':   { type: 'silver', label: 'SILVER SERIES · 1980', body: '#6e737b', plate: '#d8dce0', accent: '#b7322a', btn: '#3d3632', btnEdge: '#211c19', btnText: '#efeae2' },
    'cabbage-patrol': { type: 'silver', label: 'SILVER SERIES · 1980', body: '#697078', plate: '#d6dade', accent: '#2f6b56', btn: '#3d3632', btnEdge: '#211c19', btnText: '#efeae2' },
    'octopus-ahoy':   { type: 'silver', label: 'SILVER SERIES · 1980', body: '#6f747d', plate: '#d9dde2', accent: '#2a588c', btn: '#3d3632', btnEdge: '#211c19', btnText: '#efeae2' },
    'pie-noon':       { type: 'silver', label: 'SILVER SERIES · 1980', body: '#6d7279', plate: '#d9d8d3', accent: '#9d3b2b', btn: '#3d3632', btnEdge: '#211c19', btnText: '#efeae2' },

    // ── Gold Series (1981) ─────────────────────────────────────────────
    'beaver-bridge':  { type: 'gold', label: 'GOLD SERIES · 1981', body: '#4c2620', plate: '#d8bc78', accent: '#7c2b21', btn: '#a92c24', btnEdge: '#5e140f', btnText: '#fff3e6' },
    'goats-to-bed':   { type: 'gold', label: 'GOLD SERIES · 1981', body: '#52291f', plate: '#dfc27e', accent: '#8e3d1e', btn: '#b53425', btnEdge: '#661910', btnText: '#fff5e6' },
    'mind-the-cat':   { type: 'gold', label: 'GOLD SERIES · 1981', body: '#49251f', plate: '#d9be7a', accent: '#6d4b16', btn: '#a72f24', btnEdge: '#5d160f', btnText: '#fff3e6' },

    // ── Multi Screen Clamshells (1982–1988) ────────────────────────────
    'drip-drip-duck':           { type: 'multiscreen', label: 'MULTI SCREEN · 1982', body: '#8b2421', plate: '#c9ced4', accent: '#d96923', btn: '#cf4227', btnEdge: '#7a1f10', btnText: '#fff4ec' },
    'piece-of-cake':            { type: 'multiscreen', label: 'MULTI SCREEN · 1983', body: '#27436e', plate: '#cfd4da', accent: '#e08b28', btn: '#d93829', btnEdge: '#7d1911', btnText: '#fff4ec' },
    'forty-winks':              { type: 'multiscreen', label: 'MULTI SCREEN · 1983', body: '#36584b', plate: '#ccd2cf', accent: '#d9a12b', btn: '#cf4a2b', btnEdge: '#762413', btnText: '#fff6ee' },
    'hose-there':               { type: 'multiscreen', label: 'MULTI SCREEN · 1982', body: '#7c4520', plate: '#d2cfc7', accent: '#c93625', btn: '#d94524', btnEdge: '#7a200d', btnText: '#fff5eb' },
    'bill-collector':           { type: 'multiscreen', label: 'MULTI SCREEN · 1988', body: '#2b323d', plate: '#c9ced4', accent: '#e0a92e', btn: '#d93829', btnEdge: '#7d1911', btnText: '#fff5eb' },
    'let-sleeping-bears-lie':   { type: 'multiscreen', label: 'MULTI SCREEN · 1987', body: '#5a2835', plate: '#cec9c8', accent: '#d87a2a', btn: '#cf3c27', btnEdge: '#751c10', btnText: '#fff4eb' },

    // ── Super Color Vertical (1984) ────────────────────────────────────
    'thar-she-blows':   { type: 'supercolor', label: 'SUPER COLOR · 1984', body: '#2b5973', plate: '#d5dbe0', accent: '#38bdf8', btn: '#d93829', btnEdge: '#7d1911', btnText: '#fff5ee' },
    'wild-goose-chase': { type: 'supercolor', label: 'SUPER COLOR · 1984', body: '#7a2d3a', plate: '#d7dce0', accent: '#fbbf24', btn: '#d93829', btnEdge: '#7d1911', btnText: '#fff5ee' },

    // ── Wide Screen & New Wide Screen (1981–1991) ──────────────────────
    'windfall':           { type: 'widescreen', label: 'WIDE SCREEN · 1981', body: '#8f3328', plate: '#d8d9db', accent: '#c96f24', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'honey-heist':        { type: 'widescreen', label: 'WIDE SCREEN · 1981', body: '#8d5d1a', plate: '#dcd7cc', accent: '#3b6d49', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'dandelion-drop':     { type: 'widescreen', label: 'WIDE SCREEN · 1981', body: '#2d5c48', plate: '#d8dcd9', accent: '#e09a2b', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'short-order':        { type: 'widescreen', label: 'WIDE SCREEN · 1981', body: '#7d2f2b', plate: '#ddd8ce', accent: '#2f658c', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'hippo-post':         { type: 'widescreen', label: 'WIDE SCREEN · 1982', body: '#295770', plate: '#d4dbe0', accent: '#d88829', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'flea-circus':        { type: 'widescreen', label: 'NEW WIDE · 1985',    body: '#2a6b6e', plate: '#d5dde0', accent: '#e06e32', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'jam-raid':           { type: 'widescreen', label: 'WIDE SCREEN · 1982', body: '#6e3226', plate: '#dad4c8', accent: '#d48d28', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'snow-business':      { type: 'widescreen', label: 'WIDE SCREEN · 1982', body: '#2f5b87', plate: '#dce2e8', accent: '#cf3c2d', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'free-range':         { type: 'widescreen', label: 'NEW WIDE · 1982',    body: '#2d5239', plate: '#d9dcd6', accent: '#d9982c', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'cups-and-sorcery':   { type: 'widescreen', label: 'NEW WIDE · 1991',    body: '#47306b', plate: '#dad6df', accent: '#e5a432', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'spill-the-beans':    { type: 'widescreen', label: 'NEW WIDE · 1983',    body: '#264d73', plate: '#d6dce2', accent: '#d9692b', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'bats-in-the-belfry': { type: 'widescreen', label: 'CRYSTAL WIDE · 1988', body: '#373e52', plate: '#d4d8df', accent: '#e09a32', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'pop-goes-the-weasel':{ type: 'widescreen', label: 'CRYSTAL WIDE · 1988', body: '#2b617a', plate: '#d5dde2', accent: '#e36434', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },
    'parcel-pier':        { type: 'widescreen', label: 'WIDE SCREEN · 1981', body: '#7c2b2f', plate: '#dbd6cf', accent: '#2f6885', btn: '#d43628', btnEdge: '#7d1910', btnText: '#fff4eb' },

    // ── Pocket Card Edition ────────────────────────────────────────────
    'magpies-table': { type: 'card', label: 'POCKET CASINO · LCD', body: '#1f4938', plate: '#d6c79a', accent: '#c9a342', btn: '#d6aa42', btnEdge: '#7b5d16', btnText: '#2c1e03' },
};

export function shellFor(game) {
    return SHELLS[game.id] ?? {
        type: 'widescreen',
        label: 'POCKET LCD · CLASSIC',
        body: game.plate || '#3f7f6b',
        plate: '#dedcd4',
        accent: game.plate || '#3f7f6b',
        btn: '#d43628',
        btnEdge: '#7d1910',
        btnText: '#fff4eb',
    };
}
