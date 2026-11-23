# PartsTable: functionality spec

Status: revised 2026-11-23: command suite and Excel export (3.14); wireframes (`wireframes/`) and the questions they raised (8); handed off (`README.md`). 2026-11-04: rebuild instead of fixing in place (1, 5); detail views stay (3.9). Earlier: 2026-10-07, and the 2026-10-06 draft, which proposed a standalone app.
Source reviewed: all of `PartsTable/PartsTableCommand.cs` (1,498 lines), `AttributesDialog.cs`, `PartsTablePlugin.cs` and `PartsTable.csproj`. Line links (L…) point into that file, which stays until step 5 of the plan (5). After that, see commit `ec561b9`.

**How to mark this up:** each feature ends with a **Proposal** (Keep / Change / Drop / Decide). **Keep** means keep the behaviour; the code is rebuilt either way. Write your answer inline, e.g. `→ <your name>: keep, but …`.

---

## 1. Goal

**Rebuild the Rhino plug-in so it's reliable enough to use on real jobs.**

The current plug-in (1.2) shows the job can be done: it reads the selected parts, merges identical parts into a quantity, and fills a parts table on a layout page using our own page and row blocks, with a detail-viewport thumbnail per row rendered in any of our display modes. But the decisions in section 3 replace most of its code, so it is rebuilt rather than fixed in place, porting the pieces that work (decided 2026-11-04, section 5).

Success means a PM or drafter can run `PartsTable` on a real model and get a table with correct rows, quantities, dimensions, areas and thumbnails, without crashes, and without having to fix values by hand.

**It must work the first time on a blank Rhino file** (the default new-file template), with no block definitions or layout pages added beforehand. The page and row blocks are still the template for the table, but the plug-in ships them and adds them itself. The user never picks, imports or edits a block (3.11).

The command opens **one floating dialog** with every option and a preview. OK creates the layout pages, ready to print (3.12).

**Out of scope:**
- **The standalone app.** Decided 2026-10-07: not viable. It's underdefined, and it would mean weeks of work rebuilding what Rhino already gives us (file loading, display-mode rendering, layouts) before anything is usable. The Rhino.Inside thumbnail spike (`spike/`, untracked) had unresolved capture crashes. It is shelved, not to be resumed without a new decision.
- **User-supplied blocks.** The PageBlock/RowBlock pickers go away. Changing the table's look means editing the built-in template and rebuilding the plug-in.
- Output formats other than the Excel export (3.14), such as CSV.

---

## 2. What exists today

`PartsTable` is a Rhino 8 command (a `.rhp` plug-in that targets net48, net7 and net8). Inside Rhino, the flow is:

