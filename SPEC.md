# PartsTable: functionality spec

Status: draft for review, 2026-10-06.
Source reviewed: all of `PartsTable/PartsTableCommand.cs` (1,498 lines), `AttributesDialog.cs`, `PartsTablePlugin.cs` and `PartsTable.csproj`.

**How to mark this up:** each feature ends with a **Proposal** (Keep / Change / Drop / Decide). Write your answer inline, e.g. `→ Robert: keep, but …`.

---

## 1. Goal

A standalone Windows app for Project Managers:

1. Open a `.3dm` file without the Rhino UI, blocks or layouts.
2. See a grid with one row per part. An object is a part, and a **group counts as one part**. Identical parts collapse into one row with a quantity.
3. Each row has a thumbnail rendered in one of our custom display modes.
4. Export to Excel/CSV.

The app never modifies the source `.3dm`.

**Out of scope:** editing models, writing back to the `.3dm`, layouts, blocks, and printing to Rhino pages.

---

## 2. What exists today

`PartsTable` is a Rhino 8 command (a `.rhp` plug-in that targets net48, net7 and net8). Inside Rhino, the flow is:

1. **Precondition:** the document must contain at least one block definition. Otherwise the command stops with a help message ([L109](PartsTable/PartsTableCommand.cs#L109)).
2. **Selection:** the user picks objects. Picking any member of a group selects the whole group (`GroupSelect = true`, [L321](PartsTable/PartsTableCommand.cs#L321)).
3. **Options** on the command line ([L367](PartsTable/PartsTableCommand.cs#L367)): DisplayMode, Projection, Isolate, SortingMode, RespectGroups, PageBlock, RowBlock, PageAttributes and RowAttributes (each opens a checkbox dialog), and Help.
4. **Rows:** objects are bucketed into rows (by group or by object), identical rows are merged into a quantity, and rows are sorted.
5. **Layout output:** runs `_Layout`, places a "page block" and then one "row block" per row. It writes values as user text on each row block, which the block's text fields display. It creates detail viewports inside the row block's `$DETAIL` rectangles, zooms each one to the row's objects and hides everything else, and adds new layout pages as rows overflow.
6. **Settings** persist between runs through the plug-in's settings.

The extraction is the valuable part. The layout and block machinery is about 60% of the code, and we're dropping it.

---

## 3. Feature inventory

### 3.1 Row bucketing (groups)

**Today** ([L556–620](PartsTable/PartsTableCommand.cs#L556)):
- **RespectGroups on:** an object in one or more groups is keyed by the **last** entry of `GetGroupList()`, assumed to be the top-level group. The row then gets **all members of that group**, including ones that weren't selected. Ungrouped objects get one row each.
- **RespectGroups off:** one row per selected object. Because of `GroupSelect`, that means one row per group member.

**Issues:**
- You report that toggling RespectGroups has no visible effect. The code branches on it correctly, so the suspected cause is how the toggle is read (bug B1). The test model does contain groups (22 objects, top-level groups `Group01` with 7 objects and `Group11` with 2), so "the model has no groups" is ruled out.
- "Last entry is the top-level group" is an assumption. Rhino lists groups in the order they were added to the object, which matches nesting order in normal use but isn't guaranteed. **Needs verifying on a model with nested groups.**
- A group inside a block definition is invisible to this logic, because only the instance is in the document.

**Proposal:** Change. The new app always treats the top-level group as one part. It finds the top-level group by walking group membership (the group whose members are a superset), not by list position. A **"Split groups"** toggle can be added if PMs ever want per-object rows. **Decide:** do you want that toggle in v1?

### 3.2 Quantity (identical parts)

**Today** ([L627–696](PartsTable/PartsTableCommand.cs#L627)): two rows are "the same part" when the **sorted list of member names** and the **sorted list of member surface areas** both match. Areas are rounded to the model's absolute tolerance. Unnamed objects use their geometry type name (`Brep`, `Mesh`…). Block instances use the block definition name.

**Issues:**
- Layer, material and color are **not** part of the key. Two same-named, same-area parts with different materials merge into one row, and the row shows only one material.
- When rows merge, the **last** one wins (`objectQuantities[key] = (rObjs, …)`). Thumbnail, Object ID, layer and so on all come from that last instance.
- Rounding happens at a boundary (`Math.Round(area / tol) * tol`), so two "equal" areas either side of a rounding step can split into separate rows.
- Area is a squared quantity but is rounded with a *length* tolerance.

**Proposal:** Keep the idea (name + geometry signature) and fix the details. The key becomes name + material + rounded area (+ rounded bounding-box dimensions?). Compare within a tolerance, not by rounding. **Decide:** which fields define "same part" for PMs? Is name + material + size enough, or does layer matter too?

### 3.3 Columns

Defaults in brackets are whether the column is on by default and, for multi-object rows, the default merge mode.

| Column | Source today | Notes | Proposal |
|---|---|---|---|
| Name [on, Intersection] | `Attributes.Name`; the block definition name for block instances | For grouped rows, see 3.4. The group's *own* name is never used. | Change: use the **group name** when it has one, else merge the member names. Decide. |
| ObjectId [on, CommaSeparated] | Object GUID(s) | Was meant for live text fields in Rhino. Means nothing to a PM. | Drop (keep internally for click-to-zoom later) |
| Layer [on, MostCommon] | `doc.Layers[i].Name` | Short name only, so nested layers with the same name are ambiguous. | Keep, use the full path (`Parent::Child`) |
| Material [on, MostCommon] | `rObj.RenderMaterial?.Name`, else "None" | The sort uses `GetRenderMaterial(true)` but the column uses `RenderMaterial`, which can disagree for by-layer materials. Unverified. | Keep, use one consistent lookup that resolves by-layer and by-parent |
| Color [off, MostCommon] | `Attributes.DrawColor(doc)` as hex | Resolves by-layer color. | Keep (off by default?) |
| DimX / DimY / DimZ [on] | Oriented bounding box (3.5) | Formatted per the current dimension style. | Keep |
| DimXYZ [off] | "XxYxZ" | | Keep as a format option |
| DimUnits [on, Name or Symbol] | Dimension style's length unit | | Keep |
| Area [off] | Sum of `AreaMassProperties` | **Bug B6:** unit scaling is wrong. | Keep, fixed |
| Quantity [on] | 3.2 | | Keep |
| QuantityMultiplier [off] | Always "1" | Was a hook for text-field maths. | Drop. An editable "× assemblies" field in the app is a possibility. Decide. |
| Finish / Assembly / Notes [on/on/off] | Blank placeholders | Filled in by hand on the layout. | **Decide:** editable columns in the grid that are saved per model (sidecar file) and exported? |
| PageRowNum, NumPageRows, TotalRowNum, NumTotalRows; page attributes Page, NumPages, DimUnits, Notes | Layout pagination | | Drop. A row number column is enough. |

### 3.4 Merging attributes for grouped rows

**Today** ([L220](PartsTable/PartsTableCommand.cs#L220)): each text column has its own mode:
- **CommaSeparated:** joins all members' values.
- **First:** the first member's value.
- **MostCommon:** the most frequent value.
- **Intersection:** the longest common substring of the members' values.

**Issues:**
- Intersection, which is the default for Name, is character-based and not word-based. `"Dresser Side", "Dresser Top"` gives `"Dresser "` with a trailing space. `"Leg", "Shelf"` gives `"e"`.
- CommaSeparated repeats duplicates.
- A global `groupHandling` setting is loaded and saved but never used ([L148](PartsTable/PartsTableCommand.cs#L148)). The help text describes a "GroupHandling" command option that doesn't exist.

**Proposal:** Simplify. Use the group's name when it has one. Otherwise use the common word prefix of the member names, falling back to the first name. For layer, material and color, show the single value if all members agree, else "Mixed", with the distinct values in a tooltip or an expanded child row. **Decide:** is that OK, or do PMs need the per-column modes?

### 3.5 Dimensions (oriented bounding box)

**Today** ([L1022–1046](PartsTable/PartsTableCommand.cs#L1022), [L1174–1316](PartsTable/PartsTableCommand.cs#L1174)):
1. Collect every **planar** face of each object. Breps, extrusions and SubDs are converted to Breps, and each mesh face becomes a small Brep. Block instances recurse into the definition.
2. For each face, sum the areas of the *other* faces that are coplanar with it within tolerance. The face with the largest sum gives the "majority plane".
3. In a group, the member whose majority plane has the largest coplanar area provides the plane for the whole row.
4. The row's size is the bounding box of all members, measured in that plane. DimZ is therefore the thickness normal to the main face. That's well suited to sheet goods and panels.

**Issues:**
- **B7:** a face doesn't count its own area. A part whose largest face has no coplanar partner can lose to smaller faces that do. For a simple box nothing is coplanar, so every score is 0 and **the first face wins by accident**.
- **B8:** in-plane rotation (which edge is X and which is Y) comes from the face's surface parameterization, so it's arbitrary. Panels at an angle to their face's UV give boxes that are too big.
- **B9:** for block instances, faces are taken from the *definition* (untransformed) while the box is measured on the *instance*. Rotated or scaled blocks get the wrong plane.
- **B10:** no planar faces (spheres, pipes, organic SubD, curves) means the plane is `Plane.Unset`. What that produces is undefined and unverified.
- **B11:** the `Surface` branch never runs (`GetType() == typeof(Surface)`, but `Surface` is abstract), so lone planar surfaces contribute nothing.
- **B12:** meshes: it reads `mesh.Normals[index]`, which throws if the mesh has no normals, and building one Brep per mesh face is extremely slow on real meshes.
- The order of DimX and DimY isn't normalized. Many parts lists expect L ≥ W ≥ T.

**Proposal:** Keep the concept and rewrite the algorithm:
- Plane = the largest total area of coplanar planar faces, **including the face's own area**.
- In-plane rotation = the minimum-area rectangle of the projected geometry (rotating calipers on the 2D hull). Fallback when there are no planar faces: the minimum-volume box from PCA, or the world-aligned box.
- Output length, width and thickness sorted, with an option for raw X, Y and Z.
- Transform instance geometry before measuring.

**Decide:** sorted L × W × T, or X/Y/Z?

### 3.6 Area

**Today:** the sum of `AreaMassProperties.Compute` per object, recursing into block definitions.

**Issues:**
- **B6:** it's scaled by the *linear* unit factor (`area * UnitScale`) when it should use the factor squared.
- **B9 applies here too:** block instance scale is ignored.

**Proposal:** Keep, fixed.

### 3.7 Units and number formatting

**Today** ([L894–898](PartsTable/PartsTableCommand.cs#L894), [L1390](PartsTable/PartsTableCommand.cs#L1390)): values are converted from model units to the **current dimension style's** length unit, with its display mode (decimal, fractional inches, or feet-inches) and precision. Fractions are rewritten into Rhino's `[[x/y]]` stacked-fraction syntax.

**Issues:**
- **B13:** the stacked-fraction rewrite splits on `-`, which mangles feet-inches (`1'-2 1/2"`).
- "Current dimension style" is whatever was last active in the file. Unpredictable for a PM.

**Proposal:** Change. App setting: output unit plus decimal/fraction and precision, defaulting to the model's dimension style. Export raw numbers to Excel (with the unit in the header) so they can be summed. No stacked-fraction syntax.

### 3.8 Sorting

**Today** ([L703–764](PartsTable/PartsTableCommand.cs#L703)): sort by Name, Layer or Material, or None.

**Issues:**
- **B14:** the sort key "None" is `objectIndex.ToString()` in a string-sorted dictionary, which orders rows 0, 1, 10, 11, 2…
- **B15:** "Material" sorting dereferences `RenderMaterial.Name` without a null check and can crash.

**Proposal:** Drop. Use the grid's click-to-sort columns instead (built into the grid control).

### 3.9 Thumbnails

**Today** ([L1082–1135](PartsTable/PartsTableCommand.cs#L1082)): one detail viewport per `$DETAIL` rectangle in the row block. The view is chosen by name suffix (`_Top`, `_SW`…) and otherwise cycles SW, NE, SE, NW, Top, Front, Right, Bottom, Back, Left. Options: parallel or perspective (50 mm lens), "Isolate" (hide everything else in that detail), and any installed display mode (default "Shaded").

**Proposal:** Keep the concept:
- One thumbnail per row, plus an optional larger preview.
- App settings (as planned): the folder of display-mode `.ini` files and their textures, the default mode, size, view (named directions as above) and projection.
- Isolation is always on.
- No grid, axes or world-axis icon.

### 3.10 Settings and UI

**Today:**
- Settings persist in Rhino's plug-in settings.
- Margins are loaded but never used (**B16**).
- A hard-coded `rowAttributesDict` decides whether dimensions are computed. It ignores the user's checkbox choices, so dimensions are always computed (**B17**).
- `pageAttributesDict` is unused.

**Proposal:** a single `settings.json` next to the exe (or in `%AppData%`). It holds: display-mode folder, default mode, thumbnail size, view and projection, units, and visible columns.

---

## 4. Bug list (from this review)

**Carries over?** answers whether the bug matters for the new app.

| # | Where | Bug | Carries over? |
|---|---|---|---|
| B1 | [L411](PartsTable/PartsTableCommand.cs#L411) | Toggles are read through `getOption.Option().CurrentToggleValue`, not `respectGroupsToggle.CurrentValue`. This is the likely cause of "RespectGroups has no effect"; Projection and Isolate may be affected too. Not yet proven. | No (new UI) |
| B2 | [L256](PartsTable/PartsTableCommand.cs#L256) | `attributesKVP != null \|\| attributesKVP.Length != 0` should be `&&`, so a null value throws. `dict[kvp.Key]` also throws if a saved key is ever renamed or removed. | No |
| B3 | [L222](PartsTable/PartsTableCommand.cs#L222) | `stringGroup == null \| stringGroup.Count == 0`: the non-short-circuit `\|` throws on null. | No |
| B4 | [L1359](PartsTable/PartsTableCommand.cs#L1359) | `GetStringIntersection` mutates the caller's list, and the result is character-based (3.4). | Rewritten |
| B5 | [L690](PartsTable/PartsTableCommand.cs#L690) | Merged rows keep the *last* instance's objects. | Rewritten |
| B6 | [L1041](PartsTable/PartsTableCommand.cs#L1041) | Area is scaled by the linear factor, not its square. | Fix in port |
| B7 | [L1289](PartsTable/PartsTableCommand.cs#L1289) | A face's own area isn't counted in its plane score. | Fix in port |
| B8 | [L1035](PartsTable/PartsTableCommand.cs#L1035) | Arbitrary in-plane rotation of the bounding box. | Fix in port |
| B9 | [L1157](PartsTable/PartsTableCommand.cs#L1157), [L1182](PartsTable/PartsTableCommand.cs#L1182) | Block instance transform ignored for area and plane. | Fix in port |
| B10 | [L1248](PartsTable/PartsTableCommand.cs#L1248) | `Plane.Unset` when there are no planar faces gives undefined dimensions. | Fix in port |
| B11 | [L1235](PartsTable/PartsTableCommand.cs#L1235) | `typeof(Surface)` check never matches. | Fix in port |
| B12 | [L1218](PartsTable/PartsTableCommand.cs#L1218) | Mesh normals index can throw, and building one Brep per mesh face is very slow. | Fix in port |
| B13 | [L1409](PartsTable/PartsTableCommand.cs#L1409) | Fraction rewrite mangles feet-inches. | No (no stacked fractions) |
| B14 | [L758](PartsTable/PartsTableCommand.cs#L758) | "None" sort orders rows as strings. | No |
| B15 | [L743](PartsTable/PartsTableCommand.cs#L743) | Null `RenderMaterial` crashes the Material sort. | Check in port |
| B16 | [L308](PartsTable/PartsTableCommand.cs#L308) | Margin settings are loaded and never used. | No |
| B17 | [L767](PartsTable/PartsTableCommand.cs#L767) | Whether dimensions are computed reads a hard-coded dictionary, not the user's choices. | No |
| B18 | [L48](PartsTable/PartsTableCommand.cs#L48) | Escape handler isn't unsubscribed on early returns, so it leaks across runs. | No |

---

## 5. Technology: where the expectation sits

| Option | Reads names, layers, materials, groups | Areas and oriented boxes | Renders our display modes | Needs a Rhino licence per PM | Notes |
|---|---|---|---|---|---|
| **Rhino.Inside (chosen)** | Yes | Yes (full RhinoCommon) | Yes | **Yes**. An expired 90-day evaluation stops plug-ins and Rhino.Inside. | Spike: renders "Bobi 3" correctly on the first capture; the second capture crashes in a console host (see 6). |
| **rhino3dm** (McNeel's open-source library, MIT; the basis of the web 3dm viewers) | Yes | Bounding boxes yes. Area and planar-face analysis are limited (no `AreaMassProperties`), so we'd have to compute them from the mesh ourselves. | **No.** Only render meshes stored in the file, through our own renderer (e.g. three.js or a WebView), which won't match Rhino display modes. | No | Possible fallback for a "no Rhino installed" mode with plain shaded thumbnails. |
| **"Free Rhino Viewer"** | — | — | — | — | McNeel has no current free Windows viewer and nothing open source to borrow from. The old Rhino 3DM Viewer was discontinued years ago, and McNeel now points people to the evaluation version. The free viewers available are the iOS app (iRhino 3D) and browser viewers built on rhino3dm. **Decide:** was a specific viewer meant? |
| **Embedded preview image** | — | — | Whole-model image only, in whatever view was saved | No | Every `.3dm` carries a small preview bitmap. Not per-part, so not useful for rows. |

**Conclusion:** Rhino.Inside stays. The open-source piece worth knowing about is **rhino3dm**. It could let the app open files and show the table on machines without a Rhino licence, with plain thumbnails instead of display-mode renders, if that ever matters. **Decide:** does every PM have (or can they get) a Rhino 8 licence?

---

## 6. Spike results so far (Rhino.Inside, thumbnails)

- Rhino.Inside 8.0.7-beta plus RhinoCommon 8 builds and starts against Rhino 8.35.
- The `.ini` import works, and so does rewriting the texture path (`Filename=` line). The environment map renders.
- **Fixed:** opening the user's `.3dm` directly let Rhino save it back after objects were hidden. The app must always open a temporary copy.
- **Open:**
  - With no window, every capture fails.
  - With a hidden window, the first capture works and any second capture crashes Rhino.
  - `ViewCapture` ignored the custom display mode.
  - Next try: a WinForms host with a message loop (the real app will be one anyway). Fallback: one short-lived Rhino process per batch of thumbnails.

---

## 7. Open questions (summary)

1. Groups: always one row per top-level group, or a "Split groups" toggle too? (3.1)
2. What makes two parts "identical" for the quantity? (3.2)
3. Group name vs merged member names; "Mixed" vs per-column merge modes. (3.3, 3.4)
4. Editable Finish, Assembly and Notes columns saved per model? Quantity multiplier? (3.3)
5. Dimensions as sorted L × W × T, or X/Y/Z? (3.5)
6. Units: follow the model's dimension style, or an app setting? (3.7)
7. Do all PMs have Rhino 8 licences? Was a specific "free Rhino Viewer" meant? (5)
8. Export: Excel with embedded thumbnails, CSV, or both?
