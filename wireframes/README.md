# Wireframes

Drawings of what PartsTable shows and what it makes, so everyone builds and reviews the same thing.

- **The pages (2, 3)** are traced from the table blocks in the office template `2-7 Standard.3dm` (read 2026-11-23). Column positions, headings, and which field prints where are as the template has them. The sample parts are made up.
- **The dialog (1)** has the options listed in SPEC 3.12. Their arrangement is a proposal.
- **The Excel export (4)** comes after 2.0 (SPEC 3.14). Its layout is a proposal.
- The pages show what the dialog as drawn would make: Components mode, so PART OF is filled, sorted by Name.
- Red numbers match the notes under each drawing. Every **Decide** is also in SPEC section 8.

How it runs:

1. Select the parts in Rhino and run `PartsTable`.
2. The dialog opens (drawing 1).
3. OK makes the layout pages (drawing 2 or 3) as one undo step. Cancel changes nothing.

## 1. Dialog

![PartsTable dialog](1-dialog.svg)

1. **Table type** appears only if both tables ship. **Decide:** both, or Parts Inventory only? (SPEC 3.13)
2. **Views:** each row's detail view uses this display mode and projection. Isolate hides every other object in that view (SPEC 3.9).
3. **Columns:** defaults from SPEC 3.3. But the template's fields are fixed. Turning a column off can't remove it from the page; it only stops the value being written. Some fields then print `####`, such as NOTES on Parts Finishing, and Notes is off by default. **Decide:** what "off" should do, or whether this group goes.
4. **Preview:** the empty page as it will print, with header and grid lines only. No part data and no views (decided 2026-10-07).
5. **OK** makes all the pages as one undo step. **Cancel** changes nothing.

## 2. Parts Inventory page

![Parts Inventory page](2-parts-inventory.svg)

11×17 portrait. Page block `$PartsInventory_Page_11x17_A`; rows are `$PartsInventory_Row_11x17_A_Small`, 0.75 in tall.

1. **Title:** the layout page's name up to any "(", then "- PARTS INVENTORY". **Decide:** how the plug-in names the pages. The spec doesn't say.
2. **JOBCODE - PROJECT** is fixed text in the page block, so every table prints it as is. **Decide:** should the plug-in fill it in, and from what, or do people edit it?
3. **Name and size:** the name follows SPEC 3.1. The size is DimX x DimY x DimZ, in the units shown in the heading. **Decide:** sorted L × W × T, or X/Y/Z as measured? (SPEC 3.5)
4. **VISUAL:** one live detail view per row. Its rectangle is named `$DETAIL` with no view suffix, so it gets the first view in the cycle, SW isometric (SPEC 3.9).
5. **The headings don't match the field names.** MATERIAL prints the part's **Layer**, and FINISH prints **Finish + Material** (the render material). **Decide:** is that intended, with layers named after the stock (MDF, Birch Ply) and render materials after the finish?
6. **QUANTITY** is Quantity × QuantityMultiplier, calculated by the text field.
7. **PART OF** is the Assembly field: the outermost group or block the component came from. It's blank in Assemblies mode.
8. **CNC'D? to ASSEM.?** are tracking columns, ticked by hand on the printout. The plug-in leaves them empty. The spec doesn't mention them.
9. 20 rows per page, then a new page. "PAGE n of m" counts them.

## 3. Parts Finishing page

![Parts Finishing page](3-parts-finishing.svg)

Page block `$PartsFinishing_2Col_Page_11x17_A`, with two columns of `$PartsFinishing_2Col_Row_11x17_A_Large` rows, 1.5 in tall. The title, JOBCODE and page count work as on Parts Inventory.

1. **UNITS** prints the dimension units for the page. Sizes carry them too.
2. **FRONT VIEW / BACK VIEW:** the labels say front and back, but the detail rectangles are named `$DETAIL1` and `$DETAIL2` with no suffix. The plug-in would show SW and NE isometric views instead. Fix when the template is exported (plan step 3) by renaming them `$DETAIL1_Front` and `$DETAIL2_Back`. The drawing shows the intended front and back.
3. FINISH prints Finish + Material, and MATRL. prints the Layer, as on Parts Inventory (note 5 there).
4. **AREA** prints the length unit ("in") after the area. It should be square units (in²). Fix in the template at step 3.
5. Rows fill column 1 (10 rows), then column 2, so 20 per page.

## 4. Excel export (after 2.0)

![Excel export](4-excel-export.svg)

`PartsTableExport` (SPEC 3.14).

1. One image per row, captured from the row's detail view on the layout. It floats over the cell, anchored to its row, so sorting or filtering in Excel can misplace it. Parts Finishing would have two image columns, front and back.
2. The columns follow the printed table, including anything typed in by hand. Material and Finish mean what the table prints under those headings (Parts Inventory, note 5).
3. **Decide:** include the hand-ticked tracking columns? They're arguably more useful in a spreadsheet than on paper.
4. One sheet per table. **Decide:** one-way, where the spreadsheet is a deliverable, or two-way, where edits come back into Rhino? The proposal is one-way first (SPEC 3.14).
