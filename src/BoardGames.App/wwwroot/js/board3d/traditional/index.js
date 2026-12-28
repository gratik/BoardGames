// The newer traditional games' looks, one module a game (or a family). Each has the parts ../modern/index.js lists,
// which adds these to its own table: adding a game here is all the 3D board needs.

import truco from './truco.js';
import mus from './mus.js';
import dara from './dara.js';
import kharbga from './kharbga.js';
import zamma from './zamma.js';
import * as tricks from './trickGames.js';
import * as tables from './tableGames.js';
import * as rummies from './tileRummies.js';
import * as races from './raceTracks.js';

export const TRADITIONAL = {
    Mus: mus,
    Truco: truco,
    Dara: dara,
    Kharbga: kharbga,
    Zamma: zamma,
    Sueca: tricks.sueca,
    Konter: tricks.konter,
    Botifarra: tricks.botifarra,
    Kwin: tricks.kwin,
    Tarneeb: tricks.tarneeb,
    Briscola: tricks.briscola,
    Zole: tricks.zole,
    Skat: tricks.skat,
    Marias: tricks.marias,
    Jass: tricks.jass,
    FiveHundred: tricks.fiveHundred,
    Tarok: tricks.tarok,
    Scopa: tables.scopa,
    Chkobba: tables.chkobba,
    Casino: tables.casino,
    PiDeng: tables.piDeng,
    Durak: tables.durak,
    Zsir: tables.zsir,
    Murlan: tables.murlan,
    TienLen: tables.tienLen,
    DouDizhu: tables.douDizhu,
    YutNori: races.yutNori,
    Sho: races.sho,
    Tab: races.tab,
    Okey: rummies.okey,
    Remi: rummies.remi,
};
