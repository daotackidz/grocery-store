# Khởi động production local: tạo .env nếu thiếu, compose up, chờ /health, bật Funnel nếu có tailscale.
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
$logDir = Join-Path $dir 'logs'
New-Item -ItemType Directory -Force $logDir | Out-Null
Get-ChildItem $logDir -Filter 'start-*.log' -ErrorAction SilentlyContinue | Where-Object LastWriteTime -lt (Get-Date).AddDays(-14) | Remove-Item -ErrorAction SilentlyContinue
Start-Transcript -Path (Join-Path $logDir ("start-{0}.log" -f (Get-Date -Format yyyyMMdd))) -Append | Out-Null
$envFile = Join-Path $dir '.env'
function New-Secret([int]$bytes) {
  $b = New-Object byte[] $bytes
  [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
  [Convert]::ToBase64String($b)
}
if (-not (Test-Path $envFile)) {
  $t = Get-Content (Join-Path $dir '.env.example') -Raw
  $t = $t -replace '(?m)^JWT_KEY=.*$', ("JWT_KEY=" + (New-Secret 48))
  $t = $t -replace '(?m)^POSTGRES_PASSWORD=.*$', ("POSTGRES_PASSWORD=" + ((New-Secret 24) -replace '[^A-Za-z0-9]', 'x'))
  Set-Content -Path $envFile -Value $t -NoNewline
  Write-Host "Đã tạo $envFile"
}
# Biến môi trường máy (nếu có) sẽ đè .env khi compose nội suy; xóa trong phiên này để dùng giá trị trong .env.
Remove-Item Env:AZURE_STORAGE_CONNECTION_STRING, Env:AZURE_STORAGE_CONTAINER -ErrorAction SilentlyContinue
# Tailscale mới cài có thể chưa nằm trong PATH của phiên này.
if (-not (Get-Command tailscale -ErrorAction SilentlyContinue) -and (Test-Path "$env:ProgramFiles\Tailscale\tailscale.exe")) { $env:Path += ";$env:ProgramFiles\Tailscale" }
$compose = @('compose','-f',(Join-Path $dir '..\docker-compose.prod.yml'),'-f',(Join-Path $dir 'docker-compose.local.yml'),'--env-file',$envFile)
if (-not $NoBuild) {
  Push-Location (Join-Path $dir '..\..\src\web')
  if (-not (Test-Path node_modules)) { npm ci }
  npm run build
  Pop-Location
}
# Chờ Docker engine sẵn sàng (tối đa 5 phút) vì sau khi đăng nhập Docker Desktop khởi động chậm.
$ready = $false
for ($i = 0; $i -lt 60; $i++) {
  try { docker info *> $null; if ($LASTEXITCODE -eq 0) { $ready = $true; break } } catch {}
  Start-Sleep 5
}
if (-not $ready) { Write-Host 'Docker engine chưa sẵn sàng sau 5 phút'; Stop-Transcript | Out-Null; exit 1 }
if ($NoBuild) { docker @compose up -d } else { docker @compose up -d --build }
for ($i = 0; $i -lt 40; $i++) {
  try { if ((Invoke-WebRequest http://127.0.0.1:8088/health -UseBasicParsing).StatusCode -eq 200) { Write-Host 'Web + API OK'; break } } catch { Start-Sleep 3 }
}
if (Get-Command tailscale -ErrorAction SilentlyContinue) {
  tailscale funnel --bg 8088
  tailscale funnel status
} else { Write-Host 'Chưa có tailscale: chỉ chạy ở 127.0.0.1:8088' }
Stop-Transcript | Out-Null
