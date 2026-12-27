using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Words;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Finds every way to lay a rack of letters on a crossword board. It goes along each row and column from the
/// squares next to a tile, and follows only beginnings that some word has. The sorted word list serves as the
/// tree of beginnings: a beginning is the stretch of the list that starts with it.
/// </summary>
public static class WordweaveSearch
{
    public const int N = 15;

    /// <summary>
    /// Letter Maze's list has neither words of two letters nor ones with a Q and no U after it. These are the
    /// ones of the same source, the public domain ENABLE list.
    /// </summary>
    private const string More =
        "aa ab ad ae ag ah ai al am an ar as at aw ax ay ba be bi bo by de do ed ef eh el em en er es et ex fa go ha he hi hm ho id if in is it jo ka la li lo "
        + "ma me mi mm mo mu my na ne no nu od oe of oh om on op or os ow ox oy pa pe pi re sh si so ta ti to uh um un up us ut we wo xi xu ya ye yo "
        + "faqir faqirs qaid qaids qanat qanats qat qats qindar qindarka qindars qintar qintars qoph qophs qwerty qwertys sheqalim sheqel tranq tranqs";

    private static readonly Lazy<string[]> _words = new(() =>
    {
        var all = WordList.Words.Where(w => w.Length <= N).Concat(More.Split(' ')).Concat(WordList.British()).Distinct().ToArray();
        Array.Sort(all, StringComparer.Ordinal);
        return all;
    });

    /// <summary>The words, and ones that look right but aren't: "sheeps", "goed". What a player who bluffs might lay.</summary>
    private static readonly Lazy<string[]> _doubtful = new(() =>
    {
        var made = _words.Value.Where(w => w.Length is >= 3 and <= 6 && w[^1] != 's')
            .SelectMany(w => new[] { w + "s", w[^1] == 'e' ? w + "d" : w + "ed", w[^1] == 'e' ? w + "r" : w + "er" });
        var all = _words.Value.Concat(made).Distinct().ToArray();
        Array.Sort(all, StringComparer.Ordinal);
        return all;
    });

    public static bool IsWord(string word) => IsIn(_words.Value, word);
    private static bool IsIn(string[] list, string word) => Array.BinarySearch(list, word, StringComparer.Ordinal) >= 0;

    /// <summary>One way to lay tiles: where each goes, its letter (0–25) and whether a blank stands for it.</summary>
    public sealed record Lay(List<(int Cell, int Letter, bool Blank)> Tiles, int Score, int Length);

