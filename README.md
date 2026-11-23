# PartsTable

A Rhino 8 plug-in that turns the selected parts of a model into a parts table on 11×17 layout pages: one row per part, with quantity, dimensions, area and detail views.

[SPEC.md](SPEC.md) is the source of truth: the goal, every decision made so far, the known bugs, and the plan. This page only says where things stand and where to start.

## Where it stands (2026-11-23)

- **Code:** the original plug-in, version 1.2 (`PartsTable/PartsTableCommand.cs`). It works, but it has known bugs (SPEC section 4).
- **Decided:** rebuild it from a clean structure, porting the pieces that work (SPEC section 5). The rebuild hasn't started.
- **Next:** step 1 of the plan, "Numbers": a new `PartsTable` command (2.0) with the measuring code ported and fixed, plus the automated check (SPEC section 7).
- **After 2.0:** four more commands, Update, Check, Clean and an Excel export (SPEC 3.14).
- **To do:** [TODO.md](TODO.md) lists everything left: the plan steps, the template fixes found by the [wireframes](wireframes/README.md), and the decisions still needed.
- **Open questions:** SPEC section 8. None of them block step 1. They're yours to decide: write each answer where the question is raised in SPEC.md, and move it from section 8 to the "Resolved" list with the date.

## Start here

1. Read SPEC.md sections 1 and 5 (the goal and the plan), then section 3 for the detail behind each step. The [wireframes](wireframes/README.md) show the dialog and the pages it makes.
2. Follow [SETUP.md](SETUP.md) to install the tools, connect GitHub, and build and run the plug-in. It also covers Claude Code with Rhino MCP, and what has to stay in sync with GitHub.
3. Before handing a build to anyone, work through [tests/CHECKLIST.md](tests/CHECKLIST.md) in Rhino.

## Not in the repo

Ask Robert for these:

- `2-7 Standard.3dm`, the office Rhino template that the table's page and row blocks come from (SPEC 3.11). Step 3 of the plan exports the blocks from it.
- The 22-object test model (`Group01`, `Group11`) and a real job for spot checks (SPEC section 7).
