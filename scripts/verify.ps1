param([switch]$RequireDatabase, [switch]$EndToEnd)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$repo = Split-Path $PSScriptRoot -Parent
Push-Location $repo
try {
    $dotnet = if (Test-Path '.tools/dotnet/dotnet.exe') { (Resolve-Path '.tools/dotnet/dotnet.exe').Path } else { 'dotnet' }
    function Check([string]$label, [scriptblock]$action) {
        Write-Host "Verificando: $label"
        & $action
        if ($LASTEXITCODE -ne 0) { throw "Falhou: $label (exit $LASTEXITCODE)" }
    }
    if ($RequireDatabase -and !$env:DUALIDADE_TEST_DB) { throw 'Defina DUALIDADE_TEST_DB para um banco descartável.' }
    Check 'restore .NET' { & $dotnet restore Dualidade.sln }
    Check 'build .NET' { & $dotnet build Dualidade.sln --no-restore }
    Check 'lint C#' { & $dotnet format Dualidade.sln --verify-no-changes --no-restore }
    Check 'testes .NET' { & $dotnet test Dualidade.sln --no-build --no-restore }
    Check 'testes inventário documental e provisionamento local' { node --test scripts/catalog-inventory.test.mjs scripts/l11-documentary-extraction.test.mjs scripts/local-postgres-databases.test.mjs }
    if ($EndToEnd) {
        if (!$env:ConnectionStrings__Dualidade -or !$env:Development__SeedPassword) { throw 'E2E exige ConnectionStrings__Dualidade fictícia e Development__SeedPassword.' }
        $env:ASPNETCORE_ENVIRONMENT = 'Development'
        Check 'migração e seed fictício E2E' { & $dotnet run --project src/Dualidade.Api -- --seed-dev }
    }
    Push-Location src/Dualidade.Web
    try {
        Check 'dependências frontend' { npm ci --no-audit --no-fund }
        Check 'lint TypeScript' { npm run lint }
        Check 'build frontend' { npm run build }
        Check 'testes Node do gerador' { node --experimental-strip-types --test scripts/generation-review.test.mjs scripts/generation-alternatives.test.mjs scripts/generation-statistics.test.mjs scripts/combat-score.test.mjs }
        if ($EndToEnd) { $env:DUALIDADE_E2E = '1' }
        Check 'testes Chromium' { npm test }
    } finally { Remove-Item Env:DUALIDADE_E2E -ErrorAction SilentlyContinue; Pop-Location }
    if (!$env:DUALIDADE_TEST_DB) { Write-Warning 'Integração PostgreSQL foi pulada: configure DUALIDADE_TEST_DB para o aceite completo.' }
} finally { Pop-Location }
