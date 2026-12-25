# Third-party notices

Stellwerk itself is under the [MIT + NO CLAUDE License (MITNC-1.0)](LICENSE), whose text is by
[The Shop](https://github.com/the-shop/mitnc/tree/v1.0). This page lists everything by others that it contains, needs or starts.

## Contained in the source

| Work | By | Licence | What is used |
|---|---|---|---|
| [Win11Debloat](https://github.com/Raphire/Win11Debloat) | Raphire | MIT, [full text](licenses/Win11Debloat.txt) | The registry values behind the Windows settings, in `src/Stellwerk.Core/Catalog/settings.json`. Titles, descriptions and code are Stellwerk's own |

## Added when you build it

These are not in the source. NuGet downloads them, and the build puts them next to `Stellwerk.exe`.

| File | By | Licence |
|---|---|---|
| `System.ServiceProcess.ServiceController.dll` | Microsoft, .NET | [MIT](https://github.com/dotnet/dotnet/blob/main/LICENSE.TXT) |
| `WinRT.Runtime.dll` ([C#/WinRT](https://github.com/microsoft/CsWinRT)) | Microsoft | [MIT](https://github.com/microsoft/CsWinRT/blob/master/LICENSE) |
| `Microsoft.Windows.SDK.NET.dll` | Microsoft | [Windows SDK licence terms](https://aka.ms/WinSDKLicenseURL) |

The .NET Desktop Runtime has to be installed separately. The tests also use [xUnit](https://github.com/xunit/xunit) (Apache 2.0) and
[Microsoft.NET.Test.Sdk](https://github.com/microsoft/vstest) (MIT). Neither becomes part of the program.

## Started as separate programs

Nothing of these is contained here, and Stellwerk does not change them.

| Program | By | Licence | How |
|---|---|---|---|
| [noid-privacy](https://github.com/NexusOne23/noid-privacy) | NexusOne23 | GPL 3.0 | Downloaded from its official GitHub release when you first use the Privacy page, checked against the SHA-256 that is written down in the source of Stellwerk, and started as a program of its own. All the hardening on that page is its work |
| [winget](https://github.com/microsoft/winget-cli) | Microsoft | MIT | Comes with Windows. Installs, updates and removes programs |

## Pictures and fonts

The app icon was drawn for Stellwerk. Symbols come from the Segoe Fluent Icons font that is part of Windows. Icons of programs are read
from the programs on your PC while Stellwerk runs. No font and no icon file of others is contained here.

The picture `docs/home.png` shows Stellwerk with icons of programs on the author's PC, which belong to their owners. The penguin of WSL is based on
Tux by Larry Ewing (lewing@isc.tamu.edu), drawn with The GIMP.

## Names

Windows, Edge, Office, Xbox and Hyper-V are trademarks of Microsoft. NVIDIA, Steam, Epic Games, EA, Ubisoft, GOG and other names
belong to their owners and are only used to say what something is. Stellwerk is not connected to or endorsed by any of them.
