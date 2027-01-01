## How a ListView scrolls: its bars, the keys, the wheel, `EnsureVisible`, and what `Top` and `HitTest` say then (2026-12-30, #9272, #1085, `/make`, native and p-code, SP6)

**The question.** When a ListView of MSCOMCTL.OCX shows a scroll bar, how far each step goes in the four views, which keys and statements move the list, and what an item's place is afterwards. HexIDE's ListView doesn't scroll at all (#9272).

**The probe.** 111 small lists on a signed-in desktop at 100%, Windows 10, MS Sans Serif 8.25, on a form with ScaleMode 3. The list is 300 by 200 pixels with a border of 3, so its inside is 294 by 194. Its items are `Row 001`, `Row 002` and so on, mostly 100, without pictures: a row is 14 pixels high, the header 17. After each step the program read the window's two bars (`GetScrollInfo`), the first item (`LVM_GETTOPINDEX`), `GetFirstVisible`, `SelectedItem` and the events that came. Keys, wheel and clicks were messages posted to the control, and the bars' steps were sent to it. Native and p-code gave the same 477 lines.

### Report

**P is the number of whole rows that fit:** the inside's height without the header and without the lower bar, divided by a row's height, rounded down. Here (194 - 17) / 14, so 12, and 11 with the bar.

| | |
|---|---|
| The bar at the right | when there are more than P rows: with 13, not with 12. It takes 17 pixels of the width |
| The bar at the bottom | when the columns together are more than 2 pixels wider than the inside: with 400, not with 296 in 294. It takes 17 pixels of the height, so P can get smaller, and then the other bar comes too |
| It scrolls | **by whole rows.** The last position has the last row at the bottom, whole: with 100 rows and P = 12 the first one is then row 89 |
| One step of the bar, and a page | 1 row, and P rows |
| The wheel | **3 rows for a notch of 120,** but at most P - 1, and at least 1. Half a notch does nothing, the second half does. It works without the focus on the list, and on a disabled one, when the message reaches it |
| Along the bottom | 6 pixels a step, and as much as is seen for a page |

**`EnsureVisible`** moves the list as little as possible. A row below comes to the bottom, whole; one above comes to the top; one that's seen whole moves nothing, and one that's cut at the bottom does. It doesn't move the list sideways, doesn't select, and gives True.

**The keys** select an item and then move the list as `EnsureVisible` does. Each raises KeyDown, ItemClick and KeyUp, in this order:

| | |
|---|---|
| Down, Up | the next one, from the selected item on, **also when that isn't in sight:** the list jumps back to it. Down on the last item and Up on the first raise no ItemClick |
| Home, End | the first and the last |
| PageDown | the last row that is seen whole. If that's the selected one already, P - 1 further, at least 1, so the old one is now at the top |
| PageUp | the same the other way round |
| Left, Right | the list goes 6 pixels sideways. The selected item stays, and its ItemClick comes all the same |
| Space | nothing moves |

PageUp on the first item and PageDown on the last raise ItemClick too.

**A click on the last row, when it's cut,** selects it and doesn't move the list.

**What the program does while the list is scrolled:**

| | |
|---|---|
| Rows added, wherever, or removed | the position stays the same number, so the rows in it may be others. A new row at the end isn't scrolled to |
| So many removed that the position is beyond the end | the last position there is |
| `Clear` | the start |
| `Sorted` | the position stays |
| `SelectedItem =`, `Selected = True`, `Checked`, `Text`, `FindItem`, `Refresh`, hidden and shown | nothing moves |
| `StartLabelEdit` | the row comes into sight |
| Another `View`, also when it's set back | the start |
| A higher list | the position stays, except at the end: then no room is left empty, and more rows are seen above |
| A lower one, a wider or a narrower one | the position stays |
| Narrower columns, or one taken away, while the list is moved to the right | as far to the left as is needed to leave no room empty |
| `EnsureVisible` while the list is hidden | is kept |

### List

It scrolls sideways, **by whole columns,** and has no bar at the right. A column here has 12 items (177 / 14) and is 96 pixels wide, so 3 columns fit whole.

