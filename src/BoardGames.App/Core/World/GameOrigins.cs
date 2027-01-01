using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.World;

/// <summary>
/// Where a game comes from and when, for the world map and the timeline.
/// </summary>
/// <param name="Game">The game.</param>
/// <param name="Variant">A rules variant that has its own home (Oware in Mancala, Russian draughts), or null for the game as a whole.</param>
/// <param name="Place">Where it comes from, in words, as the world tour gives it.</param>
/// <param name="When">When, in words: "About 2600 BCE", "1904", "Traditional".</param>
/// <param name="Year">The year it was made or first recorded (negative for BCE), or null when nobody knows. Approximate unless <paramref name="Exact"/>.</param>
/// <param name="From">The countries it comes from (ISO 3166-1 alpha-2). Empty for games played everywhere, or made for this collection.</param>
/// <param name="PlayedIn">Where it is traditionally played, its home countries included. Global spread (chess, Klondike) isn't counted.</param>
/// <param name="Exact">Whether <paramref name="Year"/> is a known year rather than an estimate.</param>
/// <param name="Family">For games made for this collection in the style of an older game: the year and countries are the family's.</param>
public sealed record GameOrigin(GameType Game, string? Variant, string Place, string When, int? Year, string[] From, string[] PlayedIn, bool Exact = false, bool Family = false);

/// <summary>Every game's origin. The world tour's place and date lines are the source of the words; years and countries follow them.</summary>
public static class GameOrigins
{
    private static GameOrigin O(GameType g, string place, string when, int? year, string from, string? played = null, bool exact = false, string? variant = null, bool family = false) =>
        new(g, variant, place, when, year, Codes(from), Codes(played ?? from).Union(Codes(from)).ToArray(), exact, family);

