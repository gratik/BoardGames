// The newer traditional games' looks, one module a game (or a family). Each has the parts ../modern/index.js lists,
// which adds these to its own table: adding a game here is all the 3D board needs.

import dara from './dara.js';
import zamma from './zamma.js';

export const TRADITIONAL = {
    Dara: dara,
    Zamma: zamma,
};
