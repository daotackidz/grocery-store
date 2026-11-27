# Dừng production local (giữ dữ liệu). Thêm -Down để xóa container (volume vẫn giữ).
param([switch]$Down)
$dir = $PSScriptRoot
if (Get-Command tailscale -ErrorAction SilentlyContinue) { tailscale funnel reset }
$compose = @('compose','-f',(Join-Path $dir '..\docker-compose.prod.yml'),'-f',(Join-Path $dir 'docker-compose.local.yml'),'--env-file',(Join-Path $dir '.env'))
if ($Down) { docker @compose down } else { docker @compose stop }
