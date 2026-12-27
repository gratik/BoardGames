# Changelog

What players see under **What's new** on the site. The version number comes from here too.

**Every update that players can notice adds one new file here, in the same commit.** Never edit another
update's file or keep a shared list: with a file each, two threads working at once can't conflict.

Name it `YYYY-MM-DD-a-few-words.md`, with the date it is pushed, such as `2026-12-27-mouse-trap.md`. If the
push slips to another day, rename it. Inside, one line for each change, in plain words for a player:

```
- New: Blackthorn Manor, a country-house mystery
- Better: Boards are bigger on phones
- Fixed: Help opens on the game you are playing
```

Each line starts with `- New:`, `- Better:` or `- Fixed:`, and stays on one line. Leave out work nobody can
see on the site (tests, docs, tidying); an update with nothing else needs no file.

**The version is worked out, never typed.** `2026.12.27.3` is the third file dated 27 December 2026.

`ChangelogTests` fails the build on a wrong file name or line, and on a game that no line names. The code is `src/BoardGames.App/Core/Changelogs/Changelog.cs`.
