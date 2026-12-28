// Which games get which marker styles, and the marker colour palettes (COLOURS holds the active one).

export const MOVEMENT_GAMES = new Set(['Konter', 'Botifarra', 'Kwin', 'Remi', 'Okey', 'Tab', 'Sho', 'YutNori', 'DouDizhu', 'TienLen', 'Murlan', 'Zsir', 'Durak', 'Casino', 'PiDeng', 'Chkobba', 'Scopa', 'Tarok', 'FiveHundred', 'Jass', 'Marias', 'Skat', 'Zole', 'Briscola', 'Tarneeb', 'Sueca', 'Shax', 'Sittuyin', 'Shatar', 'Senterej', 'Makruk', 'Shatranj', 'Chess', 'Klondike', 'FreeCell', 'Spider', 'Pyramid', 'Golf', 'CrazyEights', 'GinRummy', 'Cribbage', 'Hearts', 'Whist', 'Spades', 'Baloot', 'Belot', 'Mahjong', 'MahjongSolitaire', 'PegSolitaire', 'Draughts', 'Lasca', 'Focus', 'Hedgerow', 'Camelot', 'Outbreak', 'LAttaque', 'Overboard', 'Breakthrough', 'TakeTheBrain', 'NineMensMorris', 'Morabaraba', 'Chamgonu', 'Hnefatafl', 'ChineseCheckers', 'Xiangqi', 'Janggi', 'FoxAndGeese', 'BaghChal', 'AaduPuli', 'HareAndHounds', 'Alquerque', 'Kolowis', 'Konane', 'Fanorona', 'LinesOfAction', 'Shogi', 'Bao', 'Omweso', 'Surakarta', 'Amazons', 'MuTorere', 'HasamiShogi', 'MakYek', 'Yote', 'Dominoes']);
export const STONE_GAMES = new Set(['Go', 'Gomoku', 'Y']);
export const LINE_GAMES = new Set(['TicTacToe', 'UltimateTicTacToe', 'ConnectFour', 'Gomoku']);
/** Games whose captured pieces are set out in trays beside the board. */
export const CAPTURE_GAMES = new Set(['Kharbga', 'Zamma', 'Dara', 'Shax', 'Sittuyin', 'Shatar', 'Senterej', 'Makruk', 'Shatranj', 'Draughts', 'Camelot', 'Overboard', 'TakeTheBrain', 'Chess', 'Breakthrough', 'Hnefatafl', 'Xiangqi', 'Janggi', 'FoxAndGeese', 'Alquerque', 'Kolowis', 'Fanorona', 'LinesOfAction', 'Surakarta', 'HasamiShogi', 'MakYek']);
/** Last move: a tinted square under the piece on chequered boards, a ring around it elsewhere. */
export const LAST_MOVE_TILES = new Set(['Sittuyin', 'Shatar', 'Senterej', 'Makruk', 'Shatranj', 'Chess', 'Draughts', 'Lasca', 'Focus', 'Hedgerow', 'Camelot', 'Outbreak', 'LAttaque', 'Breakthrough', 'TakeTheBrain', 'Hnefatafl', 'Othello', 'TicTacToe', 'Shogi', 'Amazons', 'HasamiShogi', 'MakYek']);
export const LAST_MOVE_RINGS = new Set(['Shax', 'Gomoku', 'UltimateTicTacToe', 'Go', 'Hex', 'Y', 'Threeways', 'Pegbridge', 'NineMensMorris', 'Morabaraba', 'Chamgonu', 'ChineseCheckers', 'ConnectFour', 'Xiangqi', 'Janggi', 'Ur', 'Puluc', 'Senet', 'FoxAndGeese', 'BaghChal', 'AaduPuli', 'HareAndHounds', 'Alquerque', 'Kolowis', 'Konane', 'Fanorona', 'LinesOfAction', 'Patolli', 'Surakarta', 'MuTorere', 'Yote']);
export const GHOST_GAMES = new Set(['TicTacToe', 'UltimateTicTacToe', 'Gomoku', 'ConnectFour', 'Othello', 'Hex', 'Y', 'Threeways', 'DotsAndBoxes', 'Go']);

/** Places earned as rewards: whose surroundings each one borrows. */
export const PLACES = { garden: 'Go', longhall: 'Hnefatafl', neon: 'TicTacToe', mountain: 'BaghChal' };

// Marker colours for each palette (graphics setting); COLOURS holds the active one.
export const PALETTES = {
    standard: {
        valid: '#4ade80', capture: '#f87171', selected: '#facc15', hint: '#818cf8', lastMove: '#fbbf24', fork: '#ffe066',
        block: '#64b5f6', draw: '#bdbdbd', focus: '#a5b4fc', win: '#fde047', submit: '#22c55e', target: '#ef4444',
    },
    // Okabe–Ito: distinguishable with red-green and blue-yellow colour blindness.
    colourBlind: {
        valid: '#56b4e9', capture: '#d55e00', selected: '#f0e442', hint: '#cc79a7', lastMove: '#e69f00', fork: '#f0e442',
        block: '#0072b2', draw: '#bbbbbb', focus: '#ffffff', win: '#f0e442', submit: '#009e73', target: '#d55e00',
    },
    highContrast: {
        valid: '#00ffff', capture: '#ff00ff', selected: '#ffff00', hint: '#ffffff', lastMove: '#ff8800', fork: '#ffff00',
        block: '#00aaff', draw: '#ffffff', focus: '#ffffff', win: '#ffff00', submit: '#00ff66', target: '#ff00ff',
    },
};

export const COLOURS = {
    valid: '#4ade80',
    capture: '#f87171',
    selected: '#facc15',
    hint: '#818cf8',
    lastMove: '#fbbf24',
    fork: '#ffe066',
    block: '#64b5f6',
    draw: '#bdbdbd',
    focus: '#a5b4fc',
    win: '#fde047',
    submit: '#22c55e',
    target: '#ef4444',
};
