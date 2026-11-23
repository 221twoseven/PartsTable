# Manual check in Rhino

Start Rhino from Visual Studio with F5 (profile **Rhino 8 - netcore**), so the debug build is loaded. Check the version in `PlugInManager` matches the build under test. Steps refer to the plan in `SPEC.md` section 5.

## Every build
- [ ] Open the test model. Select all parts and run `PartsTable`. No error. Before step 3, rows print in the command history; from step 3, layout page(s) appear.
- [ ] Each row has a name and a quantity (and detail views from step 3).
- [ ] Run `PartsTable`, press Escape, then run it again. The second run works normally.

## Numbers (step 1 onward)
- [ ] Pick 3 rows, measure the parts in Rhino (`BoundingBox` with CPlane on the main face), compare DimX/Y/Z.
- [ ] Switch the dimension style to feet-inches: values read like `1'-2 1/2"`, not mangled.
- [ ] Until step 5: run `PartsTableOld` on the same parts. Every difference is explained by a bug in `SPEC.md` section 4.

## Rows (step 2 onward)
- [ ] A group of several solids (an assembly, like a drawer) is one row in List mode Assemblies.
- [ ] A part with no material assigned: no crash, Material shows "None".

## Layout (step 3 onward)
- [ ] File → New, default template. Draw two boxes, run `PartsTable`. 11×17 portrait page(s) appear, no prompts about blocks.
- [ ] Same in a millimetre template: the table is the same physical size on the page.
- [ ] Each detail shows only its row's part (Isolate on). Double-click into one and rotate it: no other parts come into view.
- [ ] Nothing new in model space: `SelAll` selects the same number of objects before and after the run.
- [ ] Delete the layout pages and run again. The run is no slower than the first.

## Dialog (step 4 onward)
- [ ] The dialog opens with the last-used options and shows the empty-page preview.
- [ ] List mode Components: that assembly splits into one row per component.
- [ ] Projection Parallel vs Perspective: the details visibly change.
- [ ] Isolate off: neighbouring parts show in the details.
- [ ] Cancel: nothing added to the file.
- [ ] OK, then one `Undo`: all added pages, block instances and details are gone.
