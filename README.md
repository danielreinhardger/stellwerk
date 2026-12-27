# Stellwerk

A native Windows 11 app that shows what runs on your PC without anyone using it, and stops it with one click. It also trims services,
removes apps, installs updates and hardens privacy. Every change is recorded with its previous state, so you can undo it, within the
limits listed [below](#what-undo-can-and-cannot-do).

![Home: processes, services, CPU and memory now and after optimizing, and a list of things that can be stopped](docs/home.png)

> **Before you use it:** Stellwerk changes services, registry values and installed apps. It was built for one PC and has not been tested on
> many others. Read what an entry says before you change it, and have a backup. There is no warranty, see the [licence](LICENSE).

## Install

Download **[Stellwerk.msi](https://github.com/danielreinhardger/stellwerk/releases/latest/download/Stellwerk.msi)** and open it. You need
Windows 11, version 22H2 or newer, on a PC with an Intel or AMD processor. The file is about 4 MB and .NET is not needed. The window is drawn by
the Windows App Runtime from Microsoft, which apps share. If it is missing, Stellwerk offers to get it. A newer version replaces
the old one.

Stellwerk is not signed, because a certificate costs money. So Windows says that it does not know the app. Choose **More info** and then
**Run anyway**. On PCs where Smart App Control is on, it may be blocked.

To remove it, open **Settings > Apps > Installed apps**. Undo your changes first, because only Stellwerk can do that. It reminds you.

**From the source:** this builds and installs it without the .msi file. You need [PowerShell 7](https://aka.ms/powershell), the
[.NET 11 SDK](https://dotnet.microsoft.com/download) and "Desktop development with C++" of the
[Visual Studio Build Tools](https://visualstudio.microsoft.com/downloads/). `Install.ps1 -Uninstall` removes it again.

```powershell
git clone https://github.com/danielreinhardger/stellwerk
.\stellwerk\Install.ps1
```

## Pages

| Page | What it does | Uses |
|---|---|---|
| Home | Counts processes, threads, handles, services, CPU and memory, with a forecast of what optimizing would change. Shows what runs right now that nobody uses, and stops it. Turns printing on when you need it. Can close programs of your choice after each start of Windows | |
| Services | Sets how services start, and says what you lose for each. Turns off Wi-Fi on a PC that always uses a cable, and Intel Dynamic Tuning on a desktop PC | |
| Apps | Uninstalls Store apps and programs | Windows, winget |
| Updates | Updates programs, lists Windows updates and explains failures | winget, Windows Update |
| Windows settings | Quieter search, fewer tips and ads, less starting ahead of time | Values from [Win11Debloat](https://github.com/Raphire/Win11Debloat) |
| Privacy | Turns off telemetry, the link to your phone with contacts and calls, location, or OneDrive: uninstalls the apps, disables the services and scheduled tasks, and sets the policies, all as one change. Shows which parts of the hardening are in place, and previews and applies the rest | [noid-privacy](https://github.com/NexusOne23/noid-privacy) |
| History | Undoes changes | |

## What undo can and cannot do

| Change | Undo |
|---|---|
| Telemetry, phone and contacts, location, OneDrive | Exact for services, tasks and settings. Apps as below |
| Service, Wi-Fi | Exact: start type, and running again if it was running. Works without a network |
| Intel Dynamic Tuning | Exact: on or off, as it was |
| Windows setting | Exact: every registry value as it was, and keys that did not exist are removed again |
| Automatic stopping, closing after each start | Exact: the scheduled task is removed |
| Turning printing on or off on Home | The switch itself. Only when that also changed how the service starts, it is recorded and undone exactly |
| Stopping something on Home | Not recorded. Each entry says when it comes back, and what you open yourself gets a **Start again** button. Unsaved work in a program Stellwerk does not know is lost, so it asks first |
| noid-privacy | Its own sealed backup of that run. Deleted Recall snapshots do not come back |
| Store app | Reinstalled from the local copy or the Store. **Data inside the app is lost** |
| Program | Reinstalled through winget. **Settings may be lost** |
| Program update | Best effort: not every installer allows a downgrade |

If two changes touched the same thing, the newer one has to be undone first.

## What it leaves on your PC

- The program in `C:\Program Files\Stellwerk`, and noid-privacy with its backups there once you use the Privacy page. Do not delete that
  folder while you may still want to undo.
- Undo records and notes in `%LOCALAPPDATA%\Stellwerk`, for each user of the PC separately. They never leave your PC.
- The scheduled task "Stellwerk - stop on request". It runs as SYSTEM so that **Stop** needs no approval each time, and only stops services
  from the list that nothing uses. Two more tasks exist only while closing after each start or automatic stopping is on. Closing after
  each start can only be on for one user of the PC.

On a PC that a company or school manages, Stellwerk recommends nothing and says so. By updating or reinstalling a program you accept its
licence terms.

Stellwerk sends no usage data. It contacts GitHub for noid-privacy, and winget and Windows Update for updates. The Windows App Runtime is
Microsoft's, whose [terms](licenses/WindowsAppSDK.txt) allow it to collect data about its use.

[docs/how-it-works.md](docs/how-it-works.md) explains how it decides that nobody uses something, how approval works, and more.

## Develop

```powershell
dotnet test tests/Stellwerk.Tests
```

[docs/architecture.md](docs/architecture.md) explains how the program is built, which rules it follows and how to split work on it.

`dotnet publish src/Stellwerk -c Release` makes the native program. `dotnet build` is quicker while you work on it, but the result needs .NET.

`Stellwerk.exe --screenshots <folder> [Light|Dark|HighContrast] [width height]` saves a picture of every page without changing anything. Set
`STELLWERK_DATA` to use a separate data folder, and `STELLWERK_WINGET` to run a stand-in instead of winget.

Found a way to misuse it? Please read [SECURITY.md](SECURITY.md) first.

## Credits

- **[noid-privacy](https://github.com/NexusOne23/noid-privacy)** by NexusOne23 (GPL 3.0) does all the hardening on the Privacy page.
  Stellwerk downloads the official release and starts it as a program of its own.
- **[Win11Debloat](https://github.com/Raphire/Win11Debloat)** by Raphire (MIT) worked out the registry values behind the Windows settings.

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists everything by others, with licences.

## Licence

[MIT + NO CLAUDE License (MITNC-1.0)](LICENSE), a text by [The Shop](https://github.com/the-shop/mitnc/tree/v1.0). In short: everyone may use, change,
share and sell Stellwerk as under the MIT licence, except Anthropic and those acting for it. That makes it source-available and not open
source as the Open Source Initiative defines it. The licence text decides, not this summary.

The registry values from Win11Debloat stay under their own [MIT licence](licenses/Win11Debloat.txt).
