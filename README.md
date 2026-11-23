# PartsTable

A Rhino 8 plug-in that turns the selected parts of a model into a parts table on 11×17 layout pages: one row per part, with quantity, dimensions, area and detail views.

| Document | What's in it |
|---|---|
| This README | Where things stand, setup, and how to keep everything in sync |
| [SPEC.md](SPEC.md) | What to build and why: decisions, bugs, the plan (section 5) and open questions (section 8). Its tick boxes are the to-do list |
| [wireframes/](wireframes/README.md) | Drawings of the dialog and the pages it makes |
| [tests/CHECKLIST.md](tests/CHECKLIST.md) | The manual test to run in Rhino before handing a build to anyone |
| [CLAUDE.md](CLAUDE.md) | Instructions Claude Code reads at the start of every session |

## Where it stands (2026-11-23)

- **Code:** the original plug-in, version 1.2 (`PartsTable/PartsTableCommand.cs`). It works, but it has known bugs (SPEC section 4).
- **Decided:** rebuild it from a clean structure, porting the pieces that work. The rebuild hasn't started.
- **Next:** step 1 of the plan (SPEC section 5), "Numbers": a new `PartsTable` command (2.0) with the measuring code ported and fixed, plus the automated check.
- **After 2.0:** four more commands: Update, Check, Clean and an Excel export (SPEC 3.14).
- **Open questions:** SPEC section 8. None of them block step 1. They're yours to decide: write each answer where the question is raised, then tick it in section 8 with the date.

## Start here

