---
name: verify-and-ship
description: >-
  Use this skill before committing, pushing to main, checking GitHub Actions CI,
  or closing GitHub issues in BoardGames OS.
---

# Verify & Ship Checklist

Run all commands sequentially on Windows (never run `dotnet build` and `dotnet test` in parallel).

## 1. Run Fast Node Contracts
```powershell
node --test tests/handhelds/contracts.test.mjs tests/handhelds/micro8.test.mjs tests/handhelds/sky.test.mjs tests/handhelds/scripts.test.mjs tests/handhelds/textadv.test.mjs tests/handhelds/encyclopedia.test.mjs
```
Checks metadata uniqueness, SVG paths, end-to-end text adventure solvability, and `prefers-reduced-motion` in every authored CSS file under `wwwroot/`.

## 2. Build & Run Targeted .NET Tests
```powershell
dotnet build BoardGames.slnx -warnaserror --no-restore
if ($LASTEXITCODE -eq 0) {
  dotnet test tests/BoardGames.Tests/BoardGames.Tests.csproj --no-build --filter "FullyQualifiedName~HandheldCatalogTests|FullyQualifiedName~GameLobbyTests"
}
```
Also run any game-specific test suite you touched (e.g., `FullyQualifiedName~SpiderTests`).

## 3. Changelog & Doc Sync Check
- Every non-empty line in `changelog/*.md` starts with `- New: `, `- Better: `, or `- Fixed: `.
- `manifest.webmanifest` is valid JSON (no trailing/double commas).
- Live total game count matches across `README.md`, `App.razor`, and `manifest.webmanifest` (verified automatically by `ManifestAndDocs_StayInSyncWithLiveCatalogCount`).

## 4. Commit, Push & Monitor CI
```powershell
git add -A && git commit -m "<concise summary>" && git push origin main
gh run list --limit 3 --json databaseId,headSha,status,conclusion,displayTitle
```
To inspect individual jobs on a run, use:
```powershell
gh run view <run-id> --json status,conclusion,jobs --jq '{status, conclusion, jobs: [.jobs[] | {name, status, conclusion}]}'
```
(Note: `gh run list --json jobs` is invalid.)

## 5. Issue Reconciliation
- Close issues only when truly resolved and verified; post commit SHA and summary.
- Keep umbrella roadmap epics (`#318`–`#329`) and human/research items (`#49`, `#97`, `#98`) open until fully done, posting concise progress comments after each shipped wave.
