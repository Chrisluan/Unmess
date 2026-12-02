[CmdletBinding()]
param(
    [string]$EnvFile,
    [string]$Publicado,
    [switch]$Conferir
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
if (-not $EnvFile) { $EnvFile = Join-Path $Root "backend\.env" }
if (-not $Publicado) { $Publicado = Join-Path $Root "publicado\backend-dotnet" }

if (-not (Test-Path $EnvFile)) { throw "Arquivo de ambiente nao encontrado: $EnvFile" }
$valores = @{}
foreach ($linha in Get-Content -Path $EnvFile -Encoding UTF8) {
    if ($linha -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*?)\s*$') { $valores[$Matches[1]] = $Matches[2].Trim('"') }
}

$obrigatorias = @("DB_HOST", "DB_NAME", "DB_USER", "JWT_SECRET", "JWT_REFRESH_SECRET", "GATEWAY_API_TOKEN", "GATEWAY_WEBHOOK_SECRET")
$faltando = @($obrigatorias | Where-Object { -not $valores[$_] })
if ($faltando.Count -gt 0) { throw "Faltam em ${EnvFile}: $($faltando -join ', ')" }

function Get-Valor([string]$Nome, [string]$Padrao) {
    if ($valores[$Nome]) { return $valores[$Nome] }
    return $Padrao
}

$porta = Get-Valor "PORT" "8080"
$conexao = New-Object System.Data.Common.DbConnectionStringBuilder
$conexao["Server"] = $valores["DB_HOST"]
$conexao["Port"] = Get-Valor "DB_PORT" "3306"
$conexao["Database"] = $valores["DB_NAME"]
$conexao["User ID"] = $valores["DB_USER"]
$conexao["Password"] = Get-Valor "DB_PASS" ""

$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:Database__ConnectionString = $conexao.ConnectionString
$env:JWT_SECRET = $valores["JWT_SECRET"]
$env:JWT_REFRESH_SECRET = $valores["JWT_REFRESH_SECRET"]
$env:Uploads__Directory = Get-Valor "UPLOADS_DIR" (Join-Path $Root "backend\public")
$env:WhatsappGateway__BaseUrl = Get-Valor "GATEWAY_URL" "http://127.0.0.1:8090"
$env:WhatsappGateway__ApiToken = $valores["GATEWAY_API_TOKEN"]
$env:WhatsappGateway__WebhookSecret = $valores["GATEWAY_WEBHOOK_SECRET"]
foreach ($nome in "PUBLIC_ORIGINS", "API_RATE_LIMIT", "ASAAS_API_KEY", "ASAAS_ENV", "ASAAS_WEBHOOK_TOKEN") {
    if ($valores[$nome]) { Set-Item -Path "Env:$nome" -Value $valores[$nome] }
}

$ffmpeg = Get-Valor "FFMPEG_PATH" (Join-Path $Root "backend\node_modules\ffmpeg-static\ffmpeg.exe")
if (Test-Path $ffmpeg) { $env:Media__FfmpegPath = $ffmpeg }
else { Write-Warning "ffmpeg nao encontrado em $ffmpeg; audio e figurinha dependem dele no PATH." }

$esquema = "http"
if ($valores["SSL_CERT_PATH"] -and $valores["SSL_KEY_PATH"] -and (Test-Path $valores["SSL_CERT_PATH"]) -and (Test-Path $valores["SSL_KEY_PATH"])) {
    $env:Kestrel__Certificates__Default__Path = $valores["SSL_CERT_PATH"]
    $env:Kestrel__Certificates__Default__KeyPath = $valores["SSL_KEY_PATH"]
    $esquema = "https"
}

$programa = Join-Path $Publicado "Unmess.Api.exe"
if (-not (Test-Path $programa)) { throw "Backend .NET nao publicado em $Publicado" }
if ($Conferir) {
    Write-Host "Ambiente completo. Subiria $programa em ${esquema}://0.0.0.0:$porta, uploads em $($env:Uploads__Directory)."
    exit 0
}

Set-Location $Publicado
& $programa --urls "${esquema}://0.0.0.0:$porta"
exit $LASTEXITCODE
