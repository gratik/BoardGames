// The looks of the modern games (and, from ../traditional, of the newer traditional ones), one module a game. Each says how its board and pieces are built:
//   build(B, scene, mats, state)            → the board, as buildBoard returns it
//   piece(factory, piece, owner, variant)   → a piece node, or null for nothing
//   variant(state, i, piece)                → what a piece's look depends on beyond its type (a string)
//   movement   pieces slide from cell to cell (rather than drop in and lift off)
//   lastMove   'tile' or 'ring' to show the last move; leave out for none
//   mark(renderer, i, state)                → marks a cell that can be clicked (a dot unless given)
//   invite(renderer, i, state)              → marks a cell a turn can start from (nothing unless given)
//   place(renderer, state)               → sets the board out at once, for a game that draws its own pieces (in the board's root)
//   grab(renderer)                       → takes hold of something to drag: { move(), end() }, or null when there is nothing there
//   sync(renderer, state, next)             → animates a change itself and returns true, or false for the usual way
// Adding a game here is all the 3D board needs: boards.js, pieces.js and pieceVariants.js look it up.

import { MOVEMENT_GAMES, LAST_MOVE_TILES, LAST_MOVE_RINGS } from '../palette.js';
import highstead from './highstead.js';
import { TRADITIONAL } from '../traditional/index.js';
import cornerstones from './cornerstones.js';
import underTheLog from './underTheLog.js';
import dameo from './dameo.js';
import tumbleweed from './tumbleweed.js';
import arimaa from './arimaa.js';
import homeworlds from './homeworlds.js';
import motley from './motley.js';
import smallholding from './smallholding.js';
import tilewright from './tilewright.js';
import tileRummy from './tileRummy.js';
import laidRummy from './laidRummy.js';
import wordweave from './wordweave.js';
import whispers from './whispers.js';
import sneezingDragons from './sneezingDragons.js';
import picnic from './picnic.js';
import lapidary from './lapidary.js';
import lastMarble from './lastMarble.js';
import pennyDrops from './pennyDrops.js';
import echoCave from './echoCave.js';
import koiKoi from './koiKoi.js';
import hanahuda from './hanahuda.js';
import kalik from './kalik.js';
import tika from './tika.js';
import lafo from './lafo.js';
import faceFacts from './faceFacts.js';
import clatter from './clatter.js';
import mindTheTeeth from './mindTheTeeth.js';
import grumpyDonkey from './grumpyDonkey.js';
import rattletrap from './rattletrap.js';
import marketTown from './marketTown.js';
import trenteEtQuarante from './trenteEtQuarante.js';
import branchLines from './branchLines.js';
import firebreak from './firebreak.js';
import landfall from './landfall.js';
import continents from './continents.js';
import orchardEcho from './orchardEcho.js';
import blackthornManor from './blackthornManor.js';
import muddle from './muddle.js';

export const MODERN = {
    ...TRADITIONAL,
    Highstead: highstead,
    Cornerstones: cornerstones,
    UnderTheLog: underTheLog,
    Dameo: dameo,
    Tumbleweed: tumbleweed,
    Arimaa: arimaa,
    Homeworlds: homeworlds,
    Motley: motley,
    Smallholding: smallholding,
    Tilewright: tilewright,
    TileRummy: tileRummy,
    Okey101: laidRummy,
    RemiEtalat: laidRummy,
    Wordweave: wordweave,
    Whispers: whispers,
    SneezingDragons: sneezingDragons,
    Picnic: picnic,
    Lapidary: lapidary,
    LastMarble: lastMarble,
    PennyDrops: pennyDrops,
    EchoCave: echoCave,
    KoiKoi: koiKoi,
    Hanahuda: hanahuda,
    Kalik: kalik,
    Tika: tika,
    Lafo: lafo,
    FaceFacts: faceFacts,
    Clatter: clatter,
    MindTheTeeth: mindTheTeeth,
    GrumpyDonkey: grumpyDonkey,
    Rattletrap: rattletrap,
    MarketTown: marketTown,
    TrenteEtQuarante: trenteEtQuarante,
    BranchLines: branchLines,
    Firebreak: firebreak,
    Landfall: landfall,
    Continents: continents,
    OrchardEcho: orchardEcho,
    BlackthornManor: blackthornManor,
    Muddle: muddle,
};

for (const [game, m] of Object.entries(MODERN)) {
    if (m.movement) MOVEMENT_GAMES.add(game);
    if (m.lastMove === 'tile') LAST_MOVE_TILES.add(game);
    if (m.lastMove === 'ring') LAST_MOVE_RINGS.add(game);
}
