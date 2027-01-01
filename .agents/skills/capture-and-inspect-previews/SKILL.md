---
name: capture-and-inspect-previews
description: >-
  Use this skill when generating, refreshing, or visually inspecting `.webp`
  preview thumbnails for standalone arcade, tabletop, 3D cabinet, or 8-bit
  museum shelves on Windows.
---

# Capture & Inspect Standalone Previews

Generates unique `640×400` `.webp` previews under `120 KB` using the repo's checked-in Playwright script.

## Steps

1. Build `BoardGames.App` first (`dotnet build BoardGames.slnx -warnaserror --no-restore`).
2. Start the dev server, capture the shelf, and tear down cleanly in one PowerShell command:
   ```powershell
   $env:ASPNETCORE_ENVIRONMENT='Development'
   $srv = Start-Process -FilePath 'dotnet' `
     -ArgumentList 'bin/Debug/net11.0/BoardGames.App.dll','--urls','http://127.0.0.1:5234' `
     -WorkingDirectory 'src/BoardGames.App' -PassThru -WindowStyle Hidden
   try {
     Start-Sleep 3
     node .agents/skills/capture-and-inspect-previews/scripts/capture-shelf.mjs `
       http://127.0.0.1:5234 micro8 ".m8-stage canvas" "#070a10"
   } finally {
     Stop-Process -Id $srv.Id -Force -ErrorAction SilentlyContinue
   }
   ```
   Common selectors & backgrounds:
   - `micro8`: `".m8-stage canvas"` / `"#070a10"`
   - `parlour`: `".pl-stage canvas"` / `"#21140c"`
   - `sky`: `".sk-stage canvas, .sk-stage svg"` / `"#060a1c"`
3. **Visually inspect** newly captured `.webp` files with `read_file`:
   - Check HUD text does not collide with suns, borders, or sprites.
   - Check hardware/era wording matches the actual machine (e.g., `RUN""` for Amstrad cassette, not `RUN"DISC`).
   - Check starting state looks active & readable (not fallen/blank before input).
4. Verify SHA-256 uniqueness and `<120 KB` budget:
   ```powershell
   dotnet test tests/BoardGames.Tests/BoardGames.Tests.csproj --no-build --filter "FullyQualifiedName~HandheldCatalogTests"
   ```
