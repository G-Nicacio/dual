param([Parameter(Mandatory)][string]$Email, [Parameter(Mandatory)][string]$Name)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
Push-Location $repo
try {
    if (Test-Path '.env') {
        foreach ($line in Get-Content '.env') {
            if ($line -match '^([A-Za-z_][A-Za-z0-9_]*)=(.*)$') { [Environment]::SetEnvironmentVariable($Matches[1], $Matches[2], 'Process') }
        }
    }
    $secret = Read-Host 'Senha (12 a 128 caracteres)' -AsSecureString
    $env:Provision__Email = $Email
    $env:Provision__Name = $Name
    $env:Provision__Password = ConvertFrom-SecureString $secret -AsPlainText
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $dotnet = if (Test-Path '.tools/dotnet/dotnet.exe') { (Resolve-Path '.tools/dotnet/dotnet.exe').Path } else { 'dotnet' }
    & $dotnet run --project src/Dualidade.Api -- --provision-user
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao provisionar conta.' }
} finally {
    Remove-Item Env:Provision__Email,Env:Provision__Name,Env:Provision__Password -ErrorAction SilentlyContinue
    Pop-Location
}
