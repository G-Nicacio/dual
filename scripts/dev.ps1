param([ValidateSet('migrate', 'api', 'web', 'backup')][string]$Target = 'api')
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
Push-Location $repo
try {
    if (Test-Path '.env') {
        foreach ($line in Get-Content '.env') {
            if ($line -match '^([A-Za-z_][A-Za-z0-9_]*)=(.*)$') { [Environment]::SetEnvironmentVariable($Matches[1], $Matches[2], 'Process') }
        }
    }
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $dotnet = if (Test-Path '.tools/dotnet/dotnet.exe') { (Resolve-Path '.tools/dotnet/dotnet.exe').Path } else { 'dotnet' }
    switch ($Target) {
        'migrate' { & $dotnet run --project src/Dualidade.Api -- --seed-dev }
        'backup' {
            $folder = New-Item -ItemType Directory -Force '.tools/backups'
            & $dotnet run --project src/Dualidade.Api -- --backup (Join-Path $folder.FullName "dualidade-$(Get-Date -Format yyyyMMdd-HHmmss).zip")
        }
        'api' { & $dotnet run --project src/Dualidade.Api --no-launch-profile -- --urls http://127.0.0.1:5080 }
        'web' { npm --prefix src/Dualidade.Web run dev }
    }
    if ($LASTEXITCODE -ne 0) { throw "Falha ao executar $Target" }
} finally { Pop-Location }