1. **Precondition:** the document must contain at least one block definition. Otherwise the command stops with a help message ([L109](PartsTable/PartsTableCommand.cs#L109)).
2. **Selection:** the user picks objects. Picking any member of a group selects the whole group (`GroupSelect = true`, [L321](PartsTable/PartsTableCommand.cs#L321)).
3. **Options** on the command line ([L367](PartsTable/PartsTableCommand.cs#L367)): DisplayMode, Projection, Isolate, SortingMode, RespectGroups (replaced by the List mode, 3.1), PageBlock, RowBlock, PageAttributes and RowAttributes (each opens a checkbox dialog), and Help.
4. **Rows:** objects are bucketed into rows (by group or by object), identical rows are merged into a quantity, and rows are sorted.
5. **Layout output:** runs `_Layout`, places a "page block" and then one "row block" per row. It writes values as user text on each row block, which the block's text fields display. It creates detail viewports inside the row block's `$DETAIL` rectangles, zooms each one to the row's objects and hides everything else, and adds new layout pages as rows overflow.
6. **Settings** persist between runs through the plug-in's settings.

The rebuild keeps steps 2, 4, 5 and 6. Step 1 goes: the plug-in supplies its own blocks (3.11). Step 3 moves into a dialog (3.12). In step 5, the interactive `_Layout` prompt ([L801](PartsTable/PartsTableCommand.cs#L801)) is replaced by `doc.Views.AddPageView` at a fixed 11×17 portrait, and isolation is done without selecting everything (3.9).

---

## 3. Feature inventory

### 3.1 What counts as a part (groups and blocks)

**Today** ([L556–620](PartsTable/PartsTableCommand.cs#L556)): with RespectGroups on, an object in a group is keyed by the **last** entry of `GetGroupList()` (assumed to be the top-level group) and the row gets all members of that group. With it off, one row per selected object. A block instance is always one part: name from the block definition, area and faces from the untransformed definition (B9). Groups inside a block definition are never seen.

**Rule (decided 2026-10-07).** The dialog has a **List** option with two modes, replacing RespectGroups:

| | **Assemblies** (packing lists) | **Components** (CNC tracking) |
|---|---|---|
| Unit | The outermost group or block instance an object belongs to, else the object | Broken down through groups and blocks (including nested blocks) to components |
| Quantity | 12 `Drawer` instances = Drawer × 12 | 12 drawers with 2 `Side A` each = Side A × 24 |
| Assembly column | Blank | Name of the outermost block or group the component came from |
| Name column | The unit's name (below) | The component's name (below) |

**What a component is:** a group or block with **at most one closed solid** is a component and is never split, in either mode. Any open surfaces or other non-solid geometry in it go with the solid. This covers the main use case of a CNC substrate (closed polysurface) grouped with its vinyl graphic (an open, texture-mapped surface). A group or block with two or more solids is an assembly, and Components mode splits it into its sub-groups, block instances and loose objects, then applies the same test to each. Loose non-solid objects left over in an assembly become their own rows. Solid = closed Brep, Extrusion, SubD or mesh (`IsSolid`). This test is geometric, not name-based.

**Names:** the plug-in never parses names. Naming conventions vary by designer (`Assembly_Component_A-1`, `Assembly-Component-B_Top-A`, `ComponentTop`). It reports names exactly as modelled:
- Unit or assembly name: the group's name, else the block instance's own name, else the block definition's name. Rhino's automatic group names (`Group01`, `Group11`, …) count as no name.
- Component name: the group's name when the component is a group (same rule as above), else the object's name, else the solid's name.
- No name anywhere: the geometry type (`Brep`, `Mesh`, …), as today.

**Rows:** rows are per assembly. The same component in two assemblies gives two rows (`Bottom`, Assembly `Drawer A` × 12 and `Bottom`, Assembly `Drawer B` × 8).

**Measuring:** size, area, layer and material come from the component's solid, measured where it sits in the model (block transforms applied, B9). Open surfaces (vinyl) are drawn in the thumbnail but don't add to area or change the material.

**Thumbnails:** detail views (3.9). A detail can't hide part of a block instance, so components inside blocks are a special case there.

**To verify:** that "last entry of `GetGroupList()`" is the outermost group on a model with nested groups, and that group membership is kept for objects inside block definitions.

### 3.2 Quantity (identical parts)

**Today** ([L627–696](PartsTable/PartsTableCommand.cs#L627)): two rows are "the same part" when the **sorted list of member names** and the **sorted list of member surface areas** both match. Areas are rounded to the model's absolute tolerance. Unnamed objects use their geometry type name (`Brep`, `Mesh`…). Block instances use the block definition name.

**Issues:**
- Material isn't part of the key. Two same-named, same-area parts with different materials merge into one row, and the row shows only one material.
- When rows merge, the **last** one wins (B5). Harmless while merged rows really are identical; wrong as soon as they differ in anything outside the key.
- Rounding at a boundary (`Math.Round(area / tol) * tol`) can split two "equal" areas either side of a step into separate rows. Area is also rounded with a *length* tolerance.

**Proposal:** Change, minimally. Add material to the key. Keep the rounding approach. **Decide:** does layer belong in the key too?

### 3.3 Columns (row block user text)

These are the user-text keys the row block's text fields read. Keys stay as they are, so the existing blocks can become the built-in template (3.11) without being redrawn. Defaults in brackets are whether the column is on by default and, for multi-object rows, the default merge mode.

| Column | Source today | Notes | Proposal |
|---|---|---|---|
| Name [on, Intersection] | `Attributes.Name`; the block definition name for block instances | The group's *own* name is never used. | Change: per the naming rule in 3.1. |
| ObjectId [on, CommaSeparated] | Object GUID(s) | Used by live text fields in Rhino. | Keep |
| Layer [on, MostCommon] | `doc.Layers[i].Name` | Short name only, so nested layers with the same name are ambiguous. | Keep. Decide: full path (`Parent::Child`)? |
| Material [on, MostCommon] | `rObj.RenderMaterial?.Name`, else "None" | The sort uses `GetRenderMaterial(true)` but the column uses `RenderMaterial`, which can disagree for by-layer materials. Unverified. | Keep. Use one lookup for both. |
| Color [off, MostCommon] | `Attributes.DrawColor(doc)` as hex | Resolves by-layer color. | Keep |
| DimX / DimY / DimZ [on] | Oriented bounding box (3.5) | Formatted per the current dimension style. | Keep |
| DimXYZ [off] | "XxYxZ" | | Keep |
| DimUnits [on, Name or Symbol] | Dimension style's length unit | | Keep |
| Area [off] | Sum of `AreaMassProperties` | **B6:** unit scaling is wrong. | Keep, fixed |
| Quantity [on] | 3.2 | | Keep |
| QuantityMultiplier [off] | Always "1" | Hook for text-field maths. | Keep |
| Finish / Assembly / Notes [on/on/off] | Blank placeholders | Filled in by hand on the layout. | Keep |
| PageRowNum, NumPageRows, TotalRowNum, NumTotalRows; page attributes Page, NumPages, DimUnits, Notes | Layout pagination | | Keep |

### 3.4 Merging attributes for grouped rows

**Today** ([L220](PartsTable/PartsTableCommand.cs#L220)): each text column has its own mode:
- **CommaSeparated:** joins all members' values.
- **First:** the first member's value.
- **MostCommon:** the most frequent value.
- **Intersection:** the longest common substring of the members' values.

**Issues:**
- Intersection, the default for Name, is character-based. `"Dresser Side", "Dresser Top"` gives `"Dresser "` with a trailing space. `"Leg", "Shelf"` gives `"e"`.
- CommaSeparated repeats duplicates.
- A global `groupHandling` setting is loaded and saved but never used ([L148](PartsTable/PartsTableCommand.cs#L148)). The help text describes a "GroupHandling" command option that doesn't exist.

**Proposal:** Keep the modes. Make Intersection word-based (common leading words, trimmed; fall back to the first name when nothing is shared). De-duplicate CommaSeparated. The dead `groupHandling` setting and its help text aren't ported.

### 3.5 Dimensions (oriented bounding box)

**Today** ([L1022–1046](PartsTable/PartsTableCommand.cs#L1022), [L1174–1316](PartsTable/PartsTableCommand.cs#L1174)):
1. Collect every **planar** face of each object. Breps, extrusions and SubDs are converted to Breps, and each mesh face becomes a small Brep. Block instances recurse into the definition.
2. For each face, sum the areas of the *other* faces that are coplanar with it within tolerance. The face with the largest sum gives the "majority plane".
3. In a group, the member whose majority plane has the largest coplanar area provides the plane for the whole row.
4. The row's size is the bounding box of all members, measured in that plane. DimZ is therefore the thickness normal to the main face, which suits sheet goods and panels.

**Issues:** B7–B12 in section 4. The worst is B7: for a simple box nothing is coplanar, so every score is 0 and **the first face wins by accident**. DimX/DimY order isn't normalized either.

**Proposal:** Keep the algorithm, ported with these fixes:
- Count each face's own area in its score (B7).
- Transform block instance geometry before measuring (B9).
- Fall back to the world-aligned box when there are no planar faces (B10).
- Fix the `Surface` check (B11).
- Meshes: compute normals when missing; group coplanar mesh faces by normal instead of building a Brep per face (B12).
- B8 (arbitrary in-plane rotation) needs a minimum-area rectangle. Second pass, only if angled panels show up oversized on real jobs.

**Decide:** sort to L ≥ W ≥ T, or keep X/Y/Z as measured?

### 3.6 Area

**Today:** the sum of `AreaMassProperties.Compute` per object, recursing into block definitions.

**Issues:** scaled by the *linear* unit factor instead of its square (B6). Block instance scale is ignored (B9).

**Proposal:** Keep, fixed.

### 3.7 Units and number formatting

**Today** ([L894–898](PartsTable/PartsTableCommand.cs#L894), [L1390](PartsTable/PartsTableCommand.cs#L1390)): values are converted from model units to the **current dimension style's** length unit, with its display mode (decimal, fractional inches, or feet-inches) and precision. Fractions are rewritten into Rhino's `[[x/y]]` stacked-fraction syntax.

**Issues:** the stacked-fraction rewrite splits on `-`, which mangles feet-inches (`1'-2 1/2"`) (B13).

**Proposal:** Keep, and fix B13. Following the dimension style is right for a layout: the table matches the drawing's dimensions.

### 3.8 Sorting

**Today** ([L703–764](PartsTable/PartsTableCommand.cs#L703)): sort by Name, Layer or Material, or None.

**Proposal:** Keep. Fix B14 ("None" sorts as strings) and B15 (null material crash).

### 3.9 Thumbnails

**Today** ([L1082–1135](PartsTable/PartsTableCommand.cs#L1082)): one detail viewport per `$DETAIL` rectangle in the row block. The view is chosen by name suffix (`_Top`, `_SW`…) and otherwise cycles SW, NE, SE, NW, Top, Front, Right, Bottom, Back, Left. Options: parallel or perspective (50 mm lens), "Isolate" (hide everything else in that detail), and any installed display mode (default "Shaded").

**Issues:** isolation runs `_Invert _HideInDetail` ([L1142](PartsTable/PartsTableCommand.cs#L1142)), so every model object gets a hide flag for every other row's detail. The flags are invisible, stored on the model objects, outlive the layout, and the select-everything step is slow on large files. A component inside a block (3.1) can't be isolated in a detail at all.

**Decided 2026-11-04: detail views, as today.** This reverses the 2026-10-07 decision for pictures. A detail stays live: when the view of an odd-shaped part isn't good, the user double-clicks into the detail and adjusts it by hand. A picture can't be adjusted, and no automatic "best angle" works for every shape.
- **Views:** one detail per `$DETAIL` rectangle in the row block, as today. Its view comes from the name suffix (`$DETAIL1_Top`), in world directions, else the cycle above. The template sets how many views a row has and which ones. The plug-in never picks an angle from the part's shape.
- **Isolate** (on by default, as today) hides every other object in each detail. Rhino can only do that with a hide-in-detail flag on each object, so the flags stay; what changes is how they're set. The rebuild calls `ObjectAttributes.AddHideInDetailOverride` directly, one attribute change per object, instead of selecting everything and running `_Invert _HideInDetail` once per detail. Before adding flags, it removes any that point to details that no longer exist (`GetHideInDetailOverrides`), so re-runs don't pile them up. With Isolate off, no flags are added and neighbouring objects show in the details.
- **Components inside blocks** (Components mode, 3.1): a detail can hide a whole block instance but not part of one. By default the detail shows the whole instance, zoomed to the component. **Decide:** good enough, or render just those rows as pictures?

### 3.10 Settings and UI

**Today:** settings persist in Rhino's plug-in settings. Margins are loaded but never used (B16). A hard-coded `rowAttributesDict` decides whether dimensions are computed, ignoring the user's checkbox choices (B17). `pageAttributesDict` is unused.

**Proposal:** Keep the plug-in settings so the dialog opens with the last-used options. Options move to the dialog (3.12). The settings code is new, so B2, B16, B17 and the unused `pageAttributesDict` go with the old code.

### 3.11 Built-in template blocks (new)

**Today:** the command refuses to run without a block definition in the file, and the user has to pick a page block and a row block from a list.

**Source:** `2-7 Standard.3dm` (the office Rhino template, in `%AppData%\McNeel\Rhinoceros\8.0\Localization\en-US\Template Files\`). Inches. Read with rhino3dm on 2026-10-07:

| Block | Size (in) | Contents |
|---|---|---|
| `$PartsInventory_Page_11x17_A` | 10 × 16 | Header "<page name> - PARTS INVENTORY", date. `$BODY` region 10 × 15. |
| `$PartsInventory_Row_11x17_A_Small` | 10 × 0.75 | Text fields, one `$DETAIL` (1 × 0.75). 20 rows fit a `$BODY`. |
| `$PartsFinishing_2Col_Page_11x17_A` | 10 × 16 | Header "<page name> - PARTS FINISHING". `$BODY1` and `$BODY2`, each 5 × 15. |
| `$PartsFinishing_2Col_Row_11x17_A_Large` | 5 × 1.5 | Text fields, `$DETAIL1` and `$DETAIL2` (1.375 square each). 10 rows per column, 20 per page. |

Also in the file, and not part of the template: `TITLEBLOCK` (the office title block) and `$PartsInventory_Page_11x17_A 01` (an identical duplicate of the Inventory page).

The row fields use the keys Name, DimX, DimY, DimZ, DimUnits, Layer, Material, Finish, Quantity, QuantityMultiplier, Assembly, Area and Notes. The page fields use DimUnits, Page and NumPages. Which field prints under which heading is shown in [wireframes](wireframes/README.md), drawings 2 and 3, traced from the blocks on 2026-11-23.

**Template fixes found by the wireframes.** Proposal: make them when the blocks are exported (step 3).
- Parts Finishing labels its two views FRONT VIEW and BACK VIEW, but the rectangles are named `$DETAIL1` and `$DETAIL2`, so they'd get SW and NE isometric views. Rename them `$DETAIL1_Front` and `$DETAIL2_Back`.
- Parts Finishing prints AREA with the length unit ("in"). It should be square units.
- Several fields print `####` when their key is missing, such as PART OF in Assemblies mode and NOTES. The plug-in should write every key the template reads, even when the value is empty.

**Page size:** every layout is 11×17 (Tabloid/Ledger) portrait, the size the blocks are drawn for. There is no paper-size option. Printing on Letter is done by scaling in Rhino's print dialog, not by the plug-in (decided 2026-10-07).

**New:**
- The PartsTable blocks are exported from `2-7 Standard.3dm` into a small template file (`PartsTable/EmbeddedResources/PartsTableTemplate.3dm`, blocks only, not the full 5.7 MB office template). That file is embedded in the plug-in as a resource. Re-export it whenever the blocks change.
- When the command runs, it checks for its blocks by the names above. If they're missing, it reads the template with `File3dm` and adds the definitions with `doc.InstanceDefinitions.Add`. No `_Insert` and no prompts.
- **Units:** the template is drawn in one unit system. Its geometry is scaled to the document's page units on import, so the table comes out the right size in a millimetre file and an inch file alike.
- **Versioning:** a version number is stored on the definition. If the file holds an older version, the definition is replaced, so template changes reach files where the plug-in has already run.
- The template stays flat (no nested blocks) and keeps the `$DETAIL` rectangles and user-text fields described in 2 and 3.3.
- Rhino can't hide block definitions from the Block Manager. They'll be listed there under clear names, but the user never has to touch them.

### 3.12 Dialog (new)

**Today:** options are command-line toggles plus checkbox dialogs.

**New:** after selection, the command opens a floating Eto dialog (Eto ships with RhinoCommon). It holds:
- **Options:** table type (if both tables are kept, see 3.13), display mode, projection, isolate (3.9), sorting, List mode (Assemblies or Components, 3.1), and visible columns.
- **Preview:** the empty page as it will print: the page block's header text and the row grid lines (page block plus empty row blocks, filled to as many rows as fit). It's drawn from the template's curves and text, scaled to fit, and redraws when the table type changes. **No part data and no thumbnails in the preview** (decided 2026-10-07), so it doesn't wait on extraction.
- **OK** runs the extraction and creates the layout pages in one undo record, so a single Undo removes them. **Cancel** changes nothing.

Wireframe: [wireframes](wireframes/README.md), drawing 1. The arrangement is a proposal.

### 3.13 Table types (new)

The template has two tables, **Parts Inventory** (small rows) and **Parts Finishing** (two columns, large rows), both 11×17.

**Decide:** does v1 ship both tables, or only Parts Inventory?

### 3.14 Command suite (new, after 2.0)

Agreed in discussion on 2026-11-04. `PartsTable` ships first (5). These commands follow it, as buttons on a toolbar.

| Command | What it does |
|---|---|
| `PartsTable` | Makes the table (3.1–3.13). |
| `PartsTableUpdate` | Re-measures an existing table after the model changes, keeping what was typed by hand (Finish, Assembly, Notes). Without it, re-running makes a new table and the hand edits have to be typed again. |
| `PartsCheck` | Before a table is made: highlights how the selection splits into parts (3.1) and flags unnamed parts, groups with more than one solid, and parts on unexpected layers, so the model gets fixed rather than the table. |
| `PartsTableClean` | Removes a table and the hide-in-detail flags it left on model objects (3.9). |
| `PartsTableExport` | Exports the table to an Excel file people can edit, with an image of each detail view. |

**Needed in 2.0 so these can be added later:**
- Update, Clean and Export all start by finding an existing table on the layout pages. Each table gets an ID, stored as user text on its page and row blocks. The ObjectId column (3.3) already links each row back to the model.
- The extraction stays separate from the layout code (already the plan, 5), so Update and Check can reuse it.

**Excel export:**
- It reads the finished table, not the selection, so the spreadsheet matches the layout, including hand-typed values and hand-adjusted detail views.
- Images: capture the layout page with `ViewCapture` and crop each detail's rectangle. This runs inside Rhino, unlike the spike that crashed. JPEGs about 300 px wide keep a 200-row job to a few MB.
- Library: ClosedXML (MIT licence). Not EPPlus, which needs a paid licence for commercial use. **Risk:** ClosedXML depends on `DocumentFormat.OpenXml`; check early that it doesn't clash with a copy Rhino loads.
- Images float over the cells, anchored to their row. They move when rows are inserted, but sorting or filtering in Excel can misplace them. The libraries can't write in-cell pictures yet.
- **Decide:** one-way or two-way? One-way: the spreadsheet is a deliverable, the layout stays the master, and edits made in Excel stay there. Two-way: edits come back into Rhino, through an import or `PartsTableUpdate`. Proposal: one-way first.
- Wireframe: [wireframes](wireframes/README.md), drawing 4.

**Order:** after the PM hand-off (5, step 6), in the order PMs ask for them. Update is the likely first.

**Toolbar:** the commands ship as buttons, on the office TwoSeven toolbar if that gets built, otherwise on a PartsTable toolbar inside the same `.yak`.

**Idea, not decided:** a docked panel with the options and a "Make table" button, instead of the dialog (3.12). Worth it if PMs make tables all day, not if they make one per job.

---

## 4. Bug list

**Priority:** P1 = wrong output or crash, fix before handing it to anyone. P2 = fix if time allows. P3 = cleanup.

**In the rebuild (5),** each bug is either fixed in the ported or rewritten code, or goes away with the code it's in: B1, B2, B16, B17 and B18 go with the old options and settings code. The B19–B21 fixes carry over to the detail views. Line links are to the old code.

| # | Where | Bug | Priority |
|---|---|---|---|
| B1 | [L411](PartsTable/PartsTableCommand.cs#L411) | Toggles are read through `getOption.Option().CurrentToggleValue`, not `respectGroupsToggle.CurrentValue`. Likely cause of "RespectGroups has no effect"; Projection and Isolate may be affected too. Not yet proven. | P1 |
| B2 | [L256](PartsTable/PartsTableCommand.cs#L256) | `attributesKVP != null \|\| attributesKVP.Length != 0` should be `&&`, so a null value throws. `dict[kvp.Key]` also throws if a saved key is ever renamed or removed. | P1 |
| B3 | [L222](PartsTable/PartsTableCommand.cs#L222) | `stringGroup == null \| stringGroup.Count == 0`: the non-short-circuit `\|` throws on null. | P1 |
| B4 | [L1359](PartsTable/PartsTableCommand.cs#L1359) | `GetStringIntersection` mutates the caller's list, and the result is character-based (3.4). | P1 |
| B5 | [L690](PartsTable/PartsTableCommand.cs#L690) | Merged rows keep the *last* instance's objects. | P2 |
| B6 | [L1041](PartsTable/PartsTableCommand.cs#L1041) | Area is scaled by the linear factor, not its square. | P1 |
| B7 | [L1289](PartsTable/PartsTableCommand.cs#L1289) | A face's own area isn't counted in its plane score. | P1 |
| B8 | [L1035](PartsTable/PartsTableCommand.cs#L1035) | Arbitrary in-plane rotation of the bounding box. | P2 |
| B9 | [L1157](PartsTable/PartsTableCommand.cs#L1157), [L1182](PartsTable/PartsTableCommand.cs#L1182) | Block instance transform ignored for area and plane. | P1 |
| B10 | [L1248](PartsTable/PartsTableCommand.cs#L1248) | `Plane.Unset` when there are no planar faces gives undefined dimensions. | P1 |
| B11 | [L1235](PartsTable/PartsTableCommand.cs#L1235) | `typeof(Surface)` check never matches. | P1 |
| B12 | [L1218](PartsTable/PartsTableCommand.cs#L1218) | Mesh normals index can throw, and building one Brep per mesh face is very slow. | P1 |
| B13 | [L1409](PartsTable/PartsTableCommand.cs#L1409) | Fraction rewrite mangles feet-inches. | P1 |
| B14 | [L758](PartsTable/PartsTableCommand.cs#L758) | "None" sort orders rows as strings (0, 1, 10, 11, 2…). | P1 |
| B15 | [L743](PartsTable/PartsTableCommand.cs#L743) | Null `RenderMaterial` crashes the Material sort. | P1 |
| B16 | [L308](PartsTable/PartsTableCommand.cs#L308) | Margin settings are loaded and never used. | P3 |
| B17 | [L767](PartsTable/PartsTableCommand.cs#L767) | Whether dimensions are computed reads a hard-coded dictionary, not the user's choices. | P2 |
| B18 | [L48](PartsTable/PartsTableCommand.cs#L48) | Escape handler isn't unsubscribed on early returns, so it leaks across runs. | P1 |
| B19 | [L94](PartsTable/PartsTableCommand.cs#L94) | Front and Back camera directions swapped: a `_Front` detail showed the back. | Fixed in 1.2 |
| B20 | [L1128](PartsTable/PartsTableCommand.cs#L1128) | Camera up never set; details start as Top (up = world Y), so isometric views could be rolled and Front/Back/Left/Right had undefined roll. Now world Z is up (world Y for Top/Bottom). | Fixed in 1.2 |
| B21 | [L1101](PartsTable/PartsTableCommand.cs#L1101) | View suffix matched by case-sensitive substring, last match wins. Now the text after the last `_` must equal a view name, any case. | Fixed in 1.2 |

---

## 5. Plan

**Decided 2026-11-04: rebuild, don't fix in place.** The decisions in section 3 replace most of the old code: the command-line options and block pickers (3.11, 3.12), `_Layout` (3.11), the select-everything isolation (3.9), and RespectGroups (3.1). All of it sits in one ~1,100-line `RunCommand`, so fixing it in place would mean untangling code only to replace it. The rebuild starts from a clean structure and ports the pieces that work.

**Ported** from the old code, with the fixes listed:
- `GetFaces`, `GetMajorityPlane` and `GetArea`: the main-face plane, dimensions and area (3.5, 3.6). B6, B7, B9–B12.
- `FormatValue` and `GetDimUnits`: units and number formatting (3.7). B13.
- `GetMostCommonItem` and the merge modes (3.4). B3, B4.
- From `RunCommand`: filling the page and row blocks, writing user text, and paginating (2, step 5); creating the detail views, with the B19–B21 view fixes (3.9). Isolation is rewritten (3.9).

**Kept unchanged:** the plug-in's ID (the `Guid` in `Properties/AssemblyInfo.cs`) and the command name `PartsTable`, so the new build replaces the old one in Rhino; the office blocks and their user-text keys (3.3, 3.11).

**Not ported:** the command-line options, `AttributesDialog.cs` and the settings code. B1, B2, B16, B17 and B18 go with them.

**The old command** is renamed `PartsTableOld` and stays in the build until step 5, so old and new output can be compared on the same model.

1. **Numbers.** New `PartsTable` command (2.0), with the extraction written as plain functions with no UI. Port the measuring and formatting code with B6, B7, B9–B13. Build the automated check (7). Until step 3 the command prints each row (name, quantity, dimensions, area) to the command history instead of making a layout, one row per selected object until step 2. Done when the automated check passes on dimensions, area and formatting.
2. **Rows.** The part rule and List mode (3.1), material in the quantity key (3.2), the merge modes (3.4, B3, B4), sorting (3.8, B14, B15), and B5. Done when the automated check passes on names, quantities and sort order.
3. **Template and layout.** Embed and auto-add the template, scaled to units (3.11); 11×17 pages with `AddPageView`; fill the page and row blocks; detail views with the new isolation (3.9); an ID on each table (3.14). Options come from the saved settings, with defaults. Done when the command runs on a blank default file.
4. **Dialog (3.12):** options, empty-page preview, OK and Cancel, one undo record.
5. **Remove the old code:** `PartsTableOld`, `AttributesDialog.cs` and their settings.
6. **Hand off** a build to one PM. Fix what they hit before taking on any P2.
7. **More commands (3.14)**, in the order PMs ask for them.

Steps 1–2 come first because wrong numbers on a finished layout are the worst outcome, and they're checked automatically without any layout. If time runs short, 3 matters more than 4: with default options the command still makes a correct table, but failing on a blank file doesn't.

Each step is a separate commit, so a regression can be reverted on its own.

---

## 6. Build, run and install

**What the plug-in is:** a Rhino 8 plug-in file, `PartsTable.rhp`. It's a .NET DLL with Rhino's extension. It adds one Rhino command, **`PartsTable`**.

**Developer, in Visual Studio:**
1. Open `PartsTable.slnx` at the repo root. If your Visual Studio is too old for `.slnx`, open `PartsTable/PartsTable.csproj` instead.
2. In the debug-target dropdown next to the green Start button, pick **Rhino 8 - netcore**. It comes from `Properties/launchSettings.json`.
3. Press **F5**. Visual Studio builds the plug-in and starts Rhino 8, which loads the debug build from `bin/Debug` (through the `RHINO_PACKAGE_DIRS` environment variable). Nothing is installed. Close Rhino to stop debugging.
4. In Rhino, open a model, type `PartsTable`, and press Enter.

**Developer, in VS Code:** File → Open Folder → the inner `PartsTable/` folder (it holds `.vscode/`). Install the C# extension (`ms-dotnettools.csharp`). In Run and Debug, pick **Rhino 8 - netcore** and press F5. Same result as above.

**Source:** `https://github.com/221twoseven/PartsTable`. Clone it to a local drive. Building on a network share is slow and can hit locked files.

**PM, day to day:** in Rhino, type `PartsTable` and press Enter. A toolbar button can be added later.

**PM, install and update:** the release build is packaged as a Rhino package (`.yak`) and put in a shared folder. Each PM adds that folder once as a package source (Rhino → Options → Package Manager → Sources), then installs PartsTable from Rhino's `PackageManager`. Updates show up there. That avoids copying `.rhp` files around, and avoids the alternative of loading the `.rhp` straight from the share, which Rhino locks while running, so it can't be updated while anyone has Rhino open. **Decide:** which shared folder?

**Before the first `.yak`:** replace the placeholders that Rhino's plug-in manager and Package Manager show: `Company` and `Description` in `PartsTable.csproj`, and the empty `PlugInDescription` fields in `Properties/AssemblyInfo.cs`.

---

## 7. Testing

Each step in section 5 is tested at the levels that apply. The rebuild starts at 2.0, and every step bumps `<Version>` in `PartsTable.csproj` (2.0 → 2.1 → …), which shows in Rhino's plug-in manager, so it's always clear which build is being tested.

1. **Build:** `dotnet build` for net48, net7 and net8. Catches compile errors only.
2. **Automated check** (`tests/`): a console program that starts Rhino in the background (Rhino.Inside, as in the spike), opens `tests/fixtures.3dm`, runs the extraction code, and compares each part to expected values. It prints PASS or FAIL per part. It does no thumbnail capture, which was the part that crashed in the spike.
   - `tests/fixtures.3dm` is generated by a Python script (rhino3dm). Each part is named after its case: a plain box, a rotated and scaled block instance, a sphere, a lone planar surface, a mesh with no normals, nested groups, identical parts with different materials, names like "Dresser Side"/"Dresser Top", and a feet-inches dimension style.
   - Expected values come from the geometry the script creates, not from the plug-in's output.
   - The rebuild writes the extraction as plain functions with no UI from step 1, so the check can call them.
3. **Manual in Rhino:** F5 (section 6), then work through `tests/CHECKLIST.md`. About 5 minutes.

| Step | Build | Automated | Manual |
|---|---|---|---|
| 1. Numbers | ✓ | ✓ main gate: dimensions, area, formatting | Spot-check printed rows on one real job against hand measurements |
| 2. Rows | ✓ | ✓ names, quantities, sort order | Read through the printed rows for the test model |
| 3. Template and layout | ✓ | ✓ blocks added to an empty inch doc and an empty mm doc | File → New (default template), run the command, get 11×17 pages; each detail shows only its part |
| 4. Dialog | ✓ | – | Preview shows; Cancel leaves nothing; OK, then one Undo removes everything |
| 5. Remove the old code | ✓ | ✓ full rerun | Rerun the step 3 check |
| 6. PM handoff | Release | ✓ | A PM's real job |

**Decide:** can the 22-object test model (`Group01`, `Group11`) go in `tests/`, or does it stay outside the repo? Which real job is used for spot checks?

---

## 8. Open questions

1. Components inside blocks: show the whole block instance in the detail, or render those rows as pictures? (3.9)
2. Does layer belong in the "identical part" key? (3.2)
3. Layer column: short name or full path? (3.3)
4. Dimensions: sorted L × W × T, or X/Y/Z as measured? (3.5)
5. Is a nested-group test model available to verify 3.1?
6. Ship both Parts Inventory and Parts Finishing, or Inventory only? (3.13)
7. Which shared folder hosts the `.yak` package? (6)
8. Test model and real job for testing? (7)
9. Excel export: one-way or two-way? (3.14)
10. Dialog or docked panel? Depends on how often PMs re-run the table. (3.14)

Raised by the [wireframes](wireframes/README.md) on 2026-11-23:

11. How does the plug-in name the layout pages? The title prints the page name up to any "(".
12. "JOBCODE - PROJECT" is fixed text in both page blocks. Should the plug-in fill it in, and from what, or do people edit it?
13. The MATERIAL heading prints the Layer field, and FINISH prints Finish + Material. Is that intended?
14. The template's fields are fixed, so what does turning a column off in the dialog do? An unwritten value prints `####` in some fields. (3.12)
15. Should the Excel export include the hand-ticked tracking columns (CNC'D? to ASSEM.?)? (3.14)

Resolved 2026-11-04: rebuild instead of fixing in place (1, 5). Detail views stay, adjustable by hand, instead of pictures; the template's `$DETAIL` names set the views, in world directions, with no automatic best angle (3.9).

Resolved 2026-10-07: picture thumbnails with zero model-space artifacts (3.9, reversed 2026-11-04); what counts as a part, the Assemblies/Components modes, and naming (3.1); template source is `2-7 Standard.3dm` (3.11); all layouts are 11×17 portrait, and printing on Letter is left to the print dialog; the preview shows header text and grid lines only, with no part data (3.12).
