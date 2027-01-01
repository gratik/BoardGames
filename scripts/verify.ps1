# One-command pre-push verifier for BoardGames OS (B-499).
# Runs Node contract/shelf tests, 3D dispose & preview audits, sequential dotnet build -warnaserror, and targeted .NET tests.
$ErrorActionPreference = 'Stop'

Write-Host '==> 1/5 Node contract & shelf tests' -ForegroundColor Cyan
node --test tests/handhelds/contracts.test.mjs tests/handhelds/micro8.test.mjs tests/handhelds/sky.test.mjs tests/handhelds/scripts.test.mjs tests/handhelds/textadv.test.mjs tests/handhelds/encyclopedia.test.mjs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '==> 2/5 3D dispose() audit' -ForegroundColor Cyan
node tools/audit-3d-dispose.mjs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '==> 3/5 Preview, asset-budget, a11y, contrast & markdown-link audits' -ForegroundColor Cyan
node tools/audit-previews.mjs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
node tools/audit-asset-budget.mjs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
node tools/audit-a11y.mjs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
node tools/audit-contrast.mjs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
node tools/audit-md-links.mjs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '==> 4/5 Sequential dotnet build (-warnaserror)' -ForegroundColor Cyan
dotnet build BoardGames.slnx -warnaserror --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '==> 5/5 Targeted .NET catalog/lobby/sources tests' -ForegroundColor Cyan
dotnet test tests/BoardGames.Tests/BoardGames.Tests.csproj --no-build --filter "FullyQualifiedName~HandheldCatalogTests|FullyQualifiedName~GameLobbyTests|FullyQualifiedName~GameSourcesTests"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host 'All pre-push checks passed!' -ForegroundColor Green
