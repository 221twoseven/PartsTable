# Setting up to work on PartsTable

How to get from a fresh Windows PC to building, running and testing the plug-in, and how to keep GitHub, your copy, Rhino and the docs in step. What the plug-in should do, and the plan, are in [SPEC.md](SPEC.md).

## 1. Install

- **Rhino 8 for Windows**, licensed, in the default folder (`C:\Program Files\Rhino 8\`). The launch settings point there.
- **Visual Studio 2022 or later** with the **.NET desktop development** workload. It brings the .NET 8 SDK and the .NET Framework 4.8 targeting pack that the build needs. VS Code with the C# extension and the .NET 8 SDK also works.
- **Git** and the **GitHub CLI**:
  ```powershell
  winget install --id Git.Git -e
  winget install --id GitHub.cli -e
  ```
- **Claude Code**, with your Rhino MCP server (section 4).

## 2. Connect GitHub and get the code

The repo is private: `https://github.com/221twoseven/PartsTable`. Accept the invitation first, by email or at `https://github.com/221twoseven/PartsTable/invitations`.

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

Clone the repo:

```powershell
mkdir $HOME\Projects -Force
cd $HOME\Projects
gh repo clone 221twoseven/PartsTable
```

Keep the clone on a local drive. On a network drive, builds are slow and Rhino's file locks get in the way.

## 3. Build and run

**Visual Studio:** open `PartsTable.slnx`, pick **Rhino 8 - netcore** in the dropdown next to the Start button, and press F5. Rhino starts with your debug build loaded. Type `PartsTable`. More in SPEC section 6.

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

## 4. Claude Code and Rhino MCP

- Open Claude Code in your clone's folder, so it works on the repo and reads SPEC.md.
- Rhino MCP talks to one running Rhino. Connect it to a Rhino that has your build loaded (started by F5 or the command above), not one opened from the Start menu.
- The loop: Claude edits the code → close Rhino → build → start Rhino → reconnect Rhino MCP → test. Rhino MCP loses its connection when Rhino closes, so start its Rhino side again in the new Rhino.
- Until step 3 of the plan, `PartsTable` prints its rows to the command history instead of making a layout. If your Rhino MCP can run Python, `Rhino.RhinoApp.CommandHistoryWindowText` gives Claude that text.
- Claude's memory stays on your PC. Put anything the next person, or the next Claude, needs to know in SPEC.md or this repo.

## 5. Keeping things in sync

GitHub is the archive. Work that isn't pushed exists only on your PC.

| What | Where it lives | How it stays in sync |
|---|---|---|
| Code and docs | GitHub, `main` branch | `git pull` before you start, commit each finished piece, `git push` at the end of every session |
| Decisions and status | SPEC.md, TODO.md, and "Where it stands" in README.md | Update them in the same commit as the code they describe. Date each decision, move answered questions from SPEC section 8 to "Resolved", and tick finished items in TODO.md |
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

## 6. Who to ask

Robert (GitHub `221twoseven`) owns the repo and its settings, and has the office template and the test model (README, "Not in the repo").
