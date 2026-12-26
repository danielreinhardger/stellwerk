#Requires -Version 7
<#
.SYNOPSIS
  Builds Stellwerk from the source and installs it to C:\Program Files\Stellwerk with a Start menu entry. Stellwerk.msi does not need this.
.DESCRIPTION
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
# Asked from Windows and not from the variables: any program of yours can set those, also for the part with administrator rights.
$root = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'Stellwerk'
$app = "$root\app"
$log = "$root\install.log"      # the part with administrator rights has no visible window
$link = Join-Path ([Environment]::GetFolderPath('CommonPrograms')) 'Stellwerk.lnk'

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
    $entries = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction Ignore
    if ($entries | Where-Object { $_.DisplayName -eq 'Stellwerk' -and $_.WindowsInstaller }) {
        throw 'Stellwerk was installed with Stellwerk.msi. Remove it under Settings > Apps first.'
    }
    # PowerShell reads these before a script can do anything about it, so there must be none when it gets administrator rights.
    $loads = '^(COR|CORECLR|DOTNET|COMPlus)_(.*PROFIL.*|STARTUP_HOOKS|ADDITIONAL_DEPS|SHARED_STORE|GCName|GCPath|SYSTEM_GLOBALIZATION_APPLOCALICU)$'
    if ($variable = (Get-Item HKCU:\Environment).Property -match $loads | Select-Object -First 1) {
        throw "Your user variable $variable makes programs load a foreign file, with administrator rights as well. Remove it first."
    }
    $shell = (Get-Process -Id $PID).Path
    if (-not $shell.StartsWith([Environment]::GetFolderPath('ProgramFiles') + '\')) {
        throw "This PowerShell is in $shell, where any program can change it. Use one that is installed in Program Files."
    }
    function Quote($text) { "'" + ($text -replace "['\u2018-\u201B]", '$0$0') + "'" }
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
        $dist = Join-Path $PSScriptRoot 'dist'
        if (Test-Path -LiteralPath $dist) { Remove-Item -LiteralPath $dist -Recurse -Force }      # nothing of an older build may slip in
        dotnet publish "$PSScriptRoot\src\Stellwerk" -c Release -o $dist -v q
        if ($LASTEXITCODE) { throw 'The build failed. It needs the .NET 11 SDK and "Desktop development with C++" of the Visual Studio Build Tools.' }
        $step = "-From $(Quote $dist) -Sum $(Get-Sum $dist)"
    }
    # The checksums travel on the command line that you approve, so nobody can swap this script or the files while you read the prompt.
    $code = "`$env:PSModulePath = `$PSHOME + '\Modules'; " +      # not the modules in your Documents
        "`$b = [IO.File]::ReadAllBytes($(Quote $PSCommandPath)); " +
        "if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(`$b)) -ne '$((Get-FileHash -LiteralPath $PSCommandPath).Hash)') { exit 3 }; " +
        "& ([scriptblock]::Create([Text.Encoding]::UTF8.GetString(`$b))) -Elevated $step"
    $p = Start-Process $shell -Verb RunAs -Wait -PassThru -WindowStyle Hidden `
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
    $schtasks = Join-Path ([Environment]::SystemDirectory) 'schtasks.exe'
    foreach ($t in $tasks) { & $schtasks /End /TN $t 2>&1 | Out-Null }
    # Leftovers of an earlier run. Whatever someone holds open stays until next time.
    Get-ChildItem $root -Directory -ErrorAction Ignore | Where-Object Name -Match '^app\.(old|new)' | Remove-Item -Recurse -Force -ErrorAction Ignore
    $id = [guid]::NewGuid().ToString('N')
    $old = "$app.old-$id"; $new = "$app.new-$id"
    if (-not $Uninstall) {
        New-Item $root -ItemType Directory -Force | Out-Null
        Copy-Item -LiteralPath $From $new -Recurse -Force
        # Checked where nobody else can write, so what was checked is what will run.
        if ((Get-Sum $new) -ne $Sum) { throw 'The files were changed after the build, so nothing was installed.' }
    }
    # Move the old copy aside: that fails as a whole if a file is in use, instead of leaving half an app.
    for ($n = 1; Test-Path $app; $n++) {
        try { Move-Item $app $old } catch { if ($n -ge 10) { throw }; Start-Sleep 1 }      # a virus scan can hold a file for a moment
    }
    if ($Uninstall) {
        foreach ($t in $tasks) { & $schtasks /Delete /TN $t /F 2>&1 | Out-Null }
        Remove-Item 'HKLM:\SOFTWARE\Stellwerk' -Recurse -ErrorAction SilentlyContinue
        foreach ($leftover in $link, "$root\answers") { if (Test-Path $leftover) { Remove-Item $leftover -Recurse -Force } }
    }
    else {
        try { Move-Item $new $app }
        catch { if (Test-Path $old) { Move-Item $old $app }; throw }
        # Lets the Stop buttons work without an approval prompt each time. It only stops listed services that nothing uses.
        $setup = Start-Process "$app\Stellwerk.exe" -ArgumentList '--setup' -Wait -PassThru
        if ($setup.ExitCode) { 'The task for stopping without a prompt could not be created. Stellwerk will ask for approval instead.' | Set-Content $log }
        $s = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
        $s.TargetPath = "$app\Stellwerk.exe"; $s.Description = 'Reversible tuning for Windows 11'; $s.Save()
    }
    if (Test-Path $old) { Remove-Item $old -Recurse -Force -ErrorAction Ignore }
    exit 0
}
catch {
    New-Item $root -ItemType Directory -Force | Out-Null
    "$_ (line $($_.InvocationInfo.ScriptLineNumber))" | Set-Content $log
    exit 1
}
