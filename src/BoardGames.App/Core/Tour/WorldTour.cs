using BoardGames.App.Core.Models;
using BoardGames.App.Core.Progress;

namespace BoardGames.App.Core.Tour;

/// <summary>One game on the world tour, with where and when it comes from.</summary>
/// <param name="Game">The game played at this stop.</param>
/// <param name="Place">Where it comes from.</param>
/// <param name="Era">When, as far as anyone knows.</param>
/// <param name="Story">A sentence or two of history for the stop's card.</param>
public sealed record TourStop(GameType Game, string Place, string Era, string Story);

/// <summary>A leg of the tour: a part of the world and its games, in the order they are suggested.</summary>
public sealed record TourRegion(string Id, string Name, string Icon, string Blurb, IReadOnlyList<TourStop> Stops);

/// <summary>
/// The world tour: every game in <see cref="GameCatalog"/>, grouped by where it comes from. A stop is
/// cleared by winning its game once (against the computer or online, at any level), and a region opens
/// once <see cref="WinsToAdvance"/> stops in the region before it are cleared. The tour never locks a
/// game: every game can still be played from the start screen.
/// </summary>
public static class WorldTour
{
    /// <summary>Stops to clear in a region to open the next one.</summary>
    public const int WinsToAdvance = 2;

    public static IReadOnlyList<TourRegion> Regions { get; } =
    [
        new("near-east", "The Nile and Mesopotamia", "🏺", "Where the oldest boards come from.",
        [
            new(GameType.Senet, "Egypt", "From about 3000 BCE",
                "Played for some 3,000 years, and buried with the dead: Tutankhamun's tomb held several boards. Its rules are lost; these are a modern reconstruction."),
            new(GameType.Ur, "Mesopotamia (Iraq)", "About 2600 BCE",
                "Boards were dug from the Royal Cemetery at Ur in the 1920s. A clay tablet written much later, read by Irving Finkel, gives the rules played here."),
            new(GameType.Backgammon, "Persia to England", "Tables games since antiquity",
                "Dice-and-race 'tables' games are ancient across the Near East. Nard is still played from Iran to the Caucasus; the English name backgammon is from the 1600s."),
            new(GameType.Alquerque, "The Arab world and Spain", "By the 900s",
                "Named in a 10th-century Arabic book of songs as el-qirkat, and set out in a Spanish book of games made for Alfonso X in 1283. Draughts grew from it."),
            new(GameType.Shatranj, "Persia and Baghdad", "From about 600",
                "Chess as it was played for almost a thousand years. In 9th- and 10th-century Baghdad its masters wrote books of openings and problems, and \"checkmate\" comes from the Persian for \"the king is helpless\"."),
            new(GameType.Tarneeb, "The Levant", "Traditional",
                "Coffee, thirteen cards each, and a bid. In Syria, Lebanon, Jordan and Palestine four friends around a table are most likely playing Tarneeb."),
        ]),
        new("africa", "Africa", "🌍", "Sowing games, hunts and Madagascar's national game.",
        [
            new(GameType.Mancala, "Across Africa", "Ancient",
                "Mancala is a family of hundreds of sowing games. Oware is West Africa's; Kalah is an American version of the 1940s; Congkak is played in Malaysia and Indonesia, Songo in Gabon and Cameroon, and Ohvalhu in the Maldives."),
            new(GameType.Omweso, "Uganda", "Traditional",
                "The national game of the Baganda, once played at the court of the Kabaka. Its cousins on four rows of pits are played from Rwanda and Burundi down to Namibia, Zimbabwe and Mozambique."),
            new(GameType.Bao, "East Africa", "Traditional",
                "Bao means 'board' in Swahili. Played across Tanzania and Zanzibar on four rows of eight pits, it is one of the most demanding mancala games."),
            new(GameType.Morabaraba, "South Africa", "Traditional",
                "Herders' morris with twelve cows a side, scratched into rock and played in the dust; today a recognised sport with national championships."),
            new(GameType.Yote, "West Africa", "Traditional",
                "Often played on holes scooped in the sand, with pebbles against sticks. Every capture takes a second piece too, so a game can turn in a few moves."),
            new(GameType.Fanorona, "Madagascar", "Traditional",
                "Madagascar's national game: the alquerque grid made bigger, with captures by moving towards a piece or away from it."),
            new(GameType.Senterej, "Ethiopia and Eritrea", "By the 1500s",
                "Ethiopia's chess kept the old Arabian moves and added the werera, an opening rush in which nobody waits for turns. Emperors and empresses played it."),
            new(GameType.Shax, "Somalia and Djibouti", "Traditional",
                "The game of Somali herders, scratched in the ground and played with stones and sticks. All 24 points are filled before anything is taken, and a player with no way out can ask for one."),
            new(GameType.Dara, "Nigeria, Niger and Burkina Faso", "By the 1800s",
                "Thirty holes in the sand, doum nuts against sticks. The Dakarkari of Nigeria hold it in high esteem, the Zarma of Niger call it dili, and in Hausa it is doki, the horse."),
            new(GameType.Zamma, "Mauritania", "Traditional",
                "Alquerque grown to 81 points. In Mauritania, where it is also called srand, it is a national game, played on lines in the sand with sticks and camel dung."),
        ]),
        new("south-asia", "South and Central Asia", "🪷", "Royal race games, tigers hunting goats and the sowing game of the steppe.",
        [
            new(GameType.Pachisi, "India", "By the 1500s",
                "The Mughal emperor Akbar is said to have played it at Fatehpur Sikri on a courtyard board, with people as the pieces."),
            new(GameType.SnakesAndLadders, "India", "Centuries old",
                "Moksha Patam taught that virtues are ladders and vices are snakes. It reached Britain in the 1890s."),
            new(GameType.BaghChal, "Nepal", "Traditional",
                "Bagh Chal means 'moving tiger' in Nepali: four tigers hunt twenty goats, who win by penning them in."),
            new(GameType.AaduPuli, "South India", "Traditional",
                "Aadu Puli Aattam is Tamil for 'the goat and tiger game', one of the many hunt games of South Asia."),
            new(GameType.Carrom, "India", "By the early 1900s",
                "Flicked on powdered wooden boards in homes and clubs across South Asia; a maharaja's glass-topped board is still in the palace at Patiala."),
            new(GameType.ToguzKorgool, "Kyrgyzstan and Kazakhstan", "Traditional",
                "'Nine stones' in Kyrgyz (togyz kumalak in Kazakh): the mancala of the Central Asian steppe, now played in national leagues and at the World Nomad Games."),
        ]),
        new("east-asia", "East Asia", "🏯", "Stones, generals, dropped pieces and tiles.",
        [
            new(GameType.Go, "China", "Over 2,500 years",
                "Weiqi in China, baduk in Korea, Go in Japan. Chinese writings mention it by the 4th century BCE, and it is still played much as it was."),
            new(GameType.Xiangqi, "China", "Its present form about 1,000 years ago",
                "Chinese chess, played on the points with a river across the middle. It took its present form around the Song dynasty."),
            new(GameType.Mahjong, "China", "1870s",
                "Grown from Chinese draw-and-discard card games into a game of 144 tiles in the late Qing dynasty, around Ningbo and Shanghai. It swept America in the 1920s and is now played by millions across Asia."),
            new(GameType.Chamgonu, "Korea", "Traditional",
                "One of the many gonu games of Korea, drawn on the ground or on paper: morris with twelve pieces and diagonals, where a point you take from is closed while placing."),
            new(GameType.Janggi, "Korea", "From Xiangqi",
                "Korean chess grew from Xiangqi: the same palaces and cannons, but no river, and a player may pass."),
            new(GameType.Shogi, "Japan", "Drops by the 1500s",
                "Japanese chess. Captured pieces change sides and can be dropped back in, so the board never empties."),
            new(GameType.HasamiShogi, "Japan", "Traditional",
                "A simple game played with shogi pieces: hasami means 'pinching', which is how pieces are taken."),
            new(GameType.Gomoku, "Japan", "Named in the late 1800s",
                "Five in a row with Go stones, on a Go board. The capturing rule is from Ninuki-renju."),
            new(GameType.Makruk, "Thailand and Cambodia", "Traditional",
                "Thailand's own chess, where the pawns were cowrie shells. The Cambodian form, ouk chatrang, is older than the carvings of chess players at Angkor."),
            new(GameType.Shatar, "Mongolia", "Traditional",
                "The chess of the steppe, with finely carved camels, horses and carts. A horse may never give mate, and a clumsy mate is only a draw."),
            new(GameType.Sittuyin, "Myanmar", "Traditional",
                "In Burma's chess the battle starts before the first move: each player sets out the army behind a slanting line of pawns."),
        ]),
        new("pacific-americas", "The Pacific and the Americas", "🌊", "Loops, lava stones and a lost Aztec race.",
        [
            new(GameType.Surakarta, "Java, Indonesia", "Traditional",
                "Named after the royal city of Surakarta. Pieces capture only by riding round the loops at the board's corners."),
            new(GameType.MakYek, "Thailand", "Traditional",
                "Played on the eight-by-eight board of makruk, Thai chess. Pieces are taken two ways: by flanking one, or by stepping in between two."),
            new(GameType.Konane, "Hawaiʻi", "Traditional",
                "Played on stone boards with black lava and white coral pebbles. Every move is a jump, and the last player able to move wins."),
            new(GameType.MuTorere, "Aotearoa New Zealand", "Traditional",
                "A Māori game from the East Coast of the North Island, one of very few board games from Polynesia."),
            new(GameType.LiarsDice, "The Andes", "Said to be 1500s",
                "Dudo ('I doubt it') is played in bars from Peru to Chile; legend says Pizarro's men carried it to Spain. A boxed version, Bluff, was Germany's Game of the Year in 1993."),
            new(GameType.Kolowis, "Zuni Pueblo, New Mexico", "Recorded about 1900",
                "'Fighting serpents' in Zuni. Stewart Culin recorded it in 1907 without every rule, so the rules here are a reconstruction."),
            new(GameType.Camelot, "Salem, Massachusetts", "1887, and 1930",
                "George S. Parker's own favourite. Published as Chivalry, it caught on only when Parker Brothers brought it back smaller, as Camelot."),
            new(GameType.LandlordsGame, "Maryland, United States", "1904",
                "Lizzie Magie patented it to show how rent made landlords rich. Players copied it by hand for decades, and Monopoly was sold from one of those copies in 1935."),
            new(GameType.Puluc, "Guatemala and Belize (the Maya)", "Recorded in the 1900s",
                "Played in Maya villages with corn kernels for dice. Captured warriors are carried off as prisoners, and can be rescued."),
            new(GameType.Patolli, "Mexico (the Aztecs)", "Before 1500",
                "Spanish chroniclers wrote of Aztec nobles betting heavily on it. The full rules are lost; this is a reconstruction, played as a race only."),
            new(GameType.FiveHundred, "Australia", "1900s",
                "Euchre grown up, with a joker, a kitty and an auction. It was born in America, but Australia made it the national card game."),
        ]),
        new("europe", "Europe", "🏰", "Vikings, cloister boards and the games of kings.",
        [
            new(GameType.Hnefatafl, "Scandinavia", "From about 400 CE",
                "The 'king's table' was played across the Norse world until chess took over. Tablut's rules come from Linnaeus's notes from Lapland in 1732."),
            new(GameType.NineMensMorris, "Rome to medieval England", "Over 2,000 years",
                "Boards are cut into Roman buildings and medieval cloister seats, and Shakespeare mentions the 'nine men's morris' in A Midsummer Night's Dream."),
            new(GameType.Concentration, "Britain", "Early 1900s",
                "Also called Pelmanism, after the Pelman Institute, a London school of memory training whose adverts were everywhere before the First World War."),
            new(GameType.PegSolitaire, "France", "1697",
                "A puzzle of Louis XIV's court: a 1697 engraving shows the Princess of Soubise with the board beside her, and a Paris magazine printed its rules that year."),
            new(GameType.Farkle, "France and North America", "1700s",
                "A folk dice game of many names (Dix Mille, Ten Thousand, Zilch, Greed); dice and rules for it were dug up at Fort de Chartres, a French fort in Illinois."),
            new(GameType.ShutTheBox, "England", "Pubs of the 1960s",
                "Said to be far older, but first recorded in Manchester pubs in the 1960s, where it was played for a stake round the bar."),
            new(GameType.LAttaque, "France", "1909",
                "Patented by Hermance Edan in 1908 and sold in Paris department stores: the game of hidden ranks that Stratego copied after the Second World War."),
            new(GameType.Outbreak, "Britain", "1988",
                "Invented as a computer game called Infection; it reached arcades in 1990 as Ataxx, and hides inside The 7th Guest as the microscope puzzle."),
            new(GameType.Threeways, "Netherlands", "1979",
                "Rings, bridges and forks, in the family of Christian Freeling's Havannah: three ways to win, and a draw almost never."),
            new(GameType.FoxAndGeese, "Northern Europe", "Medieval",
                "One of the hunt games of medieval Northern Europe, named in Icelandic sagas."),
            new(GameType.Chess, "India to Europe", "From the 500s",
                "Born in India as chaturanga, it came to Europe through Persia and the Arab world. The queen and bishop got their long moves in the late 1400s."),
            new(GameType.Draughts, "Medieval Europe", "From about the 1100s",
                "Alquerque's capturing jumps, played on a chessboard. Each country kept its own rules, which is why there are so many."),
            new(GameType.Lasca, "Germany", "1911",
                "Invented by Emanuel Lasker, world chess champion for 27 years. Pieces that are jumped stay on the board, stacked as prisoners under the column that took them."),
            new(GameType.Goose, "Italy", "1500s",
                "Francesco de' Medici is said to have sent one to Philip II of Spain, and it spread across Europe from there."),
            new(GameType.Dominoes, "Italy and France", "1700s",
                "Tile games are much older in China; the European game appeared in Italy in the 1700s and spread from there."),
            new(GameType.Ludo, "England", "1896",
                "Pachisi made simpler for the Victorian parlour: a single die instead of cowrie shells."),
            new(GameType.Othello, "London", "1880s",
                "Reversi was invented in London in the 1880s. A Japanese edition of 1971, Othello, is the version most people know."),
            new(GameType.HareAndHounds, "France", "1800s",
                "A small French game of the 1800s, later made known in English by the puzzle writer Martin Gardner."),
            new(GameType.Sueca, "Portugal", "Traditional",
                "Played in every café from Lisbon to Luanda, by partners who may not say a word. The seven outranks the king, and the queen comes below the jack."),
            new(GameType.Briscola, "Italy", "Traditional",
                "Every Italian bar has a worn pack of forty cards behind the counter. Briscola needs no arithmetic beyond 61, and Malta plays it as Bixkla."),
            new(GameType.Zole, "Latvia", "Traditional",
                "Three players, 26 cards, and fourteen of them trumps. Latvia has a Zole federation, championships and a rule book."),
            new(GameType.Skat, "Germany", "1810s",
                "Invented in the town of Altenburg by a club of card players in the 1810s, and still Germany's favourite. Altenburg has a Skat fountain, where players used to baptise their cards."),
            new(GameType.Marias, "Czechia and Slovakia", "Traditional",
                "The game of Czech pubs and Slovak trains. A king and over of one suit are a wedding, worth 20 points, or 40 in trumps."),
            new(GameType.Jass, "Switzerland and Liechtenstein", "1790s",
                "Dutch soldiers brought it to Switzerland, where it became the national game. In trumps the jack beats everything, followed by the nine."),
            new(GameType.Tarok, "Slovenia", "1700s",
                "Tarot cards were made for playing, long before anyone told fortunes with them. Slovenia still uses them for that."),
        ]),
        new("pen-and-paper", "Pen and paper", "✏️", "Games for the back of an envelope.",
        [
            new(GameType.TicTacToe, "Everywhere", "Centuries old",
                "Noughts and crosses in Britain. Two careful players always draw. OXO, from 1952, was one of the first computer games, and played it perfectly."),
            new(GameType.UltimateTicTacToe, "Classrooms and the internet", "Spread in 2013",
                "Nine games of noughts and crosses inside a tenth. A 2013 blog post by the maths teacher Ben Orlin sent it round the world; nobody has solved it."),
            new(GameType.Sprouts, "Cambridge, England", "1967",
                "Invented over tea by the mathematicians John Conway and Michael Paterson; within days, Conway said, the whole department seemed to be playing it."),
            new(GameType.Nim, "Cambridge, Massachusetts", "1901",
                "Matches in heaps, solved by the Harvard mathematician Charles Bouton in 1901; a machine called the Nimatron beat most visitors to the 1940 World's Fair."),
            new(GameType.DotsAndBoxes, "France", "1889",
                "Published by the mathematician Édouard Lucas. Strong players count chains of boxes long before the end."),
            new(GameType.Battleship, "Pencil and paper", "Early 1900s",
                "Played on squared paper long before it was a board game: call a square, hear 'hit' or 'miss'."),
            new(GameType.CodeBreaker, "Pencil and paper", "Traditional",
                "From Bulls and Cows, an old pencil-and-paper game of guessing a secret number from clues."),
            new(GameType.Pyramid, "A pack of cards", "Traditional",
                "Named for its layout, not its birthplace: pairs adding to 13 come off a pyramid of 28 cards, and a king, worth 13, goes on its own."),
            new(GameType.Golf, "A pack of cards", "Traditional",
                "Scored like the sport, a stroke for every card left over, nine deals to a round: clear seven columns one rank up or down at a time."),
        ]),
        new("modern", "Modern inventions", "💡", "Games invented in the last 150 years.",
        [
            new(GameType.Minesweeper, "United States", "1980s; Windows from 1990",
                "Grew out of 1980s mainframe and home-computer games; Microsoft's version, by Robert Donner and Curt Johnson, came with Windows for thirty years."),
            new(GameType.Nonogram, "Japan", "1987",
                "Invented the same year by the graphic designer Non Ishida and the puzzle maker Tetsuya Nishio; named for Ishida, and made famous by Nintendo's Picross."),
            new(GameType.LetterMaze, "United States", "1970s",
                "Letter dice shaken into a grid, words traced through touching letters: the idea behind Boggle, a 1972 game by Allan Turoff. Here players take turns and each word can be claimed once."),
            new(GameType.Shires, "Germany", "2000",
                "Tile-laying map games took off with Carcassonne, Klaus-Jürgen Wrede's game named after the walled French city, which won Germany's Spiel des Jahres in 2001. Shires is this app's own take."),
            new(GameType.Timberstack, "Britain", "1983",
                "Stacking-tower games come from Jenga, which Leslie Scott made up with her family from a child's building blocks and launched in London in 1983; its name is Swahili for 'build!'. Timberstack is this app's own take."),
            new(GameType.SwingsAndRoundabouts, "United States", "1860 and 1960",
                "Road-of-life games began with Milton Bradley's Checkered Game of Life in 1860, and the 1960 remake by Reuben Klamer and Bill Markham gave them cars, a spinner and pay days. Swings and Roundabouts is this app's own take."),
            new(GameType.SixFeathers, "Canada", "1979",
                "Trivia board games took off with Trivial Pursuit, thought up in Montreal in December 1979 by Chris Haney and Scott Abbott, a photo editor and a sports editor. Six Feathers is this app's own take."),
            new(GameType.KnowYourOnions, "United States", "1995",
                "Comedy quiz shows on a computer go back to You Don't Know Jack, made by Jellyvision and Berkeley Systems in 1995. Know Your Onions is this app's own take."),
            new(GameType.Goofspiel, "Princeton, New Jersey", "1930s",
                "Made up by the student Merrill Flood, who went on to help invent the Prisoner's Dilemma. Game theorists have studied it ever since as the Game of Pure Strategy."),
            new(GameType.Yacht, "United States", "1938",
                "Five dice, three rolls and a score card, printed in a New York game book in 1938. Yahtzee was sold from a home-made version of it in 1956."),
            new(GameType.MahjongSolitaire, "United States", "1981",
                "Sold as an ancient Chinese game, but Brodie Lockard wrote it on the PLATO computer system in 1981, and Activision's Shanghai made it famous in 1986."),
            new(GameType.ChineseCheckers, "Germany", "1892",
                "Not Chinese at all: it was published in Germany as Stern-Halma, and got its name when it was sold in America in the 1920s."),
            new(GameType.Hex, "Denmark and the United States", "1942",
                "Invented by Piet Hein, and again by John Nash in 1948. It can never end in a draw."),
            new(GameType.Whist, "England", "1700s",
                "The great card game of Georgian and Victorian England. Edmond Hoyle's 1742 treatise made it a craze, and it grew into bridge at the end of the 19th century."),
            new(GameType.Spades, "United States", "1930s",
                "Grew out of whist and bridge in the American Midwest in the late 1930s, spread by soldiers in the Second World War, and later became a favourite on college campuses and online."),
            new(GameType.Baloot, "Saudi Arabia", "1900s",
                "A cousin of French belote, which may have come to Arabia by way of India or the Levant. It is the card game of Saudi Arabia and the Gulf, played in homes and cafés and in televised tournaments."),
            new(GameType.Belot, "Bulgaria", "1900s",
                "The Bulgarian form of belote, the jack-and-nine game that spread from France and the Netherlands. It is the most played card game in Bulgaria, and as bela or belot it is played across the Balkans, from Croatia and Serbia to North Macedonia."),
            new(GameType.Hearts, "United States", "1880s",
                "Grown from the 18th-century game Reversis, where you try not to win tricks. The queen of spades joined as Black Lady, and shooting the moon came later. Windows put it on millions of computers from 1992."),
            new(GameType.Cribbage, "England", "1600s",
                "Said by John Aubrey to be the invention of the poet Sir John Suckling, from the older game of noddy. Its pegboard has kept score for 400 years, from Dickens's novels to American submarines."),
            new(GameType.GinRummy, "United States", "1909",
                "Created in New York by Elwood T. Baker and his son C. Graham Baker, it stayed a local game until it became a Hollywood fad in 1941, then swept the country during the Second World War."),
            new(GameType.CrazyEights, "United States", "1930s",
                "First printed as Eights in the 1930s and crazy by the 1940s: follow suit or rank, and play an eight to call a new suit. Uno is its best-selling descendant."),
            new(GameType.Spider, "United States", "1949",
                "Two packs and ten columns, named for the spider's eight legs: the eight runs from king to ace you must clear. Windows made it one of the most played patience games."),
            new(GameType.FreeCell, "United States", "1978",
                "Paul Alfille made it as a medical student, for the PLATO teaching computer at the University of Illinois: patience with every card face up, and nearly every deal winnable."),
            new(GameType.Klondike, "United States", "1907",
                "The patience most people just call solitaire, first written down in Hoyle's Games in 1907. Nobody knows why it's named after the Yukon's gold rush, or if it is."),
            new(GameType.Pegbridge, "United States", "1962",
                "Pegs and knight's-move links, in the family of Alex Randolph's TwixT, one of 3M's bookshelf games: bridge your edges before your opponent walls them off."),
            new(GameType.Y, "United States", "1953",
                "First described by John Milnor in the early 1950s, and found again by Craige Schensted and Charles Titus: join all three sides of a triangle. Like Hex, it can never be drawn."),
            new(GameType.Focus, "New York", "1963",
                "Sid Sackson's stacking game, from his home in the Bronx; it won the 1981 Spiel des Jahres, the German game of the year, and was sold in America as Domination."),
            new(GameType.LinesOfAction, "United States", "1960s",
                "Invented by Claude Soucie and published in Sid Sackson's book of games in 1969."),
            new(GameType.ConnectFour, "United States", "1970s",
                "Four in a row with gravity. Computers showed in 1988 that the first player can always win."),
            new(GameType.Fourfold, "Switzerland", "1991",
                "Sixteen pieces and four traits, in the family of Blaise Müller's Quarto, a Swiss mathematician's game that won the Mensa Select award in 1993."),
            new(GameType.Hedgerow, "Italy", "1997",
                "A race with walls, in the family of Philip Slater's Blockade (1975) and Mirko Marchesi's Quoridor, published in 1997 and a Mensa Select winner."),
            new(GameType.Amazons, "Argentina", "1988",
                "Invented by Walter Zamkauskas. Every arrow shrinks the board, so the end is a battle over the space that is left."),
            new(GameType.Breakthrough, "United States", "2000",
                "Invented by Dan Troyka, it won a 2001 design contest for games on an 8×8 board."),
            new(GameType.Highstead, "Canada", "2004",
                "A climb-and-build game in the family of Santorini, which the mathematician Gordon Hamilton worked on from 1985 and published himself in plain white wood in 2004."),
            new(GameType.Cornerstones, "France", "2000",
                "Shapes that touch only at their corners, in the family of Blokus, which the biophysicist Bernard Tavitian published in 2000 and which won the Mensa Select award in 2003."),
            new(GameType.UnderTheLog, "England", "2001",
                "Creatures on six-sided tiles and no board, in the family of Hive, which John Yianni published in 2001."),
            new(GameType.Dameo, "Netherlands", "2000",
                "Christian Freeling's draughts on all 64 squares, where whole lines of men march together. He finished it in 2000."),
            new(GameType.Tumbleweed, "Poland", "2020",
                "A territory game of lines of sight that Mike Zapawa put online in 2020. It soon had its own tournaments."),
            new(GameType.TakeTheBrain, "Family board game", "1970s",
                "A 1970s family game with arrows on every square deciding where the pieces may go."),
            new(GameType.RainbowTrail, "Made for this collection", "New",
                "A colour-card race for young children: no reading or counting, the cards decide every move."),
            new(GameType.Knockabout, "Made for this collection", "New",
                "Ludo's race with cards instead of a die, each with its own rule."),
            new(GameType.TurnToStone, "Invented for this collection", "Christmas Eve 2026",
                "A new game, not a version of an old one. In the myth Perseus killed Medusa and fled from her two immortal sisters, Stheno and Euryale. Here they have gone home to guard the gold, back to back."),
            new(GameType.Overboard, "Made for this collection", "New",
                "A marble-shoving game in the family of Abalone, the French hit of 1987: outnumber a line to push it, and push five over the edge."),
        ]),
    ];