    /// <summary>
    /// Every lay for a rack. <paramref name="grid"/> has 225 squares: −1 for empty, else the letter; blanks on the
    /// board are marked in <paramref name="worthless"/>. The rack counts letters 0–25, then blanks. With
    /// <paramref name="bluffing"/>, words that only look right are laid too.
    /// </summary>
    public static List<Lay> All(int[] grid, bool[] worthless, int[] rack, Func<int, int> value, Func<int, (int Letter, int Word)> premium, int allTilesBonus, bool bluffing = false)
    {
        var list = (bluffing ? _doubtful : _words).Value;
        var found = new List<Lay>();
        bool empty = grid.All(g => g < 0);
        foreach (bool down in new[] { false, true })
        {
            int At(int line, int k) => down ? k * N + line : line * N + k;
            // For each square, the letters that make a word across the line, and what the tiles there add up to.
            var cross = new int[N * N];
            var sums = new int[N * N];
            for (int line = 0; line < N; line++)
                for (int k = 0; k < N; k++)
                {
                    int cell = At(line, k);
                    if (grid[cell] >= 0) continue;
                    int a = line, b = line;
                    while (a > 0 && grid[At(a - 1, k)] >= 0) a--;
                    while (b < N - 1 && grid[At(b + 1, k)] >= 0) b++;
                    if (a == b) { cross[cell] = -1; continue; }
                    var word = new char[b - a + 1];
                    for (int r = a; r <= b; r++) if (r != line) { word[r - a] = (char)('a' + grid[At(r, k)]); if (!worthless[At(r, k)]) sums[cell] += value(grid[At(r, k)]); }
                    for (int l = 0; l < 26; l++) { word[line - a] = (char)('a' + l); if (IsIn(list, new string(word))) cross[cell] |= 1 << l; }
                }

            for (int line = 0; line < N; line++)
            {
                bool Anchor(int k) => grid[At(line, k)] < 0 && (empty ? line == N / 2 && k == N / 2 && !down
                    : k > 0 && grid[At(line, k - 1)] >= 0 || k < N - 1 && grid[At(line, k + 1)] >= 0 || cross[At(line, k)] != -1);
                int free = 0; // empty squares before this one that belong to no anchor
                for (int k = 0; k < N; k++)
                {
                    if (grid[At(line, k)] >= 0) { free = 0; continue; }
                    if (!Anchor(k)) { free++; continue; }
                    // Start as far back as there is room: the word covers this anchor and none before it.
                    if (k > 0 && grid[At(line, k - 1)] >= 0)
                    {
                        int s = k;
                        while (s > 0 && grid[At(line, s - 1)] >= 0) s--;
                        Go(s, s, (0, list.Length), k);
                    }
                    else for (int back = 0; back <= Math.Min(free, 6); back++) Go(k - back, k - back, (0, list.Length), k);
                    free = 0;
                }

                void Go(int start, int from, (int Lo, int Hi) all, int anchor)
                {
                    var tiles = new List<(int Cell, int Letter, bool Blank)>();
                    Walk(from, all.Lo, all.Hi, 0, 0, 1, 0);

                    void Walk(int k, int lo, int hi, int depth, int main, int times, int side)
                    {
                        // Counted when the word has passed the anchor and the next square is empty or off the board.
                        if (k > anchor && depth > 1 && tiles.Count > 0 && (k == N || grid[At(line, k)] < 0) && list[lo].Length == depth)
                            found.Add(new Lay([.. tiles], main * times + side + (tiles.Count == 7 ? allTilesBonus : 0), depth));
                        if (k == N) return;
                        int cell = At(line, k);
                        if (grid[cell] >= 0)
                        {
                            var (l, h) = Narrow(list, lo, hi, depth, grid[cell]);
                            if (l < h) Walk(k + 1, l, h, depth + 1, main + (worthless[cell] ? 0 : value(grid[cell])), times, side);
                            return;
                        }
                        for (int letter = 0; letter < 26; letter++)
                        {
                            if (rack[letter] == 0 && rack[26] == 0 || (cross[cell] >> letter & 1) == 0) continue;
                            var (l, h) = Narrow(list, lo, hi, depth, letter);
                            if (l >= h) continue;
                            for (int blank = 0; blank < 2; blank++)
                            {
                                int slot = blank == 1 ? 26 : letter;
                                if (rack[slot] == 0) continue;
                                var (lm, wm) = premium(cell);
                                int worth = blank == 1 ? 0 : value(letter) * lm;
                                rack[slot]--;
                                tiles.Add((cell, letter, blank == 1));
                                Walk(k + 1, l, h, depth + 1, main + worth, times * wm, side + (cross[cell] == -1 ? 0 : (sums[cell] + worth) * wm));
                                tiles.RemoveAt(tiles.Count - 1);
                                rack[slot]++;
                            }
                        }
                    }
                }
            }
        }
        // The first word may also go down, but that is the same thing turned: across is enough.
        return found;
    }

    /// <summary>The part of a stretch of the list whose next letter is this one.</summary>
    private static (int Lo, int Hi) Narrow(string[] words, int lo, int hi, int depth, int letter)
    {
        char c = (char)('a' + letter);
        if (lo < hi && words[lo].Length == depth) lo++; // the beginning itself, as a word
        int First(int a, int b, char x)
        {
            while (a < b) { int m = (a + b) / 2; if (words[m][depth] < x) a = m + 1; else b = m; }
            return a;
        }
        int l = First(lo, hi, c);
        return (l, l < hi && words[l][depth] == c ? First(l, hi, (char)(c + 1)) : l);
    }
}