1. Read SPEC.md sections 1 and 5 (the goal and the plan), then section 3 for the detail behind each step, and look at the wireframes.
2. Set up as described below.
3. Two things you need that aren't in the repo:
   - **The office template, `2-7 Standard.3dm`.** Your copy is in your Rhino template folder (`%AppData%\McNeel\Rhinoceros\8.0\Localization\en-US\Template Files\`). Open it and check that Block Manager lists the four `$Parts…` blocks named in SPEC 3.11. The table's pages and rows come from them. If they're missing, ask Robert for his copy.
   - **A model you know well, for testing.** Ideally it has groups of several solids (a drawer, a desk), block instances, identical parts, nested groups, and a part with no material. Keep it out of the repo (SPEC section 7).

Robert (GitHub `221twoseven`) owns the repo and its settings.

## Setup

### Install

- **Rhino 8 for Windows**, licensed, in the default folder (`C:\Program Files\Rhino 8\`). The launch settings point there.
- **Visual Studio 2022 or later** with the **.NET desktop development** workload. It brings the .NET 8 SDK and the .NET Framework 4.8 targeting pack that the build needs. VS Code with the C# extension and the .NET 8 SDK also works.
- **Git** and the **GitHub CLI**:
  ```powershell
  winget install --id Git.Git -e
  winget install --id GitHub.cli -e
  ```
- **Claude Code**, with your Rhino MCP server.

### Connect GitHub and get the code

The repo is private. Accept the invitation first, by email or at `https://github.com/221twoseven/PartsTable/invitations`.

Then, in a new terminal (so it finds Git and `gh`), sign in:

```powershell
gh auth login
```

Pick GitHub.com, HTTPS, **Yes** to authenticate Git, and log in with a web browser. Git then uses that login for pull and push.

Tell Git who you are. Use the email on your GitHub account, or its private `noreply` address, so your commits link to you:

```powershell
git config --global user.name "Your Name"
git config --global user.email "you@example.com"
```

Clone the repo to a local drive. On a network drive, builds are slow and Rhino's file locks get in the way.

```powershell
mkdir $HOME\Projects -Force
cd $HOME\Projects
gh repo clone 221twoseven/PartsTable
```

### Build and run

**Visual Studio:** open `PartsTable.slnx`, or `PartsTable/PartsTable.csproj` if your Visual Studio is too old for `.slnx`. Pick **Rhino 8 - netcore** in the dropdown next to the Start button and press F5. Visual Studio builds the plug-in and starts Rhino, which loads the debug build from `bin/Debug` through the `RHINO_PACKAGE_DIRS` environment variable. Nothing is installed. Type `PartsTable` in Rhino. Close Rhino to stop debugging.

**VS Code:** File → Open Folder → the inner `PartsTable/` folder, which holds `.vscode/`. In Run and Debug, pick **Rhino 8 - netcore** and press F5.

**Terminal:** build the project file, not the solution. The .NET 8 SDK can't read `.slnx`.

```powershell
dotnet build PartsTable/PartsTable.csproj
```

To start Rhino with that build loaded and no Visual Studio, run this from the repo folder. It's what the VS Code launch configuration does.

```powershell
$env:RHINO_PACKAGE_DIRS = "$PWD\PartsTable\bin\Debug"
& "C:\Program Files\Rhino 8\System\Rhino.exe" /netcore
```

Things that will trip you up:

- **Close Rhino before you rebuild.** Rhino locks the plug-in file it loaded and can't unload it. The build fails while that Rhino is open, and Rhino keeps running the old build until it restarts.
- **Uninstall any released PartsTable from Rhino's Package Manager on your PC.** Your build has the same plug-in ID, and Rhino loads only one of them, which may not be yours. `PlugInManager` in Rhino shows which version loaded.
- **Rhino installed somewhere else?** Change the path in `PartsTable/Properties/launchSettings.json` (Visual Studio) and `PartsTable/.vscode/launch.json` (VS Code).

### Claude Code and Rhino MCP

- Open Claude Code in your clone's folder. It reads [CLAUDE.md](CLAUDE.md), which brings in this README and points it at SPEC.md.
- Rhino MCP talks to one running Rhino. Connect it to a Rhino that has your build loaded (started by F5 or the command above), not one opened from the Start menu.
- The loop: Claude edits the code → close Rhino → build → start Rhino → reconnect Rhino MCP → test. Rhino MCP loses its connection when Rhino closes, so start its Rhino side again in the new Rhino.
- Until step 3 of the plan, `PartsTable` prints its rows to the command history instead of making a layout. If your Rhino MCP can run Python, `Rhino.RhinoApp.CommandHistoryWindowText` gives Claude that text.
- Claude's memory stays on your PC. Anything the next person, or the next Claude, needs to know goes in this repo.

## Keeping things in sync

GitHub is the archive. Work that isn't pushed exists only on your PC.

| What | Where it lives | How it stays in sync |
|---|---|---|
| Code and docs | GitHub, `main` branch | `git pull` before you start, commit each finished piece, `git push` at the end of every session |
| Decisions and to-do | SPEC.md, and "Where it stands" above | Update them in the same commit as the work. Tick finished plan steps (section 5) and answered questions (section 8), and date each decision |
| Version number | `<Version>` in `PartsTable/PartsTable.csproj` | Bump it at each plan step (SPEC section 7). Rhino's `PlugInManager` shows it, so you can tell which build you're testing |
| Builds PMs use | GitHub Releases, and the shared Package Manager folder | Every build handed to a PM gets a GitHub Release with its `.yak` attached, so each installed build traces back to its code. Packaging isn't set up yet (SPEC section 6) |
| Table blocks | `2-7 Standard.3dm`, the office template, outside the repo | From step 3 the blocks are copied into the repo (`PartsTable/EmbeddedResources/PartsTableTemplate.3dm`). Re-export and commit whenever the office blocks change (SPEC 3.11) |
| Running Rhino | The Rhino started with your build | Restart it after every build |

A working session:

```powershell
git pull
# edit, close Rhino, build, start Rhino, test (tests/CHECKLIST.md)
git add -A
git commit -m "Step 1: port GetArea with the B9 fix"
git push
```

Claude Code can do the Git part: ask it to commit and push. Work on `main`, and use a branch only for something you might throw away.

When a build goes to a PM, push first, then create the release (it tags the current `main`):

```powershell
gh release create v2.0 path\to\the-package.yak --notes "What changed"
```
