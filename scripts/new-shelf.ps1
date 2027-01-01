# Scaffolds a new standalone shelf directory under src/BoardGames.App/wwwroot/<shelf>/ (B-509).
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[a-z0-9]+$')][string]$Shelf,
    [Parameter(Mandatory = $true)][string]$Title
)
$ErrorActionPreference = 'Stop'
$dir = Join-Path $PSScriptRoot "..\src\BoardGames.App\wwwroot\$Shelf"
if (Test-Path $dir) { throw "Shelf directory already exists: $dir" }
New-Item -ItemType Directory -Path (Join-Path $dir 'games') | Out-Null

@"
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>$Title</title>
    <link rel="icon" type="image/png" href="/favicon.png">
    <link rel="stylesheet" href="/app.css">
    <link rel="stylesheet" href="../handhelds/handhelds.css">
    <link rel="stylesheet" href="$Shelf.css">
    <script type="module" src="main.js"></script>
</head>
<body>
    <a class="skip-link" href="#main">Skip to game</a>
    <header class="top"><a class="back" href="/">← All games</a><button type="button" class="top-button" id="sound">Sound</button></header>
    <main id="main"><h1 id="name">$Title</h1><div id="stage"></div></main>
</body>
</html>
"@ | Set-Content (Join-Path $dir 'index.html') -Encoding utf8

@"
/* Styles for $Title ($Shelf). */
@media (prefers-reduced-motion: reduce) {
    *, *::before, *::after { animation-duration: 0.01ms !important; transition-duration: 0.01ms !important; }
}
"@ | Set-Content (Join-Path $dir "$Shelf.css") -Encoding utf8

@"
export const GAMES = [];
"@ | Set-Content (Join-Path $dir 'games.js') -Encoding utf8

@"
if (new URLSearchParams(location.search).has('embed')) document.documentElement.classList.add('is-embed');
import { GAMES } from './games.js';
console.log('Loaded $Shelf shelf:', GAMES.length);
"@ | Set-Content (Join-Path $dir 'main.js') -Encoding utf8

Write-Host "Scaffolded $dir. Follow docs/contributing-shelf.md to register in ShelfCatalog.cs and ArcadeGuideCatalog.cs." -ForegroundColor Green
