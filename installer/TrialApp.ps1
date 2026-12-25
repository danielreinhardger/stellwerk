<#
.SYNOPSIS
  Registers an empty app, so that a test can really remove one, and tells the following steps its name. Only for the computer on which
  GitHub builds a release: it allows apps that nobody signed.
#>
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'This changes a security setting, so it only runs on GitHub.' }
$folder = New-Item "$env:RUNNER_TEMP\trial-app" -ItemType Directory -Force
$unlock = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'
New-Item $unlock -Force | New-ItemProperty -Name AllowDevelopmentWithoutDevLicense -Value 1 -PropertyType DWord -Force | Out-Null
Copy-Item "$env:WINDIR\System32\where.exe" "$folder\app.exe"
$logo = [Convert]::FromBase64String('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==')
[IO.File]::WriteAllBytes("$folder\logo.png", $logo)
Set-Content "$folder\AppxManifest.xml" @'
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
         xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
         xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities">
  <Identity Name="Stellwerk.TrialApp" Publisher="CN=Stellwerk" Version="1.2.3.4" ProcessorArchitecture="x64" />
  <Properties><DisplayName>Trial app</DisplayName><PublisherDisplayName>Stellwerk</PublisherDisplayName><Logo>logo.png</Logo></Properties>
  <Dependencies><TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.22000.0" MaxVersionTested="10.0.26100.0" /></Dependencies>
  <Resources><Resource Language="en-us" /></Resources>
  <Capabilities><rescap:Capability Name="runFullTrust" /></Capabilities>
  <Applications>
    <Application Id="App" Executable="app.exe" EntryPoint="Windows.FullTrustApplication">
      <uap:VisualElements DisplayName="Trial app" Description="Trial app" BackgroundColor="transparent" Square150x150Logo="logo.png"
                          Square44x44Logo="logo.png" />
    </Application>
  </Applications>
</Package>
'@
powershell.exe -NoProfile -Command "Add-AppxPackage -Register '$folder\AppxManifest.xml'; (Get-AppxPackage Stellwerk.TrialApp).PackageFamilyName" |
    Tee-Object -Variable family
if (-not $family) { throw 'The trial app was not registered.' }
"STELLWERK_TRIAL_APP=$(@($family)[-1])" >> $env:GITHUB_ENV
