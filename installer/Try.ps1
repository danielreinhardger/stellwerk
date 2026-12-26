<#
.SYNOPSIS
  Installs, starts, updates and removes Stellwerk with its .msi files. Only for a computer that is thrown away afterwards, such as the one
  on which GitHub builds a release.
#>
param([Parameter(Mandatory)][string]$Older, [Parameter(Mandatory)][string]$Newer)
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'This removes Stellwerk with its tasks, so it only runs on GitHub.' }
$root = "$env:ProgramFiles\Stellwerk"
$app = "$root\app\Stellwerk.exe"
$link = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Stellwerk.lnk"

function Invoke-Msi([string]$mode, [string]$file) {
    $log = "$env:RUNNER_TEMP\msi.log"
    $run = Start-Process msiexec -ArgumentList $mode, "`"$((Resolve-Path $file).Path)`"", '/qn', '/norestart', '/l*v', "`"$log`"" -Wait -PassThru
    if ($run.ExitCode) { Get-Content $log -Tail 80; throw "msiexec $mode ended with $($run.ExitCode)." }
}
function Assert($what, $holds) { if ($holds) { "ok      $what" } else { throw "Not so: $what" } }
function Get-Entry { @(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object DisplayName -EQ 'Stellwerk') }
function Get-Task { Get-ScheduledTask 'Stellwerk - stop on request' -ErrorAction Ignore }

Invoke-Msi /i $Older
$first = Get-Entry
Assert "installed, version $($first.DisplayVersion)" ($first.Count -eq 1 -and (Test-Path $app) -and (Test-Path $link))
Assert 'the task for the Stop buttons is there and runs as SYSTEM' ((Get-Task).Principal.UserId -in 'SYSTEM', 'S-1-5-18')

Invoke-Msi /i $Newer
$second = Get-Entry
Assert "updated to $($second.DisplayVersion), and only one is left" ($second.Count -eq 1 -and $second.DisplayVersion -ne $first.DisplayVersion)
Assert 'the task is still there' (Get-Task)

# What only runs on the normal .NET in the tests, once with the native program and with administrator rights.
function Invoke-Plan([string]$direction, $plan) {
    $file = "$env:RUNNER_TEMP\$([guid]::NewGuid().ToString('N')).json"
    ConvertTo-Json $plan -Depth 5 | Set-Content $file -Encoding utf8NoBOM
    $sum = (Get-FileHash $file).Hash
    $run = Start-Process $app -ArgumentList '--elevated', $direction, "`"$file`"", $sum -Wait -PassThru
    if ($run.ExitCode) { throw "--elevated $direction ended with $($run.ExitCode)." }
    (Get-Content "$root\answers\$([IO.Path]::GetFileNameWithoutExtension($file))\result.json" -Raw | ConvertFrom-Json).Items
}
$service = 'DiagTrack'
$before = (Get-Service $service).StartType
$step = @{ Op = 'service'; Target = $service; Before = "$before"; After = 'Manual' }
$done = Invoke-Plan Apply @{ Title = 'Trial'; Items = @($step) }
Assert "a plan sets $service from $before to Manual" ($done.Status -eq 'Done' -and (Get-Service $service).StartType -eq 'Manual')
$undone = Invoke-Plan Undo @{ Title = 'Trial'; Items = @($step + @{ Status = 'Done' }) }
Assert 'undo puts it back' ($undone.Status -eq 'Undone' -and (Get-Service $service).StartType -eq $before)
$refused = Invoke-Plan Apply @{ Title = 'Trial'; Items = @(@{ Op = 'service'; Target = 'RpcSs'; Before = 'Automatic'; After = 'Disabled' }) }
Assert "a service that Windows needs is refused: $($refused.Message)" ($refused.Status -eq 'Failed' -and (Get-Service RpcSs).StartType -eq 'Automatic')
# With this variable, .NET would load a file of someone's choice, or end the program when there is none.
$env:DOTNET_SYSTEM_GLOBALIZATION_APPLOCALICU = 'missing:1'
try { $done = Invoke-Plan Apply @{ Title = 'Trial'; Items = @($step) } } finally { $env:DOTNET_SYSTEM_GLOBALIZATION_APPLOCALICU = $null }
Assert 'the part with administrator rights forgets the variables of the user before they count' ($done.Status -eq 'Done')
Set-Service $service -StartupType $before

# Without the Windows App Runtime, the app offers to get it. It would wait for an answer here, so it is ended.
$run = Start-Process $app -PassThru
Start-Sleep 10
$run.Refresh()
Assert 'without the Windows App Runtime there is a message and no window' `
    (-not $run.HasExited -and $run.MainWindowTitle -eq 'Stellwerk' -and $run.Modules.ModuleName -notcontains 'Microsoft.UI.Xaml.dll')
$run.Kill()
# The build has it in the version that the app needs.
$runtime = Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.windowsappsdk.runtime\*\tools\MSIX\win10-x64\*.msix"
Assert 'the build has the Windows App Runtime' $runtime
foreach ($part in $runtime | Sort-Object Length -Descending) { powershell.exe -NoProfile -Command "Add-AppxPackage '$($part.FullName)'" }

$pictures = "$env:RUNNER_TEMP\pictures"
$run = Start-Process $app -ArgumentList '--screenshots', $pictures, 'Dark', '1160', '860' -PassThru
Assert 'the app starts and draws every page' ($run.WaitForExit(120000) -and (Test-Path "$pictures\x-narrow.png"))

New-Item "$root\answers", "$root\noid-privacy" -ItemType Directory -Force | Out-Null
Set-Content "$root\answers\old.log", "$root\noid-privacy\backup.txt" 'x'
Invoke-Msi /x $Newer
Assert 'removed, with its entry, folder and link' ((Get-Entry).Count -eq 0 -and -not (Test-Path "$root\app") -and -not (Test-Path $link))
Assert 'the task and the answers are gone' (-not (Get-Task) -and -not (Test-Path "$root\answers"))
Assert 'the backups of noid-privacy are still there' (Test-Path "$root\noid-privacy\backup.txt")
