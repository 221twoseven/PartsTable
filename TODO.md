# To do

Everything left to do on PartsTable, in one list. The details are in [SPEC.md](SPEC.md); each item says where.

- Tick an item in the same commit as the work that finishes it.
- When a decision is made, write it in SPEC.md with the date (where the question is raised, then move it to "Resolved" in section 8), and tick it here.
- New work or new questions go here and in SPEC.md together.

## Handoff

- [ ] New owner accepts the GitHub invite.
- [ ] Robert hands over `2-7 Standard.3dm`, the test model and a real job (README, "Not in the repo").

## Plan (SPEC section 5)

- [ ] **1. Numbers.** A new `PartsTable` command (2.0) with measuring and formatting ported and fixed (B6, B7, B9–B13), plus the automated check (SPEC section 7).
- [ ] **2. Rows.** List mode, material in the quantity key, merge modes and sorting (3.1, 3.2, 3.4, 3.8; B3–B5, B14, B15).
- [ ] **3. Template and layout.** Embedded blocks, 11×17 pages, detail views with the new isolation, and a table ID (3.9, 3.11, 3.14). Also:
  - [ ] Template: rename the Parts Finishing detail rectangles to `$DETAIL1_Front` and `$DETAIL2_Back`. Their labels say FRONT VIEW and BACK VIEW, but without a suffix they'd get SW and NE isometric views (3.11; wireframes, drawing 3, note 2).
  - [ ] Template: Parts Finishing prints AREA with the length unit ("in"). Make it square units (3.11; wireframes, drawing 3, note 4).
  - [ ] Write every user-text key the template reads, even when the value is empty. Several fields print `####` when a key is missing, such as PART OF in Assemblies mode and NOTES (wireframes, drawing 1, note 3).
- [ ] **4. Dialog** (3.12; wireframes, drawing 1).
- [ ] **5. Remove the old code:** `PartsTableOld`, `AttributesDialog.cs` and their settings.
- [ ] **6. Hand off a build to one PM.** Also:
  - [ ] Set up the `.yak` package and its shared folder (SPEC section 6).
  - [ ] Replace the placeholders that Rhino's plug-in manager and Package Manager show: `Company` and `Description` in `PartsTable/PartsTable.csproj` ("PartsTable Authors", "Description of PartsTable"), and the empty `PlugInDescription` fields in `PartsTable/Properties/AssemblyInfo.cs`.
- [ ] **7. More commands** (3.14): Update, Check, Clean and Export, in the order PMs ask for them. Check early that ClosedXML's `DocumentFormat.OpenXml` doesn't clash with Rhino's.

## Decisions needed (SPEC section 8)

None of these block step 1.

- [ ] 1. Components inside blocks: show the whole block instance in the detail, or render those rows as pictures? (3.9)
- [ ] 2. Does layer belong in the identical-part key? (3.2)
- [ ] 3. Layer column: short name or full path? (3.3)
- [ ] 4. Size: sorted L × W × T, or X/Y/Z as measured? (3.5)
- [ ] 5. A nested-group test model to verify 3.1.
- [ ] 6. Ship both tables, or Parts Inventory only? (3.13)
- [ ] 7. Which shared folder hosts the `.yak`? (6)
- [ ] 8. Which test model and real job, and can the test model go in `tests/`? (7)
- [ ] 9. Excel export: one-way or two-way? (3.14)
- [ ] 10. Dialog or docked panel? (3.14)
- [ ] 11. How does the plug-in name the layout pages? The title prints the page name up to any "(". (Wireframes, drawing 2, note 1)
- [ ] 12. "JOBCODE - PROJECT" is fixed text in both page blocks. Should the plug-in fill it in, or do people edit it? (Drawing 2, note 2)
- [ ] 13. MATERIAL prints the Layer field, and FINISH prints Finish + Material. Intended? (Drawing 2, note 5)
- [ ] 14. What does turning a column off in the dialog do, given that the template's fields are fixed? (3.12; drawing 1, note 3)
- [ ] 15. Should the Excel export include the hand-ticked tracking columns (CNC'D? to ASSEM.?)? (3.14; drawing 4, note 3)
