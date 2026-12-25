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

$pictures = "$env:RUNNER_TEMP\pictures"
$run = Start-Process $app -ArgumentList '--screenshots', $pictures, 'Dark', '1160', '860' -PassThru
Assert 'the app starts and draws every page' ($run.WaitForExit(120000) -and (Test-Path "$pictures\History.png"))

New-Item "$root\answers", "$root\noid-privacy" -ItemType Directory -Force | Out-Null
Set-Content "$root\answers\old.log", "$root\noid-privacy\backup.txt" 'x'
Invoke-Msi /x $Newer
Assert 'removed, with its entry, folder and link' ((Get-Entry).Count -eq 0 -and -not (Test-Path "$root\app") -and -not (Test-Path $link))
Assert 'the task and the answers are gone' (-not (Get-Task) -and -not (Test-Path "$root\answers"))
Assert 'the backups of noid-privacy are still there' (Test-Path "$root\noid-privacy\backup.txt")
