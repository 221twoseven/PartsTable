# PartsTable: notes for Claude

A Rhino 8 plug-in (C#, RhinoCommon) that turns selected parts into a parts table on layout pages.

## Read first

- [SPEC.md](SPEC.md) is the source of truth: goal, decisions, bugs (B1–B21) and the plan. Read sections 1 and 5 before changing code, and the section 3 entry for whatever you touch.
- [TODO.md](TODO.md) is the to-do list: plan steps, template fixes, setup work and decisions still needed. Check it at the start of every session.
- "Where it stands" in [README.md](README.md) says which plan step is current.
- [wireframes/](wireframes/README.md) shows the dialog and the pages. Build to match them, and update them when the design changes.
- [SETUP.md](SETUP.md) covers building, running, Rhino MCP and what stays in sync.

## Build and run

- Build with `dotnet build PartsTable/PartsTable.csproj`, not the `.slnx`: the .NET 8 SDK can't read it. All three targets (net7.0, net8.0, net48) must compile.
- Rhino locks the `.rhp` it loaded, so a build fails while the Rhino running it is open. Never kill Rhino: it may hold unsaved work. Ask the user to save and close it, unless they've said you may close it through Rhino MCP.
- Start Rhino with the build using the `RHINO_PACKAGE_DIRS` command in SETUP.md section 3. Rhino MCP must be connected to that Rhino, not another one.

## Rules

- Follow the plan in SPEC section 5, one step at a time. Each step is its own commit, and bumps `<Version>` in `PartsTable/PartsTable.csproj` (SPEC section 7).
- Don't change the plug-in ID (the `Guid` in `PartsTable/Properties/AssemblyInfo.cs`), the command name `PartsTable`, or the block names and user-text keys (SPEC 3.3, 3.11). Installed copies and existing drawings depend on them.
- Wrong numbers on a finished table are the worst outcome (SPEC section 5). A change to measuring or formatting code isn't done until the automated check passes (SPEC section 7), or, until that check exists, the user has compared it with hand measurements.
- SPEC.md records decisions, not ideas. Discuss ideas in chat; write them in once the user decides, with the date, in the same commit as the code they affect. Update "Where it stands" in README.md when a step finishes.
- The open questions in SPEC section 8 are the user's to decide. Ask; don't pick an answer. Record the answer where the question is raised, move it to "Resolved" with the date, and tick it in TODO.md.
- Keep TODO.md current. Tick items in the same commit as the work that finishes them. When you find a new issue or question, add it to TODO.md and to SPEC.md in that commit.
- GitHub is the archive. At the end of a working session, offer to commit and push.
- Anything a later person or session needs goes in this repo, not in Claude's memory, which stays on one PC.
- Keep `2-7 Standard.3dm` (the 5.7 MB office template) out of the repo. Only the blocks-only export goes in (SPEC 3.11). Whether the test model goes in `tests/` is an open question (SPEC section 7).
