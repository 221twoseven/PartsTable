# Manual check in Rhino

Start Rhino from Visual Studio with F5 (profile **Rhino 8 - netcore**), so the debug build is loaded. Check the version in `PlugInManager` matches the build under test.

## Every build
- [ ] Open the test model. Select all parts and run `PartsTable`. No error. Layout page(s) appear.
- [ ] Each row has a thumbnail, a name and a quantity.
- [ ] Run `PartsTable`, press Escape, then run it again. The second run works normally.

## Options (step 1 onward)
- [ ] RespectGroups on: `Group01` (7 objects) is one row. Off: one row per object.
- [ ] Projection Parallel vs Perspective: thumbnails visibly change.
- [ ] Isolate on: thumbnails show only that row's part.
- [ ] A part with no material assigned: no crash, Material shows "None".

## Numbers (step 2 onward)
- [ ] Pick 3 rows, measure the parts in Rhino (`BoundingBox` with CPlane on the main face), compare DimX/Y/Z.
- [ ] Switch the dimension style to feet-inches: values read like `1'-2 1/2"`, not mangled.

## Blank file (step 4 onward)
- [ ] File → New, default template. Draw two boxes, run `PartsTable`. 11×17 portrait page(s) appear, no prompts about blocks.
- [ ] Same in a millimetre template: the table is the same physical size on the page.

## Dialog (step 5 onward)
- [ ] The dialog opens with the last-used options and shows the empty-page preview.
- [ ] Cancel: nothing added to the file.
- [ ] OK, then one `Undo`: all added pages and blocks instances are gone.
