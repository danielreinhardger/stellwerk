# Architecture

How Stellwerk is built, and why. Read this before you change the structure.

## What the program has to do

Everything Stellwerk does is one of four things:

1. **Look** at the PC: processes, services, CPU, registry values, installed apps, updates.
2. **Judge** what it saw against a list of rules: this is unused, that is recommended.
3. **Change** something so that it can be undone.
4. **Show** all of this and ask before changing anything.

Three facts shape the rest:

- **Undo is the promise.** The previous state must be on disk before the first change, and an undo record from last year must still work.
- **The window has no administrator rights.** Administrator protection may run elevated programs under another account, so elevated code must be told whose settings it changes and must not trust what it is told.
- **Looking is slow and runs all the time.** It may never hold up the window, and it may not cost more than it saves.
- **The window belongs to WinUI.** What it needs is memory and time of Windows and not of .NET. So that is where to save, see
  [What it needs](#what-it-needs).

## Rules

- **Looking, judging and changing are separate.** Judging gets everything it needs handed to it, so it can be tested without a PC in the right state.
- **Dependencies point one way.** A part only knows the parts below it. `SourceRules` in the tests checks this.
- **Each kind of change is described in one place**: how to plan it, read it, apply it and undo it. Pages never put change records together themselves.
- **No hidden state.** What a class needs comes in through its constructor. `App.xaml.cs` is the only place that puts the parts together. Only the lists in `Catalog` are static, because they never change.
- **Pages show, models decide.** Whatever a page says or does sits in a model without controls, and is tested there. Code behind a page is for focus, animation and visibility.
- **Names instead of codes.** No string prefixes that have to be cut off, no numbers from Windows headers without a name.
- **One statement per line, at most 140 columns.**

## Parts

```
Stellwerk            the window (WinUI 3)
  Home Lists Privacy History      one folder per page: a view and its model
  Details                         what an entry says when you open it
  Shell                           window, navigation, messages, dialog, running a batch, the Windows App Runtime
  Common                          what several pages share
  Theme.xaml                      the few styles that WinUI does not have

Stellwerk.Core       everything without a window
  Topics                          what belongs together in several of the folders below, such as telemetry
  Running                         what runs, who uses it, stopping it, the forecast
  Services Settings Apps Updates Privacy     one folder per thing that can be changed
  Changes                         undo records, the engine, administrator rights
  Pc                              plain access to Windows, without opinions
  Common                          JSON, folders, checksums
```

Who may use whom in `Stellwerk.Core`:

| Part | May use |
|---|---|
| Common | nothing |
| Pc | Common |
| Changes | Common, Pc |
| Services, Settings, Apps, Updates, Privacy | Common, Pc, Changes |
| Running | all of the above |
| Topics | all of the above |

Each part names the types that it stores as JSON next to them (`ChangesJson`, `SettingsJson` and so on), because a native program cannot look
at types while it runs. A type without that does not compile.

`Pc` answers questions such as "what is the start type of this service". It does not know which services matter. That knowledge sits in the folder of the feature, next to its list in `Catalog`.

## How a change runs

```
page    -> ListSource.Plan(rows)      change items, made by the operation they belong to
        -> Worker                     asks, runs the batch, shows the message
           BatchStep                  a change with the row and the line of the question that stand for it
           BatchProgress              hears of each step; BlockProgress reads the log of the helper instead
           BatchDisplay               shows both the same way, on the rows and in the message
           OutcomeList, BatchReport   what became of each (Operation.ResultsOf), and the message about it
        -> Engine.ApplyAsync          1. Operation.Prepare   notes the present state
                                      2. Journal.Save        on disk before anything changes
                                      3. Operation.Apply     one step after the other
        -> UacElevator                steps with administrator rights, as one block
        -> ElevatedHelper             the same program again, for this one plan
```

- An `Operation` is one kind of change. A new kind means one new class and one line in `Operations.All`.
- The plan is a file. The SHA-256 of what was written travels on the command line, so nobody can swap the plan between approval and
  execution.
- The helper writes its log and result to a folder of its own in `C:\Program Files\Stellwerk\answers`, which other users cannot open
  (`ProtectedFolder`): holding a file open is enough to stop whoever wants to read or delete it. A file that is written with administrator
  rights must not be in a folder where a normal program could put a link to somewhere else.
- noid-privacy does a part of its work as the signed-in user and not as the administrator, so that user may read its folder while others
  cannot open it. It can still be changed only by administrators.
- Only administrators can check what noid-privacy has set up, so the helper notes the result in that folder (`NoidCheckNote`) and the page
  reads it. The helper deletes the note before it changes anything, so an interrupted run leaves no note instead of a wrong one.
- The helper trusts neither plan nor undo record, because any program of the user can write both. It never touches a service that Windows
  needs, no driver, only disables services from the list, only sets registry values as `settings.json` has them, only runs the
  noid-privacy release that is written down in the source, and refuses steps that need no administrator rights. Wi-Fi is the one service
  Windows may need that it turns off, and only while it finds a cable itself. Intel Dynamic Tuning is the one part of a driver that it
  turns off, and only on a PC without a battery.
- The user's environment variables are not trusted either. The helper empties them before it does anything else, what it starts gets
  `CleanEnvironment`, and before the window asks for approval, it looks for variables that make .NET load a file. Paths from a plan have to be on this PC (`LocalPath`), and settings have to
  belong to the user in front of the screen (`Account`).
- The window refuses to open with administrator rights. It starts winget, opens programs again and follows links, all of which any program
  of the user can replace.
- Undo records belong to one user and are in that user's profile, where other users of the PC cannot plant any.
- Any user may start the task for "stop on request" with any argument. So the program ends when it gets arguments it does not expect, and
  never falls back to opening the window, which would then run as SYSTEM.
- Progress is not part of the undo record. It goes to an `IRunObserver`, and calls come from a background thread.

## What runs without a window

| Switch | Started by | Rights | Does |
|---|---|---|---|
| `--elevated` | the window | administrator | one plan that the user approved |
| `--setup` | the installer | administrator | creates the task for `--stop-now` |
| `--ask-remove` | the installer | the user's normal rights | asks whether to go on when changes are still in force |
| `--remove` | the installer | administrator | removes the tasks and the answers |
| `--stop-now` | a task on request | SYSTEM | stops services from the list that nobody uses |
| `--stop-idle` | a task every 5 minutes, off at first | SYSTEM | the same, after 10 minutes without use |
| `--after-start` | a task at sign-in, off at first | the user's normal rights | closes what the user chose |

`--after-start` has no special rights on purpose. It reads a file that any program of the user can change, and it reaches services only
through the task for `--stop-now`, which checks every name itself.

## The window

It is WinUI 3, and looks and behaves the way WinUI does. `Theme.xaml` only has what WinUI lacks.

- **Models know nothing of WinUI.** They have texts, a `Tone`, a `Glyph`, and pictures as pixels (`Picture`). `Common/Show.cs` turns that into
  something that can be seen, as functions that the pages call in their bindings. So tests need no window and no Windows App Runtime.
- **Almost everything on a page is a `Card`**: symbol, title, text, something on the right, and details that fold open. WinUI has its
  `Expander` for this, but one takes about 0.3 MB, and lists are long. Long lists are an `ItemsRepeater`, which only draws what is visible.
- **A page keeps its model, not its view.** Every visit makes a new view, which takes about 10 ms. When views were kept, looking at every page
  once took 40 MB. So whatever has to be the same when someone comes back is in the model (order, search, what is open) or in `PageView`
  (how far down). Whether a page is on screen is told by the `Navigation`, because a view tells late that it is gone.
- **`Tidying`** gives memory back after that. The controls are memory of Windows, which .NET does not see, so it would not hurry. It takes two
  rounds: the first lets go of the controls, the second finds what they had held.
- **Nothing that moves in anything that repeats.** Pictures that can move (`AnimatedIcon`, `ProgressRing`) take 0.3 to 0.45 MB each, also
  while they stand still. The check box of WinUI has one, which is why lists have `RowCheckBox`, and rings are only made with `x:Load`.
- **`WindowThread`** carries everything that goes on after waiting. Windows would end the program without a word when that fails.
- **`Observable`** tells the window about changes on the window's own thread. Models may change from any thread, lists may not.

What the compiler does not tell, and what cost time once:

- When a value becomes null, a binding that hands it to a function is skipped, unless it has a `FallbackValue`. Rows are used again while
  scrolling, so a row then shows the picture of another one. A test looks for this.
- Lists only reach the window through `Show.List`, or have to be named in `Show.cs`. Others fail in the native program with "The parameter is
  incorrect". A test looks for this too.
- The native program leaves out types that nothing uses. `x is OverlappedPresenter` is then false without a word, so objects that WinUI hands
  over as a base type need `As<T>()`.
- `x:Load` finds its element by name, and in the rows of an `ItemsControl` it does not. In those of an `ItemsRepeater` it does. A test looks
  for this. A function that makes the element or returns null works in both.
- When the page changes, `Loaded` of the new one comes before `Unloaded` of the old one.
- Freed memory of Windows stays with the program until `HeapSetInformation` asks for it. That was 7 MB after a look at every page.
- Types that a page uses may not have public `init` properties, so records declare theirs.
- WinUI only gives its look to its own controls. One that is made from them, such as `RowCheckBox`, has to name its style, or it gets the
  template of Windows 10 with other parts in it.
- An exception while the page is laid out ends the program with 0xC000027B, and nothing can catch it. No test sees that, because none opens
  a window. So let the native program go through all pages once before a release: `--screenshots` does that.
- A `ProgressBar` slides to each new value. On Home, that took more CPU than looking at the whole PC.
- A `StackPanel` with a `MaxWidth` ends up too far to the right in a wide window. `PageColumn` places the column of a page instead.
- `dotnet publish` forgets the pages without `EnableMsixTooling`. The program then ends with 0xC000027B, which only says that something failed.

## What it needs

Measured in the native program on one PC, in private memory. The normal .NET behaves differently, so do not measure with it.

| | MB |
|---|---|
| An empty window of WinUI, with the driver of the graphics card | 26 |
| Drawing into the title bar, and the `TitleBar` | 5 |
| Menu | 4 |
| Home, with everything it shows | 13 |
| **After the start** | **48** |

The first two thirds are the price of WinUI, and so are 0.2 of the 0.35 seconds until the window is there: that is how long the driver takes.
What is left is up to Stellwerk, and these decisions keep it small:

- **.NET gets 2 MB before it cleans up** (`Gen0MaxBudget` in `Stellwerk.csproj`). By itself it waits for as much as the cache of the CPU holds,
  which made 10 MB of garbage out of 2 MB of data.
- **The first look begins with the program** and not with the page (`PcWatch.Begin`). Every answer is the difference between two looks, so
  the wait between them passes while the window is being made. The first answer is there after 0.8 seconds instead of 1.8.
- **Windows is asked by number and not by name.** `CounterSet` reads the performance counters without the names of all others, which PDH keeps in
  memory (3.6 MB). `LoadedModules` asks which file is at an address, instead of going through the list of a program for each of its DLLs
  (0.03 seconds instead of 0.8, at each start and before each stop).
- **Nobody watches, so nothing is drawn.** Home looks every 3 seconds, every 9 while another window is in front, and not at all while it is
  minimised.

## How Home looks at the PC

```
PcWatch                               when to look, and the first look
ProcessTable, ServiceTable            one cheap call each, no rights needed
ActivityMonitor                       difference between two looks: busy, wake-ups
ServiceUsers                          who uses a service (costly, every 30 seconds)
BackgroundPrograms                    programs without a window, judged by the list. What a program or service
                                      started counts as part of it, unless the list says `standalone`
Forecast                              what would go away
RunningScanner                        runs these in order and returns one Scan
```

## Splitting work between several people or agents

The folders are cut so that a piece of work stays inside one of them. That is what makes it possible to work on several pieces at once.

| Work package | Owns | Needs from others |
|---|---|---|
| A kind of change (services, settings, apps, updates, privacy) | its folder in `Core`, its list in `Catalog`, its `ListSource` and its details | `Operation`, `Pc` |
| What runs | `Core/Running`, `Home` | `Pc`, the lists of services and apps |
| Undo and rights | `Core/Changes`, `History` | nothing |
| Access to Windows | `Core/Pc` | nothing |
| How it looks | `Theme.xaml`, `Common`, `Shell/*View.xaml` | the resource keys |

How to go about it:

1. **Agree on the interface first, and alone.** One person writes the types that the pieces meet at, with stand-ins behind them, until
   everything builds. Only then does the work fan out. Interfaces that are still moving cost more than the parallel work saves.
2. **One owner per file.** If a piece needs a change in someone else's file, it asks for it and does not make it.
3. **A copy of the source per piece.** Two builds in one folder disturb each other, and a half-finished piece must not stop the others.
4. **The brief is a file**, not a message: what the piece owns, what defines the right behaviour, what done means, what must never be done
   on this PC. Shared rules sit in one place, so no two briefs contradict each other.
5. **Merge by owner, then check the whole.** Tests of a piece prove the piece. What was built in parallel is only proven together.

Pieces that share a file, wait for each other's result, or are done in ten minutes are better done by one person in a row.

The meeting points, in the order in which they have to stand:
`Pc` types → `Operation`, `ChangeItem`, `IRunObserver` → `ListSource`, `IPage`, `Worker` → the resource keys of the theme.

## Lists

What Stellwerk knows about services, programs, apps and settings is in `src/Stellwerk.Core/Catalog`. When you add something:

- `recommended` is only for changes that cost hardly anyone anything, on any PC. Leave it out when someone could miss something.
- Say what is lost in words a stranger understands, and claim only what you have checked.
- `ask` in `background.json` is for programs that someone may have started on purpose, `app` for those people open themselves.

## A new version of noid-privacy

Look at what changed, then enter version and SHA-256 in `Noid.Release`. GitHub shows the SHA-256 next to the file of the release.

## A new version of Stellwerk

1. Set `Version` in `Directory.Build.props` and push it.
2. Push a tag such as `v0.2`. GitHub then runs the tests, builds `Stellwerk.msi`, installs, updates and removes it once
   (`installer/Try.ps1`), and puts it into a draft release.
3. Download that file and open it. Write what is new, then publish the draft.

For a newer Windows App SDK, change both versions in `Stellwerk.csproj` and the one in the text of `Shell/AppRuntime.cs`. A test compares them.

`dotnet build installer -c Release` builds the same file here. WiX stays at 5.0.2, because newer versions ask for a maintenance fee agreement.

Four decisions keep the file small. It was 57 MB once, and a tool against bloat should not be bloat:

- **It is one native program.** Of .NET, it only contains what it uses, about 7 of its 11 MB. Version 0.2 needed the .NET Desktop Runtime on
  the PC instead and was 0.6 MB. A native program also cannot be made to load a profiler or another .NET.
- **What Windows has is not brought along.** One line that uses `HttpClient`, `System.Xml` or a `Regex` made while it runs adds 1 to 2 MB each.
  Instead there are `WebFile` (WinHTTP), the text itself, and `GeneratedRegex`. A test looks for them.
- **The Windows App Runtime is not in it.** It is shared with other apps, and Windows keeps it up to date. Taking it along would add about
  50 MB. `Shell/AppRuntime.cs` offers to get it, and nothing that runs without a window needs it.
- **`Pc/PackageInterfaces.cs` talks to the Store part of Windows directly.** The usual way is a target framework such as
  `net11.0-windows10.0.26100.0`. The window has that now, but the library stays without it, and so do the tasks and the helper.
  `ComClass`, `TaskInterfaces` and `UpdateInterfaces` do the same for the task scheduler and Windows Update.

## What must never change

Undo records, tasks and choices of every user depend on these, so a test holds them in place:

- the names of operations and their data in undo records (`service`, `wifi`, `inteltuning`, `printing`, `task`, `setting`, `appx`,
  `winget`, `autostop`, `afterstart`, `noid`)
- the ids in `usage.json` (`svc:` and `app:`)
- the ids in `settings.json`; undo needs the entry
- the keys in `after-start.json` (`service:` and `program:`)
- the switches `--setup`, `--stop-now`, `--stop-idle`, `--after-start`, `--ask-remove` and `--remove`, which the installer and the scheduled
  tasks use
- the `UpgradeCode` in `installer/Stellwerk.wxs`, by which Windows recognises the older version
- the names of the three scheduled tasks

## Where it came from

The first version grew within two days. In December 2026 it was restructured. This is what was wrong with it:

| Finding | What it led to |
|---|---|
| `Shell.Current`, `Shell.Engine`, `Facts.Usage` and `Paths.Data` were reachable, and partly changeable, from everywhere | Page logic could not be tested. None of the 27 classes in the window had a test |
| `RunningScanner.Scan` looked, judged, forecast and wrote notes, and left half its result in properties | The rules for "nobody uses it" could only be tested against whatever ran at that moment |
| Pages wrote change records by hand, with operation names as text in three files | A typing mistake would only have shown up when undoing |
| `"svc:"` cut off again in three places, and tones and phases as text | Nothing noticed a wrong value |
| "Its id now belongs to a younger process" was solved four times | Four chances to get it wrong |
| 549 lines longer than 140 columns, the longest 769 | Hard to read, and changes hard to see |