- The bar comes when the items need more columns than fit whole: with 41 items, not with 29.
- A step is one column and a page as many as fit. The wheel goes 3 columns, but at most one less than fit.
- Left and Right select the item beside, 12 away. PageDown and PageUp go 36 items on or back, and where that's beyond the end, to the same line of the last column.
- With another height the number of items in a column changes, and the position goes on counting columns: the third column stays the first that's seen, with other items in it.
- A row added at 1 brings the list back to the start. In Report it doesn't.

### Icon and small icon

They scroll **by pixels,** and have both bars when they need them. The inside's size + 2 is a page.

- **A step is 21 pixels in both, a notch of the wheel 63.**
- `EnsureVisible` and the keys move the list so far that the item is just seen: up to its top edge (in icon view 2 pixels less, the cell's top), or down to the bottom edge of its label.
- Left and Right go to the item beside, Up and Down to the one above and below, by the rule under this list. PageDown goes as many whole lines on as fit, in the same place of the line: 4 lines of 43 in icon view, 13 of 14 in small icon. Where that's beyond the end, the last item.
- **An item added at 1 brings the list back to the start,** and no other item moves. The new one goes where [the rule for cells](#which-cell-an-item-gets-in-icon-and-small-icon-view) puts it, with 7 and with 60 items usually the last place. In icon view with `Arrange` 1 the list went back to 13 pixels from the start. (2027-01-01, both views, `Arrange` 0, 1 and 2; before, this line said that all were arranged anew.)
- Wider or narrower, the items stay where they are; then a bar comes at the bottom.

**How far the bars reach** (2026-12-31, 180 rows: both views, no pictures, 16 and 32, six kinds of names, lists 100 to 300 wide):

- **By the items' own rectangles, picture and name, not by the cells.** The bar at the bottom comes when an item ends past the inside, and its range is that end. 179 of 180; the last has the bar with all items inside.
- So three columns of 96 in an inside of 279 have no bar as long as the third column's names are short.
- The bar at the side reaches to the lowest item's end. In icon view 23 of 90 rows go 14 further, where a name is cut to two lines and needs three.

**How many in a line, and where an arrow leads** (2026-12-30, 32 shapes: both views, `Arrange` 0, 1 and 2, no ImageList and ones of 16 and 32, two widths, five fruits and forty short names; each arrow from each of the first 16 items; native and p-code alike).

The names were short; long ones follow below.

| Icon view | A cell | In a line at 183 inside | at 296 |
|---|---|---|---|
| no ImageList | 43 by 43 | 4 | 6 |
| pictures of 16 | 59 by 59 | 3 | 5 |
| pictures of 32 | 75 by 75 | 2 | 3 |

- **The whole width counts, also under a bar at the side:** five of 59 are 295, and stay five with a bar of 17 there.
- **An arrow goes to the nearest item that lies at least as far in its direction as to the side.** If there is none, it stays. A script checked that against all 1,168 arrows, in both views and with every `Arrange`: none is otherwise.
  - **So Right at a line's end and Left at its start go nowhere.** They don't go on to the next line.
  - **Down can go aslant:** three in a line, five items, from the third at 139,2 to the fifth at 80,61: 59 down, 59 to the side. Four in a line, from the third at 107,2, it stays: the fifth at 21,45 is 43 down and 86 to the side.

### Which cell an item gets, in icon and small-icon view

Measured 2026-12-30: 258 rows with everything set by code, native and p-code, and 432 with `View`, `Arrange`, `Icons` and `SmallIcons` from the designer and the items added in `Form_Load`, p-code, 353 of them natively too. Names were short (`i1`), `Quarterly report 1`, longer still, and mixed. `LVM_GETITEMPOSITION` gave the places. A script with this rule and the names' widths in MS Sans Serif 8 gets the 258, and 358 of the 360 it was asked of the others.

**With `Arrange` 0, the default, a new item takes the first free cell,** counted along the lines from the top. A cell is free if no earlier item's name reaches into it. **The name counts at its full length in one line,** 4 pixels wider than its text, though it's drawn in two:

| Icon view, pictures of 32, 300 wide | In a line |
|---|---|
| `i1`, `Row 001` | 3: at 21, 96, 171 |
| **`Quarterly report 1`** | **2: at 21 and 171. Each second cell stays empty** |
| `Report 2026 1` to `9`, then `10` on | 3, then 2: one figure more and the name is wider than 75 |
| a, a long one, bb, a long one, c, and so on | a long one costs its neighbour the cell, a short one doesn't |

(discriminating: with `LabelWrap = False` the same names stand 3 in a line.)

- **In icon view the name reaches to both sides,** in small-icon view from the picture to the right.
- **The new item's own name doesn't matter.** A long one goes into a free cell beside a short one, and over the list's edge.
- **Nothing moves afterwards.** Take item 3 out, and its cell stays empty until the next new item gets it. An item added at 1 goes to the first free cell, usually the last. Another width, another name for item 1, `Refresh`, and Report view and back change nothing. `Sorted = True` and `Arrange = 2` place all anew.
- **The bar at the side counts if it's there when the item comes.** 100 items added in one go to an empty list stand as if there were no bar. Added one by one with `DoEvents`, those after the bar's coming have 17 pixels less.

**With `Arrange` 2** (`lvwAutoTop`) icon view goes cell by cell, one item in each. Small-icon view keeps the rule above. Taking an item out and another width place all anew, in both. An item added at 1 still goes to the end. **With `Arrange` 1** each item has one cell, down the columns: as many below each other as fit, and then the next column, also past the right edge. At 300 by 200 the 16th of 16 items with pictures of 32 stands at 546.

**Items added in Report** and shown as icons for the first time go cell by cell even with `Arrange` 0.

**A small icon's cell** (2026-12-31, 234 orders of the steps `View =`, `SmallIcons`, items added, `Show`, `Clear`, with each of the four views saved in the form; native and p-code alike). `P` is the picture's width, `T` the widest text. A script with this rule gets 227 of the 234.

- **It's 96 + P. Only leaving icon view by code makes it narrower.**
- **It's the same number as a List column's width.** Setting `SmallIcons` puts it back to 96 + P.
- `View =` something else while the view is icon view: **T + 12 + P, or 8 + P if the list is empty.** Between Report, List and small icons it stays; only after such a change does entering List work it out once more.
- Without pictures the items there are placed with the narrow number, and it's 96 again right after.
- **Between icon and small icons an item keeps its cell,** by column and row, also by way of List or Report. Only items that have none yet are placed: those added in Report or List.

| Pictures of 16, `file 10` the longest name | Cell |
|---|---|
| Report, List or small icons saved in the form, then `View = 1`; `SmallIcons` before or after the items | 112 |
| Report, then icon view, then small icons, as from a menu | **56** |
| icon view saved, `SmallIcons`, `View = 1`, then the items | **24** |
| icon view saved, `View = 1`, `SmallIcons`, then the items | 112 |
| icon view saved, `View = 3`, the items, `SmallIcons`, `View = 1` | 112; without pictures 8 |

**Overturned, and ours:** this page said that `SmallIcons` set before `View = 1` makes the cell narrow. It does so only from icon view, which is the view of a new ListView, and every row then had started there.

- With so narrow a cell the first-free rule does all the spacing: `i1` with pictures of 16 stands every 48, `Quarterly report 1` every 120.
- **With a name wider than the first cell's way to the edge, `Arrange` 1 and 2 in icon view push all items right,** so that it's seen whole: from 21 to 27, 39 or 61. Not in every run: one row had it natively and not in p-code. No rule I'd defend for when.

### `Checkboxes` in the four views

Measured 2026-12-31, `/make`, native and p-code, and in the 239 rows of `HitTest` below. 184 more rows had `Checkboxes = True` before, between and after the pictures, the items and `Show`.

- **Each item keeps room for a box only if `Checkboxes` was on when it was added.** A small icon with a picture of 16 and `de` is 54 wide with it and 38 without, and stays so when `Checkboxes` is switched on later. Switched off, all lose it.
- **In List and Report every item moves 16 to the right at once,** whenever it was added.
- **A cell's width counts it only where it's worked out anew,** on leaving icon view: `T + 12 + P + 16`, `8 + P + 16` for an empty list. `Set SmallIcons` gives 96 + P with boxes and without, before or after them.
- **In icon view an item takes two cells if `Checkboxes` is on when it gets its place:** 107, 193, 279 and 365 for the second to fifth item without pictures, where it's 64, 107, 150 and 193 without boxes; the same with cells of 59 and 75. So also for items added in Report before the boxes and shown as icons after them. One that stood in icon view before the boxes came keeps its one cell.
- **A row without pictures is 17 high** in Report, List and small icons, 14 without the box. With pictures of 16 it's 17 in both.
- **`HitTest` finds the item at its box.** In Report the box is found at 3 to 15, nothing at 16 and 17, and the name from 18 on. In List and small icons it's one stretch from 0 to the name's end.

### Another font: rows, columns, cells, and a label's editor

Measured 2026-12-30 in all four views, native and p-code: MS Sans Serif 8.25, 12 and 18, Arial 8.25 and Arial 14 bold; no pictures, 16 and 32; short names and `Quarterly report 1` to `30`. **`H` is the font's height in pixels** (13, 20, 29; 14, 22) **and `Z` the width of its `0`** (6, 9, 13; 6, 11).

| | |
|---|---|
| A row in Report and List, a small icon's height | the larger of `H + 1` and the picture's height + 1 |
| A column in List | below |
| A small icon's cell | `16 * Z` and the picture, where it's 96 and the picture with the usual font |
| A cell in icon view | 43 and the picture, **whatever the font** |

A small icon's name takes its text + 4 pixels, in every one of these fonts.

**A column in List view depends on when things happen.** 150 orders of the steps `View =`, `SmallIcons`, items added, `Show`, `Refresh`, `Clear`. `T` is the widest text, `P` the picture's width, and the numbers are for the usual font and pictures of 16:

| | Column |
|---|---|
| Without pictures, filled before the list is seen, or on a form that's shown with nothing repainted between | **`16 * Z`, 96, however long a name is.** It's cut off, and stays so at later repaints |
| Without pictures, an item added once the list has been seen with others in it | at the next repaint the larger of 96 and `T + 12`: 169 |
| With pictures, `View = 2` saved in the form | the larger of `16 * Z + P` and `T + 12 + P`: 112, or 185 |
| With pictures, `View = 2` by code once the list has them | `T + 12 + P` alone, also when it's narrower: 100, or 33 for an `x` |
| Read right after `View = 2`, before a repaint | `T + 12 + P`, and **8 + P for an empty list,** so 8 for the items added next, until the repaint |

- `Clear` and a new ImageList go back to `16 * Z + P`.
- A longer text for an item changes nothing, and neither does removing an item, a new `Width`, `Arrange` or `Sorted`.
- A larger `Font` once the list is seen doesn't change the column.

**Overturned:** a first version of this section said that the names never count without pictures. All its names fitted into 96.

**The editor of a label has the list's font,** face, size and weight, in every view, and a TreeView's too. It's `H + 4` high: 17, 24, 33; 18, 26. In MS Sans Serif it's as wide as the text + 18, at least 36, and its left edge is 1 pixel left of the name; in Arial it's wider, 116 for `Quarterly report 1` at 8.25, with 7 pixels to the left. In List and small-icon view it's centred on the row's height.

### `GetFirstVisible`, an item's place, and `HitTest`

- **`GetFirstVisible`** is the item at the top in Report and List. In the other two views it's the first one in the first line of which at least half is seen: at 63 the line from 56 to 70 counts, at 65 it doesn't. That fits all 144 positions that I read.
- **`Left`, `Top`, `Width` and `Height` of an item** are counted from the list's inside, in the form's units, **and change when the list scrolls:** row 1 had Top 17, under the header, and -515 with row 39 at the top. Items out of sight have a place too. They're whole pixels taken through hundredths of a millimetre, so 17 reads 17.00788 and 14 reads 13.98425.
- **`HitTest` finds what is drawn,** below.

### `HitTest`, and `Left`, `Top`, `Width`, `Height` in the four views

**The second probe** (2026-12-30, 239 rows, native and p-code alike). A list of four items (`beta`, `Alpha`, `gamma 10`, `delta`) on a form in twips, without pictures and with ones of 16 and 32, with and without `Checkboxes` and `FullRowSelect`. `HitTest` was asked for each pixel along two lines across and four down. The numbers here are pixels.

| | Item 1 is found across | and down |
|---|---|---|
| Report | 2 to 30, its label | 4 to 30 |
| Report, pictures of 16 | 2 to 46 | 1 to 33 |
| Report, pictures of 32 | 2 to 62 | 0 to 49 |
| Report, pictures of 16, `Checkboxes` | 3 to 15, the box, and 18 to 62 | 1 to 33 |
| Report, `FullRowSelect` | 0 to 200, the three columns | as without it |
| List, pictures of 16 | 0 to 40 | 0 to 16 |
| Small icon, pictures of 16 | 0 to 40 | 0 to 16 |
| Icon, pictures of 16, at 21 to 36 | 13 to 44 beside the picture | 0 to 19 and 22 to 36 |
| Icon, pictures of 32, at 21 to 52 | 13 to 60 beside the picture, 25 to 49 on the label | 0 to 35 and 38 to 52 |

- **It takes the picture and the label, on the row's whole height, and nothing beside them,** but with `FullRowSelect` the row. In icon view the picture counts 8 pixels further to each side.
- **It doesn't know of the header.** The rows go on upwards behind it, so a point there gives the item that would be there: 38 when 39 is the first. At the start it's item 1, up to one pixel less than a row above it.
- **It takes twips,** on a form in pixels too. A text that's a number is taken, Empty is 0, Null is error 13, a third argument 450.

| An item's | Left, Top | Width, Height |
|---|---|---|
| Report, pictures of 16 | 2, 17 | 45, 17: from the picture's left edge to the label's right one, and the row |
| Report, `Checkboxes` | 18, 17 | the same |
| Report, `FullRowSelect` | 2, 17 | 201, 17: the columns together |
| List, pictures of 16 | 0, 0 | 112, 17: the column |
| Small icon, pictures of 16 | 0, 0 | 41, 17 |
| Icon, pictures of 16 | 21, 2 | 32, 37 |
| Icon, pictures of 32 | 21, 2 | 48, 53 |

- On a form in twips these read 30.04725, 255.1181, 675.2126 and so on: whole pixels through hundredths of a millimetre.
- **In icon and small-icon view `Left =` and `Top =` move the item** to that place, and the others stay. In Report they're taken and do nothing. `Width =` and `Height =` are error 383.

### Measured, with no rule I'd defend

- **After `Checkboxes = True` with a row out of sight,** `GetFirstVisible` gave row 32 with 39 at the top, and 73 with 89.
- **After `Font.Size = 14`** with 38 rows above, 21 were above.
- **Without a header, 14 rows of 14 pixels in 194** brought no bar, though 13 fit whole. The 14th had been added after `HideColumnHeaders`.
- **A list too low for one row** jumped one row too far with Down and with `EnsureVisible`.
- **In List, before anything had scrolled it,** the bar's page was 5 columns, as if they were narrower, and 3 afterwards.

### An item removed in an icon view: its place stays empty (2026-12-31, #9308, `/make`, native and p-code, SP6)

**The question.** A list has items, and one from the middle is removed. Does an icon view close the gap?

**The probe:** 318 rows, saved in icon view, in small icons and in Report, shown and not shown: eight items, then steps in different orders, and every item's `Left` and `Top` read once at the end.

**It depends on whether the items have had their places.**

| | |
|---|---|
| Filled in Report, one removed, then `View = lvwIcon` | no gap |
| The items had places: the gap stays, also after Report and back, `Refresh`, or in a narrower list | 21, 64, 107, _, 193, 236 |
| **The next item added takes the first gap,** also one added in Report | with items 4 and 5 removed, that of item 4 |
| `Arrange` 1 or 2, whenever it's set | the gap closes |
| `Sorted = True` | in icon view the gap closes; set in Report, the places stay |
| `Clear` and filled again | from the first place |

**An item gets its place when the list is next painted, a place is read or the view changes, not at `Add`,** and then in the order of the items. So in one procedure in icon view:

- eight added and the fourth removed: no gap (discriminating: with `DoEvents` before the `Remove`, there's one)
- eight added, and then one at position 2: it stands second. With `DoEvents` in between it stands last.

`View = lvwIcon` gives all of them their places at once, without a paint.