    /// <summary>Every stop, region by region.</summary>
    public static IEnumerable<TourStop> AllStops => Regions.SelectMany(r => r.Stops);

    /// <summary>Whether <paramref name="game"/>'s stop is cleared (a game of it won).</summary>
    public static bool IsCleared(PlayerProgress progress, GameType game) => progress.RecordFor(game).Wins > 0;

    /// <summary>Stops cleared in <paramref name="region"/>.</summary>
    public static int ClearedIn(PlayerProgress progress, TourRegion region) => region.Stops.Count(s => IsCleared(progress, s.Game));

    /// <summary>Stops cleared on the whole tour.</summary>
    public static int Cleared(PlayerProgress progress) => AllStops.Count(s => IsCleared(progress, s.Game));

    /// <summary>Whether region <paramref name="index"/> is open: the first always is, the rest once the region before is far enough along.</summary>
    public static bool IsOpen(PlayerProgress progress, int index) =>
        index <= 0 || (index < Regions.Count && ClearedIn(progress, Regions[index - 1]) >= Math.Min(WinsToAdvance, Regions[index - 1].Stops.Count));

    /// <summary>The first uncleared stop in an open region, in tour order; null once the tour is done.</summary>
    public static TourStop? NextStop(PlayerProgress progress)
    {
        for (int i = 0; i < Regions.Count && IsOpen(progress, i); i++)
            if (Regions[i].Stops.FirstOrDefault(s => !IsCleared(progress, s.Game)) is { } stop) return stop;
        return null;
    }

    /// <summary>Whether at least one stop is cleared in every region.</summary>
    public static bool EveryRegionVisited(PlayerProgress progress) => Regions.All(r => ClearedIn(progress, r) > 0);
}