    private static string[] Codes(string s) => s.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);

    public static readonly IReadOnlyList<GameOrigin> All =
    [
        // The Nile and Mesopotamia
        O(GameType.Senet, "Egypt", "From about 3000 BCE", -3000, "EG"),
        O(GameType.Ur, "Mesopotamia (Iraq)", "About 2600 BCE", -2600, "IQ"),
        O(GameType.Backgammon, "Persia to England", "Tables games since antiquity", 500, "IR", "IR TR GR CY LB SY IL EG IT GB US"),
        O(GameType.Backgammon, "Persia and the Caucasus", "Traditional; Wizarishn i Chatrang (c. 6th c.)", 600, "IR", "IR AZ AM GE RU UA KZ UZ TJ TM KG AF", variant: "Nard (Long Nardy)"),
        O(GameType.Backgammon, "Greece and Cyprus", "Traditional", null, "GR", "GR CY", variant: "Plakoto"),
        O(GameType.Backgammon, "Greece and Cyprus", "Traditional", null, "GR", "GR CY", variant: "Fevga"),
        O(GameType.Alquerque, "The Arab world and Spain", "By the 900s", 950, "ES", "ES MA EG"),

        // Africa
        O(GameType.Mancala, "United States (Kalah), from Africa's sowing games", "1940s", 1940, "US"),
        O(GameType.Mancala, "Ghana and West Africa", "Traditional; seen on the Gambia by 1623", 1623, "GH", "GH CI TG BJ NG BF ML SN GM SL LR GN CM AG BB CV GW ST", variant: "Oware"),
        O(GameType.Mancala, "Malaysia, Indonesia and the Philippines", "Traditional; described in Malaya in 1900", 1900, "MY ID PH", "MY ID PH BN SG", variant: "Congkak / Sungka"),
        O(GameType.Mancala, "The Fang and Beti peoples of Central Africa", "Traditional; stories recorded in 1907", 1907, "GA CM GQ", "GA CM GQ CG CD", variant: "Songo"),
        O(GameType.Mancala, "The Maldives", "Traditional; boards pictured in 1894", 1894, "MV", variant: "Ohvalhu"),
        O(GameType.Mancala, "South Sudan and Ethiopia (the Anuak)", "Traditional; documented by 1952", 1952, "SS ET", variant: "Anywoli"),
        O(GameType.Bao, "East Africa", "Traditional; in a poem of the 1820s", 1825, "TZ KE", "TZ KE KM MW CD"),
        O(GameType.Omweso, "Uganda", "Traditional; described by 1888", 1888, "UG"),
        O(GameType.Omweso, "Rwanda and Burundi", "Traditional; described in 1903", 1903, "RW BI", variant: "Igisoro (Rwanda and Burundi)"),
        O(GameType.Omweso, "Namibia", "Traditional; described in 1855", 1855, "NA", variant: "Owela (Namibia)"),
        O(GameType.Omweso, "Zimbabwe", "Traditional; described in 1964", 1964, "ZW", variant: "Tsoro (Zimbabwe)"),
        O(GameType.Omweso, "Mozambique", "1890s", 1898, "MZ", variant: "Tchouba (Mozambique)"),
        O(GameType.Omweso, "DR Congo", "Newer; described in 1952", 1952, "CD", "CD CF", exact: true, variant: "Mangola (DR Congo and the Central African Republic)"),
        O(GameType.Omweso, "Zambia and Malawi (the Angoni)", "Recorded in 1913", 1913, "ZM MW", variant: "Nsolo (Zambia and Malawi)"),
        O(GameType.Morabaraba, "South Africa", "Traditional; recorded in print 1953", 1953, "ZA", "ZA LS BW SZ"),
        O(GameType.Yote, "West Africa", "Recorded by 1955", 1955, "SN", "SN GM"),
        O(GameType.Fanorona, "Madagascar", "Traditional; described in 1886", 1886, "MG", exact: true),

        // South and Central Asia
        O(GameType.Pachisi, "India", "By the 1500s", 1550, "IN", "IN PK BD"),
        O(GameType.SnakesAndLadders, "India", "Boards survive from about 1780", 1780, "IN"),
        O(GameType.BaghChal, "Nepal", "Traditional", null, "NP"),
        O(GameType.AaduPuli, "South India", "Played by about the 1500s", 1500, "IN"),
        O(GameType.Carrom, "India", "By the early 1900s", 1900, "IN", "IN PK BD LK NP"),
        O(GameType.ToguzKorgool, "Kyrgyzstan and Kazakhstan", "Traditional; described in 1906", 1906, "KG KZ", exact: true),

        // East Asia
        O(GameType.Go, "China", "Over 2,500 years", -500, "CN", "CN KR KP JP TW"),
        O(GameType.Xiangqi, "China", "Its present form about 1,000 years ago", 1000, "CN", "CN TW VN SG MY"),
        O(GameType.Mahjong, "China", "1870s", 1870, "CN", "CN TW SG MY"),
        O(GameType.Chamgonu, "Korea", "Traditional; Mulbo 1802", 1802, "KR", "KR KP"),
        O(GameType.Janggi, "Korea", "From Xiangqi; Goryeosa 1451", 1451, "KR", "KR KP"),
        O(GameType.Shogi, "Japan", "Drops by the 1500s", 1550, "JP"),
        O(GameType.KoiKoi, "Japan", "Flower cards by 1816", 1816, "JP"),
        O(GameType.HasamiShogi, "Japan", "Edo period; documented by 1952", 1952, "JP"),
        O(GameType.Gomoku, "Japan", "Named in the late 1800s", 1890, "JP"),
        O(GameType.Surakarta, "Java, Indonesia", "First published in 1970", 1970, "ID"),
        O(GameType.MakYek, "Thailand", "Traditional; described in 1839", 1839, "TH", exact: true),

        // The Pacific and the Americas
        O(GameType.Hanahuda, "Palau", "Traditional", null, "PW"),
        O(GameType.Lafo, "Fiji, Tonga and Samoa", "By 1809", 1809, "FJ TO WS", played: "TV SB"),
        O(GameType.Konane, "Hawaiʻi", "Old; first described in 1779", 1779, "US", exact: true),
        O(GameType.MuTorere, "Aotearoa New Zealand", "Traditional", 1925, "NZ"),
        O(GameType.LiarsDice, "The Andes", "Said to be 1500s", 1550, "PE BO CL", "PE BO CL EC"),
        O(GameType.Kolowis, "Zuni Pueblo, New Mexico", "Recorded about 1900", 1900, "US"),
        O(GameType.Camelot, "Salem, Massachusetts", "1887, and 1930", 1887, "US", exact: true),
        O(GameType.LandlordsGame, "Maryland, United States", "1904", 1904, "US", exact: true),
        O(GameType.Puluc, "Guatemala and Belize (the Maya)", "Traditional; described in 1906", 1906, "GT BZ", exact: true),
        O(GameType.Patolli, "Mexico (the Aztecs)", "Before 1500", 1400, "MX"),

        // Europe
        O(GameType.Hnefatafl, "Scandinavia", "From about 400 CE", 400, "NO SE DK", "NO SE DK IS FI GB IE"),
        O(GameType.Hnefatafl, "Ireland", "Named in medieval poems", 1000, "IE", variant: "Brandubh 7×7"),
        O(GameType.NineMensMorris, "Rome to medieval England", "Over 2,000 years", -100, "IT", "IT GB IE FR DE NL BE AT CH DK SE NO ES"),
        O(GameType.Concentration, "Britain", "Early 1900s", 1900, "GB"),
        O(GameType.PegSolitaire, "France", "1697", 1697, "FR", exact: true),
        O(GameType.TrenteEtQuarante, "France", "By 1694", 1694, "FR", played: "MC IT"),
        O(GameType.Farkle, "France and North America", "1700s", 1750, "FR US", "FR US CA"),
        O(GameType.ShutTheBox, "England", "Pubs of the 1960s", 1960, "GB", "GB FR US"),
        O(GameType.LAttaque, "France", "1909", 1909, "FR", exact: true),
        O(GameType.Outbreak, "Britain", "1988", 1988, "GB", exact: true, family: true),
        O(GameType.Threeways, "Netherlands", "1979", 1979, "NL", exact: true, family: true),
        O(GameType.FoxAndGeese, "Northern Europe", "Medieval", 1300, "IS", "IS NO SE DK GB DE"),
        O(GameType.Chess, "India to Europe", "From the 500s", 550, "IN", "IN IR"),
        O(GameType.Draughts, "Medieval Europe", "From about the 1100s", 1100, "FR", "FR ES IT DE"),
        O(GameType.Draughts, "Britain and the United States", "English rule book 1756", 1756, "GB US", exact: true, variant: "English / American"),
        O(GameType.Draughts, "The Netherlands and France", "By about 1700", 1700, "NL FR", "NL FR BE PL SN ML CM CI SR", variant: "International (10×10)"),
        O(GameType.Draughts, "Brazil", "About 1900", 1900, "BR", variant: "Brazilian"),
        O(GameType.Draughts, "Russia", "Official rules 1884", 1884, "RU", "RU UA BY KZ MH KI NR TV FM", exact: true, variant: "Russian"),
        O(GameType.Draughts, "United States", "Organized from the 1930s; APCA 1961", 1961, "US", exact: true, variant: "Pool checkers"),
        O(GameType.Lasca, "Germany", "1911", 1911, "DE", exact: true),
        O(GameType.Goose, "Italy", "1500s", 1580, "IT", "IT ES FR NL"),
        O(GameType.Dominoes, "Italy and France", "1700s", 1750, "IT FR", "IT FR ES CU DO VE PA CO MX JM TT BS HT GD KN LC VC DM GY HN NI SV CR MU SC"),
        O(GameType.Ludo, "England", "1896", 1896, "GB", exact: true),
        O(GameType.Othello, "London", "1880s", 1883, "GB", "GB JP"),
        O(GameType.HareAndHounds, "France", "1800s", 1850, "FR"),

        O(GameType.Shatranj, "Persia and Baghdad", "From about 600", 600, "IR", "IR IQ"),
        O(GameType.Makruk, "Thailand", "Traditional; documented by 1839", 1839, "TH"),
        O(GameType.Makruk, "Cambodia", "By the 1100s", 1150, "KH", variant: "Ouk Chatrang (Cambodia)"),
        O(GameType.Senterej, "Ethiopia and Eritrea", "By the 1500s", 1520, "ET", "ET ER"),
        O(GameType.Shatar, "Mongolia", "Traditional; documented by 1913", 1913, "MN"),
        O(GameType.Sittuyin, "Myanmar", "Old; described in 1795", 1795, "MM", exact: true),
        O(GameType.Shax, "Somalia and Djibouti", "Traditional; described in 1912", 1912, "SO DJ"),
        O(GameType.Dara, "Nigeria, Niger and Burkina Faso", "By the 1800s", 1850, "NG NE", "NG NE BF TD"),
        O(GameType.Dara, "Sudan (the Baggara)", "Recorded in 1925", 1925, "SD", variant: "Dala (Sudan)"),
        O(GameType.Kharbga, "Tunisia, Libya and Algeria", "Traditional", 1944, "TN LY DZ"),
        O(GameType.Zamma, "Mauritania", "Recorded by 1952", 1952, "MR"),
        O(GameType.Sueca, "Portugal", "Traditional", null, "PT", "PT BR AO MZ"),
        O(GameType.Mus, "Basque Country, Spain", "In a dictionary of 1745", 1745, "ES", "ES"),
        O(GameType.Truco, "Argentina", "1800s Río de la Plata", 1850, "AR", "AR"),
        O(GameType.Botifarra, "Catalonia", "1940s", 1940, "ES", "ES AD"),
        O(GameType.Kwin, "Papua New Guinea", "Traditional", null, "PG"),
        O(GameType.Truco, "Paraguay", "Traditional", null, "PY", variant: "Paraguay, with Flor (to 20)"),
        O(GameType.Konter, "Luxembourg", "Traditional", null, "LU"),
        O(GameType.Tarneeb, "The Levant", "Early 1700s", 1720, "SY LB JO PS", "SY LB JO PS"),
        O(GameType.Briscola, "Italy", "Early 1800s", 1825, "IT", "IT SM VA MT SI HR ME"),
        O(GameType.Zole, "Latvia", "By the 1900s", 1900, "LV"),
        O(GameType.Skat, "Altenburg, Germany", "1810s", 1813, "DE"),
        O(GameType.Marias, "Czechia and Slovakia", "Early 1800s", 1820, "CZ SK"),
        O(GameType.Jass, "Switzerland", "1796", 1796, "CH", played: "LI"),
        O(GameType.FiveHundred, "United States", "Around 1904", 1904, "US", played: "AU NZ"),
        O(GameType.Tarok, "Slovenia", "1700s", 1750, "SI"),
        O(GameType.Scopa, "Naples, Italy", "1700s", 1750, "IT"),
        O(GameType.Scopa, "Spain", "1800s", 1850, "ES", played: "AR UY CL", variant: "Escoba, to 21"),
        O(GameType.Chkobba, "Tunisia", "1800s", 1880, "TN", played: "DZ"),
        O(GameType.Tika, "Vanuatu", "Traditional; described in 1891", 1891, "VU"),
        O(GameType.Kalik, "Timor-Leste", "Traditional", null, "TL"),
        O(GameType.PiDeng, "Laos (by its name)", "Family tradition", null, "LA"),
        O(GameType.Casino, "England", "1797", 1797, "GB", played: "US"),
        O(GameType.Casino, "Samoa", "1900s", 1900, "WS", variant: "Suipi, one deal each"),
        O(GameType.Durak, "Russia", "1700s", 1780, "RU", played: "UA BY LT EE LV MD"),
        O(GameType.Zsir, "Hungary", "1900s", 1900, "HU"),
        O(GameType.Zsir, "Czechia and Slovakia", "1900s", 1900, "CZ SK", variant: "Sedma, to 5"),
        O(GameType.Murlan, "Albania", "1900s", null, "AL"),
        O(GameType.TienLen, "Vietnam", "Popularized 1980s", 1980, "VN"),
        O(GameType.DouDizhu, "Hubei, China", "1900s", 1950, "CN"),
        O(GameType.YutNori, "Korea", "Before 1400", 1300, "KR KP"),
        O(GameType.Sho, "Tibet and Bhutan", "Traditional", null, "CN BT"),
        O(GameType.Tab, "Egypt and the Arab world", "By 1694", 1694, "EG"),
        O(GameType.Okey, "Turkey", "1900s", 1950, "TR"),
        O(GameType.Remi, "Romania", "1900s", 1950, "RO"),
        O(GameType.Okey101, "Turkey", "1990s", 1990, "TR"),
        O(GameType.RemiEtalat, "Romania", "1940s", 1945, "RO"),
        // Pen and paper
        O(GameType.TicTacToe, "Everywhere", "In print by 1858", 1858, ""),
        O(GameType.UltimateTicTacToe, "Classrooms and the internet", "Spread in 2013", 2013, "US", exact: true),
        O(GameType.Sprouts, "Cambridge, England", "1967", 1967, "GB", exact: true),
        O(GameType.Nim, "Cambridge, Massachusetts", "1901", 1901, "US", exact: true),
        O(GameType.DotsAndBoxes, "France", "1889", 1889, "FR", exact: true),
        O(GameType.Battleship, "Pencil and paper", "Early 1900s", 1910, ""),
        O(GameType.CodeBreaker, "Pencil and paper", "MOO on Titan by 1968", 1968, ""),

        // Patience
        O(GameType.Pyramid, "A pack of cards", "Rules in print by 1949", 1949, ""),
        O(GameType.Golf, "A pack of cards", "In print by 1905", 1905, ""),
        O(GameType.Klondike, "United States", "1907", 1907, "US", exact: true),
        O(GameType.Spider, "United States", "1949", 1949, "US", exact: true),
        O(GameType.FreeCell, "United States", "1978", 1978, "US", exact: true),

        // Modern inventions
        O(GameType.Minesweeper, "United States", "1980s; Windows from 1990", 1985, "US"),
        O(GameType.EchoCave, "United Kingdom", "1976", 1976, "GB", exact: true, family: true),
        O(GameType.Nonogram, "Japan", "1987", 1987, "JP", exact: true),
        O(GameType.LetterMaze, "United States", "1970s", 1972, "US", exact: true, family: true),
        O(GameType.Shires, "Germany", "2000", 2000, "DE", exact: true, family: true),
        O(GameType.Timberstack, "Britain", "1983", 1983, "GB", exact: true, family: true),
        O(GameType.SwingsAndRoundabouts, "United States", "1860 and 1960", 1860, "US", exact: true, family: true),
        O(GameType.SixFeathers, "Canada", "1979", 1979, "CA", exact: true, family: true),
        O(GameType.KnowYourOnions, "United States", "1995", 1995, "US", exact: true, family: true),
        O(GameType.Goofspiel, "Princeton, New Jersey", "1930s", 1935, "US"),
        O(GameType.Yacht, "United States", "1938", 1938, "US", exact: true),
        O(GameType.MahjongSolitaire, "United States", "1981", 1981, "US", exact: true),
        O(GameType.ChineseCheckers, "Germany", "1892", 1892, "DE", exact: true),
        O(GameType.Hex, "Denmark and the United States", "1942", 1942, "DK US", exact: true),
        O(GameType.Whist, "England", "1700s", 1700, "GB"),
        O(GameType.Spades, "United States", "1930s", 1937, "US"),
        O(GameType.Belot, "Bulgaria", "1900s; French Belote rules 1921", 1921, "BG", "BG MK HR RS BA ME"),
        O(GameType.Baloot, "Saudi Arabia", "1920s–1930s", 1925, "SA", "SA AE BH KW QA OM YE"),
        O(GameType.Hearts, "United States", "1880s", 1885, "US"),
        O(GameType.Cribbage, "England", "1600s", 1630, "GB"),
        O(GameType.GinRummy, "United States", "1909", 1909, "US", exact: true),
        O(GameType.CrazyEights, "United States", "1930s", 1935, "US"),
        O(GameType.Pegbridge, "United States", "1962", 1962, "US", exact: true, family: true),
        O(GameType.Y, "United States", "1953", 1953, "US", exact: true),
        O(GameType.Focus, "New York", "1963", 1963, "US", exact: true),
        O(GameType.LinesOfAction, "United States", "1960s", 1969, "US"),
        O(GameType.ConnectFour, "United States", "1970s", 1974, "US"),
        O(GameType.Fourfold, "Switzerland", "1991", 1991, "CH", exact: true, family: true),
        O(GameType.Hedgerow, "Italy", "1997", 1997, "IT", exact: true, family: true),
        O(GameType.Amazons, "Argentina", "1988", 1988, "AR", exact: true),
        O(GameType.Breakthrough, "United States", "2000", 2000, "US", exact: true),
        O(GameType.Overboard, "France", "1987", 1987, "FR", exact: true, family: true),
        O(GameType.Highstead, "Canada", "2004", 2004, "CA", exact: true, family: true),
        O(GameType.Cornerstones, "France", "2000", 2000, "FR", exact: true, family: true),
        O(GameType.UnderTheLog, "England", "2001", 2001, "GB", exact: true, family: true),
        O(GameType.Dameo, "Netherlands", "2000", 2000, "NL", exact: true),
        O(GameType.Tumbleweed, "Poland", "2020", 2020, "PL", exact: true),
        O(GameType.Arimaa, "United States", "2002", 2002, "US", exact: true),
        O(GameType.Homeworlds, "United States", "2001", 2001, "US"),
        O(GameType.Motley, "United States", "2006", 2006, "US", exact: true, family: true),
        O(GameType.Smallholding, "France", "2016", 2016, "FR", exact: true, family: true),
        O(GameType.Tilewright, "Germany", "2017", 2017, "DE", exact: true, family: true),
        O(GameType.TileRummy, "Israel", "1950s", 1950, "IL", family: true),
        O(GameType.Wordweave, "United States", "1931", 1931, "US", family: true),
        O(GameType.Whispers, "Japan", "2012", 2012, "JP", exact: true, family: true),
        O(GameType.SneezingDragons, "United States", "2015", 2015, "US", exact: true, family: true),
        O(GameType.Picnic, "Australia", "2013", 2013, "AU", exact: true, family: true),
        O(GameType.Lapidary, "France", "2014", 2014, "FR", exact: true, family: true),
        O(GameType.Rattletrap, "United States", "1963", 1963, "US", exact: true, family: true),
        O(GameType.Clatter, "United States", "1967", 1967, "US", exact: true, family: true),
        O(GameType.GrumpyDonkey, "United States", "1970", 1970, "US", exact: true, family: true),
        O(GameType.PennyDrops, "United States", "1970", 1970, "US", exact: true, family: true),
        O(GameType.LastMarble, "United States", "1971", 1971, "US", exact: true, family: true),
        O(GameType.MindTheTeeth, "United States", "1975", 1975, "US", exact: true, family: true),
        O(GameType.FaceFacts, "Israel", "1979", 1979, "IL", exact: true, family: true),
        O(GameType.MarketTown, "United States", "2008", 2008, "US", exact: true, family: true),
        O(GameType.BranchLines, "United States", "2004", 2004, "US", exact: true, family: true),
        O(GameType.Firebreak, "United States", "2008", 2008, "US", exact: true, family: true),
        O(GameType.Landfall, "Germany", "1995", 1995, "DE", exact: true, family: true),
        O(GameType.Continents, "France", "1957", 1957, "FR", exact: true, family: true),
        O(GameType.OrchardEcho, "Czech Republic", "2015", 2015, "CZ", exact: true, family: true),
        O(GameType.BlackthornManor, "United Kingdom", "1949", 1949, "GB", exact: true, family: true),
        O(GameType.Muddle, "United Kingdom", "1977", 1977, "GB", exact: true, family: true),
        O(GameType.TakeTheBrain, "Family board game", "1970s", 1975, ""),
        O(GameType.RainbowTrail, "Made for this collection", "New", 2026, "", exact: true),
        O(GameType.Knockabout, "Made for this collection", "New", 2026, "", exact: true),
        O(GameType.Knockabout, "Kiribati", "Described in 2011", 2011, "KI", "KI NR TV", variant: "Island partners (Kiribati)"),
        O(GameType.TurnToStone, "Invented for this collection", "Christmas Eve 2026", 2026, "", exact: true),
    ];

    /// <summary>The origins recorded for a game: the game as a whole first, then any variants with their own home.</summary>
    public static IEnumerable<GameOrigin> Of(GameType game) => All.Where(o => o.Game == game);

    /// <summary>
    /// The countries with at least one game, and which games: by where games come from, or, with
    /// <paramref name="playedIn"/>, by where they are traditionally played as well.
    /// </summary>
    public static Dictionary<string, List<GameOrigin>> ByCountry(bool playedIn)
    {
        var map = new Dictionary<string, List<GameOrigin>>();
        foreach (var o in All)
            foreach (var code in playedIn ? o.PlayedIn : o.From)
            {
                if (!map.TryGetValue(code, out var list)) map[code] = list = [];
                list.Add(o);
            }
        return map;
    }

    /// <summary>The countries (not territories) with no game yet.</summary>
    /// <summary>How many sovereign countries have a game played there.</summary>
    public static int CoveredCount()
    {
        var by = ByCountry(playedIn: true);
        return Countries.Sovereign.Count(c => by.ContainsKey(c.Code));
    }

    public static IReadOnlyList<Country> Missing(bool playedIn)
    {
        var covered = ByCountry(playedIn);
        return Countries.Sovereign.Where(c => !covered.ContainsKey(c.Code)).ToList();
    }
}
