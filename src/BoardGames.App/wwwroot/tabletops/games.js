// The tabletops that can be played. The start screen has its own list of them, in
// Core/Handhelds/HandheldCatalog.cs; HandheldCatalogTests checks that the two agree.
import lanternDeep from './games/lantern-deep.js';
import frostWatch from './games/frost-watch.js';

export const GAMES = [lanternDeep, frostWatch];
