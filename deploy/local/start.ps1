# Khởi động production local: tạo .env nếu thiếu, compose up, chờ /health, bật Funnel nếu có tailscale.
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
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
$compose = @('compose','-f',(Join-Path $dir '..\docker-compose.prod.yml'),'-f',(Join-Path $dir 'docker-compose.local.yml'),'--env-file',$envFile)
Push-Location (Join-Path $dir '..\..\src\web')
if (-not (Test-Path node_modules)) { npm ci }
npm run build
Pop-Location
docker @compose up -d --build
for ($i = 0; $i -lt 40; $i++) {
  try { if ((Invoke-WebRequest http://127.0.0.1:8088/health -UseBasicParsing).StatusCode -eq 200) { Write-Host 'Web + API OK'; break } } catch { Start-Sleep 3 }
}
if (Get-Command tailscale -ErrorAction SilentlyContinue) {
  tailscale funnel --bg 8088
  tailscale funnel status
} else { Write-Host 'Chưa có tailscale: chỉ chạy ở 127.0.0.1:8088' }
