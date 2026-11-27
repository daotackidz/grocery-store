# Kiểm tra production local; tự sửa tối đa 3 lần liên tiếp rồi chỉ ghi log. Chạy định kỳ bởi task GroceryProd-Health.
$ErrorActionPreference = 'Continue'
$dir = $PSScriptRoot
$logDir = Join-Path $dir 'logs'
New-Item -ItemType Directory -Force $logDir | Out-Null
$log = Join-Path $logDir ("health-{0}.log" -f (Get-Date -Format yyyyMMdd))
$stateFile = Join-Path $logDir 'health-state.txt'
function Log($m) {
  if ((Test-Path $log) -and (Get-Item $log).Length -gt 512KB) { Move-Item $log "$log.old" -Force }
  Add-Content -Path $log -Value ("{0} {1}" -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $m)
}
Get-ChildItem $logDir -Filter 'health-*.log*' | Where-Object LastWriteTime -lt (Get-Date).AddDays(-14) | Remove-Item -ErrorAction SilentlyContinue
# Tailscale mới cài có thể chưa nằm trong PATH của phiên này.
if (-not (Get-Command tailscale -ErrorAction SilentlyContinue) -and (Test-Path "$env:ProgramFiles\Tailscale\tailscale.exe")) { $env:Path += ";$env:ProgramFiles\Tailscale" }
function Get-Code($url) { try { (Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 10).StatusCode } catch { 0 } }
function Get-PublicUrl {
  if (-not (Get-Command tailscale -ErrorAction SilentlyContinue)) { return $null }
  $o = (tailscale funnel status 2>&1 | Out-String)
  if ($o -match '(https://\S+\.ts\.net)') { return $Matches[1] } else { return $null }
}
$fails = 0
if (Test-Path $stateFile) { $fails = [int](Get-Content $stateFile -Raw) }
$localOk = ((Get-Code 'http://127.0.0.1:8088/health') -eq 200)
$funnelOk = $true
$url = Get-PublicUrl
if ($localOk) { $funnelOk = [bool]($url -and ((Get-Code "$url/health") -eq 200)) }
if ($localOk -and $funnelOk) {
  Log 'OK local=200 funnel=200'
  Set-Content $stateFile 0
  exit 0
}
Log "LOI local=$localOk funnel=$funnelOk"
if ($fails -ge 3) { Log "Da sua $fails lan lien tiep khong duoc, chi ghi log"; exit 1 }
Set-Content $stateFile ($fails + 1)
# Biến máy không được đè .env khi compose nội suy.
Remove-Item Env:AZURE_STORAGE_CONNECTION_STRING, Env:AZURE_STORAGE_CONTAINER -ErrorAction SilentlyContinue
if (-not $localOk) {
  $compose = @('compose','-f',(Join-Path $dir '..\docker-compose.prod.yml'),'-f',(Join-Path $dir 'docker-compose.local.yml'),'--env-file',(Join-Path $dir '.env'))
  docker @compose up -d 2>&1 | Out-Null
  Log "compose up -d exit=$LASTEXITCODE"
  for ($i = 0; $i -lt 20 -and (Get-Code 'http://127.0.0.1:8088/health') -ne 200; $i++) { Start-Sleep 3 }
  Log ("sau sua local=" + (Get-Code 'http://127.0.0.1:8088/health'))
}
if (Get-Command tailscale -ErrorAction SilentlyContinue) {
  tailscale funnel --bg 8088 2>&1 | Out-Null
  Log "funnel --bg 8088 exit=$LASTEXITCODE"
  Start-Sleep 5
  $url = Get-PublicUrl
  if ($url) { Log ("sau sua funnel=" + (Get-Code "$url/health")) } else { Log 'sau sua funnel: khong co URL' }
}
