# Tạo 2 Scheduled Task chạy dưới user hiện tại: GroceryProd-Start (khi đăng nhập) và GroceryProd-Health (mỗi 5 phút).
param([switch]$Uninstall)
$names = 'GroceryProd-Start', 'GroceryProd-Health'
if ($Uninstall) {
  foreach ($n in $names) { Unregister-ScheduledTask -TaskName $n -Confirm:$false -ErrorAction SilentlyContinue }
  Write-Host 'Đã gỡ 2 task'; return
}
$user = "$env:USERDOMAIN\$env:USERNAME"
$ps = 'conhost.exe'
# -WindowStyle Hidden vẫn chớp cửa sổ khi Task Scheduler chạy; conhost --headless chạy PowerShell không hiện cửa sổ.
$common = '--headless powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File'
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 15)

$t1 = New-ScheduledTaskTrigger -AtLogOn -User $user
$t1.Delay = 'PT1M'
$a1 = New-ScheduledTaskAction -Execute $ps -Argument "$common `"$PSScriptRoot\start.ps1`" -NoBuild" -WorkingDirectory $PSScriptRoot
Register-ScheduledTask -TaskName $names[0] -Trigger $t1 -Action $a1 -Principal $principal -Settings $settings -Force | Out-Null

$t2 = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 5)
$a2 = New-ScheduledTaskAction -Execute $ps -Argument "$common `"$PSScriptRoot\healthcheck.ps1`"" -WorkingDirectory $PSScriptRoot
Register-ScheduledTask -TaskName $names[1] -Trigger $t2 -Action $a2 -Principal $principal -Settings $settings -Force | Out-Null
Write-Host 'Đã tạo GroceryProd-Start và GroceryProd-Health'
