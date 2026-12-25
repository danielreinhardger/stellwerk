#Requires -Version 7
<#
.SYNOPSIS
  Installs Stellwerk to C:\Program Files\Stellwerk with a Start menu entry.
.DESCRIPTION
  In the download from GitHub the app is ready next to this script. In a copy of the source it is built first.
  Program Files, because Stellwerk starts itself with administrator rights and should not sit where any program can replace it.
  The installer also adds a scheduled task without a schedule, which stops unused services when you click Stop.
.PARAMETER Uninstall
  Removes the program and its tasks. Your undo records in %LOCALAPPDATA%\Stellwerk and the noid-privacy backups stay.
.PARAMETER Force
  Uninstalls although changes are still in force that only Stellwerk can undo.
.PARAMETER Elevated
  Only used by the script itself, for the part that runs with administrator rights. From and Sum belong to it.
#>
param([switch]$Uninstall, [switch]$Force, [switch]$Elevated, [string]$From, [string]$Sum)
$ErrorActionPreference = 'Stop'
$root = "$env:ProgramFiles\Stellwerk"
$app = "$root\app"
$log = "$root\install.log"      # the part with administrator rights has no visible window
$link = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Stellwerk.lnk"

# One checksum for a whole folder: what is in it and what it is called.
function Get-Sum($folder) {
    [string[]]$lines = Get-ChildItem -LiteralPath $folder -Recurse -File -Force | ForEach-Object {
        "$([IO.Path]::GetRelativePath($folder, $_.FullName)) $((Get-FileHash -LiteralPath $_.FullName).Hash)"
    }
    [Array]::Sort($lines, [StringComparer]::Ordinal)
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($lines -join "`n")))
}

if (-not $Elevated) {
    # Checked before anything is touched: files of a running program cannot be replaced.
    if (Get-Process Stellwerk -ErrorAction SilentlyContinue | Where-Object Path -Like "$app\*") { throw 'Stellwerk is open. Close it, then run this again.' }
    function Quote($text) { "'" + $text.Replace("'", "''") + "'" }
    if ($Uninstall) {
        $active = @(Get-ChildItem "$env:LOCALAPPDATA\Stellwerk\journal" -Filter *.json -ErrorAction Ignore | Where-Object {
            try { $record = Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json } catch { return $true }      # damaged, so nobody knows
            -not $record.Undone -and ($record.Items | Where-Object Status -In 'Done', 'Pending')
        }).Count
        if ($active -and -not $Force) {
            throw "$active changes are still in force, and only Stellwerk can undo them. Undo them under History first, or run this again with -Force."
        }
        $step = '-Uninstall'
    }
    else {
        if ([Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') { throw 'Stellwerk only runs on PCs with an Intel or AMD processor.' }
        $dist = Join-Path $PSScriptRoot 'app'
        if (-not (Test-Path -LiteralPath $dist)) {
            $dist = Join-Path $PSScriptRoot 'dist'
            if (Test-Path -LiteralPath $dist) { Remove-Item -LiteralPath $dist -Recurse -Force }      # nothing of an older build may slip in
            dotnet publish "$PSScriptRoot\src\Stellwerk" -c Release -r win-x64 --self-contained false -o $dist -v q
            if ($LASTEXITCODE) { throw 'The build failed.' }
        }
        if (-not (Test-Path "$env:ProgramFiles\dotnet\shared\Microsoft.WindowsDesktop.App\11.*")) {
            throw 'Stellwerk needs the .NET 11 Desktop Runtime. Get it with: winget install --exact --id Microsoft.DotNet.DesktopRuntime.11'
        }
        $step = "-From $(Quote $dist) -Sum $(Get-Sum $dist)"
    }
    # The checksums travel on the command line that you approve, so nobody can swap this script or the files while you read the prompt.
    $code = "`$b = [IO.File]::ReadAllBytes($(Quote $PSCommandPath)); " +
        "if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(`$b)) -ne '$((Get-FileHash -LiteralPath $PSCommandPath).Hash)') { exit 3 }; " +
        "& ([scriptblock]::Create([Text.Encoding]::UTF8.GetString(`$b))) -Elevated $step"
    $p = Start-Process (Get-Process -Id $PID).Path -Verb RunAs -Wait -PassThru -WindowStyle Hidden `
        -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command', "`"$code`""
    $notes = if (Test-Path $log) { Get-Content $log -Raw }
    if ($p.ExitCode) { throw "This did not work (code $($p.ExitCode)). $notes" }
    if ($Uninstall) { 'Stellwerk was removed. Undo records and backups are still there.' } else { "Installed. Open Stellwerk from the Start menu. $notes" }
    return
}

# From here on with administrator rights. Asked by its id, because the name of the group is translated.
$me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { exit 2 }
try {
    if (Test-Path $log) { Remove-Item $log -Force }
    $tasks = 'Stellwerk - stop idle services', 'Stellwerk - stop on request', 'Stellwerk - close after start'
    # schtasks, because the ScheduledTasks cmdlets fail in an elevated PowerShell from the Store.
    foreach ($t in $tasks) { schtasks.exe /End /TN $t 2>&1 | Out-Null }
    # Move the old copy aside first: that fails as a whole if a file is in use, instead of leaving half an app.
    $old = "$app.old"
    if (Test-Path $old) { Remove-Item $old -Recurse -Force }
    for ($n = 1; Test-Path $app; $n++) {
        try { Move-Item $app $old } catch { if ($n -ge 10) { throw }; Start-Sleep 1 }      # a virus scan can hold a file for a moment
    }
    if ($Uninstall) {
        foreach ($t in $tasks) { schtasks.exe /Delete /TN $t /F 2>&1 | Out-Null }
        Remove-Item 'HKLM:\SOFTWARE\Stellwerk' -Recurse -ErrorAction SilentlyContinue
        foreach ($leftover in $link, "$root\answers") { if (Test-Path $leftover) { Remove-Item $leftover -Recurse -Force } }
    }
    else {
        try {
            New-Item $root -ItemType Directory -Force | Out-Null
            Copy-Item -LiteralPath $From $app -Recurse -Force
            # Checked where nobody else can write, so what was checked is what will run.
            if ((Get-Sum $app) -ne $Sum) { throw 'The files were changed on the way, so nothing was installed.' }
            Get-ChildItem -LiteralPath $app -Recurse -File | Unblock-File      # Windows marks files from a download, and would ask at every start
        }
        catch { if (Test-Path $app) { Remove-Item $app -Recurse -Force }; if (Test-Path $old) { Move-Item $old $app }; throw }
        # Lets the Stop buttons work without an approval prompt each time. It only stops listed services that nothing uses.
        $setup = Start-Process "$app\Stellwerk.exe" -ArgumentList '--setup' -Wait -PassThru
        if ($setup.ExitCode) { 'The task for stopping without a prompt could not be created. Stellwerk will ask for approval instead.' | Set-Content $log }
        $s = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
        $s.TargetPath = "$app\Stellwerk.exe"; $s.Description = 'Reversible tuning for Windows 11'; $s.Save()
    }
    if (Test-Path $old) { Remove-Item $old -Recurse -Force }
    exit 0
}
catch {
    New-Item $root -ItemType Directory -Force | Out-Null
    "$_ (line $($_.InvocationInfo.ScriptLineNumber))" | Set-Content $log
    exit 1
}
