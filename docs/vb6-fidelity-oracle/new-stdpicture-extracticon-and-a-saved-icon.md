## `New StdPicture`, an ImageList's `ExtractIcon`, and the file of a saved icon (2026-12-28, #7121, #1081, #992, `/make`, native and p-code, SP6)

**The question.** What a picture made with `New` is and what takes it, what `ListImage.ExtractIcon` gives and leaves behind, and what `SavePicture` writes for an icon.

**The probe.** 153 statements, 29 and 8 more, each in a procedure of its own on a new form with an ImageList from MSCOMCTL.OCX. `icon` is one of 32 by 32 in two colours, `bitmap` one of 16 by 16. Native and p-code gave the same.

### `New StdPicture`

It compiles as `Dim p As New StdPicture`, `Set p = New StdPicture`, `New stdole.StdPicture`, in an array, a Type's field, a `With` and as an argument, and into a variable `As StdPicture`, `Picture`, `IPictureDisp`, `Object` or Variant. `New Picture` and `New IPictureDisp` are "Invalid use of New keyword". `CreateObject("StdPicture")` gives one, too.

**It's a picture with nothing in it, and not what `LoadPicture()` gives:**

| | `New StdPicture` | `LoadPicture()` |
|---|---|---|
| `Type` | **-1**, until it's looked into (below) | 0 |

| | |
|---|---|
| `Handle`, `Width`, `Height` | 0 |
| `hPal` | error -2147467259, "Method '~' of object '~' failed" |
| `TypeName` | `Picture` |
| `p Is Nothing` | False |
| `p = 0`, `p & ""`, `VarType(p)`, `IsNumeric(p)` | True, `0`, 3, True: its default member is the Handle |
| `TypeOf p Is StdPicture`, `IPicture`, `IPictureDisp` | True |
| `p.Type = 1`, `p.Handle = 1` | error 438 |

| What takes it | |
|---|---|
| the `Picture` of a form, a PictureBox, an Image, a CommandButton | taken, and reads `Type` 0 afterwards. With `Set` and without |
| `Icon`, `MouseIcon` | error 380 |
| `ListImages.Add`, a Panel's `Picture`, `PaintPicture` | error 481 |
| `SavePicture` | no error, a file of 0 bytes |

`Dim p As StdPicture` alone is Nothing, and each of its members error 91.

### `ExtractIcon`

| | |
|---|---|
| `Type` | 3, from an icon and from a bitmap |
| `Width`, `Height` | the ImageList's size: 847 with 32 pixels, 635 with 24, 423 with 16 |
| `Handle` | not 0. `h = ListImages(1).ExtractIcon` gives it as well |
| `hPal` | error -2147467259 |
| Two calls | two different icons with two handles |
| Used as `Icon`, `MouseIcon`, `DragIcon`, `Screen.MouseIcon`, `Picture`, a Panel's `Picture`, in `PaintPicture`, in another ImageList | taken, with `Set` and without |
| `ExtractIcon(1)`, late-bound | error 450 |
| `Set l.ExtractIcon = p` | error 438 |
| On a ListImage that was removed | error 35605. An icon taken before stays good after `Clear` |

- **It changes the ListImage. Its `Picture` is the new icon from then on:** a bitmap's `Type` was 1 and is 3. `x Is ListImages(1).Picture` is True for the last icon made and False for an earlier one, and a picture held from before is no longer the ListImage's. Without `ExtractIcon`, `ListImages(1).Picture` is the very picture that was given to `Add`. `Overlay` changes nothing.
- A ListView over the ImageList keeps its picture numbers.
- **The ImageList's `MaskColor` becomes transparent,** with `UseMaskColor` True, also when it's set after `Add`. With False every pixel is drawn. Drawn on a form, the icon keeps colours that aren't among the 16.

### The file `SavePicture` writes for an icon

**Always 16 colours, 4 bits a pixel, with the standard palette,** whatever the icon had. An orange, `&H4080FF`, became the palette's 3, olive.

| | bytes |
|---|---|
| 32 by 32 | 766 |
| 24 by 24 | 606 |
| 16 by 16 | 446 |
| 48 by 48 | 2046 |

**The smaller ones are written wrongly.** The mask of a 16 by 16 icon is 128 bytes further back than the header says, and there are zeros between the pixels and it. In a 24 by 24 one there are 96 bytes too many. A program that reads the file finds no transparent pixels. With 32 by 32 everything is in its place. That's a fault, not a design, and a file with the mask where it belongs is 318 and 510 bytes.

### An ImageList whose pictures aren't square (2026-12-30, #9133)

Lists of 16 by 12, 12 by 16, 32 by 24, 24 by 32, 20 by 10, 10 by 20 and 40 by 8 pixels, one entry each with a different colour in every corner and one orange pixel in the middle. `ExtractIcon`, then `PaintPicture` on a white box, read back pixel by pixel.

**The icon is always square, as wide as the list, and the whole picture is stretched into it from top to bottom.** 16 by 12 gives 16 by 16, 12 by 16 gives 12 by 12, 40 by 8 gives 40 by 40. The colours between two rows are mixed: the corner's two red rows of 16 by 12 become two red ones and a third in dark red. `Width` and `Height` are 423 each for 16 by 12 and 318 for 12 by 16.

- `PaintPicture x, 0, 0`, `Set Picture1.Picture = x` and the file from `SavePicture` all have the stretched picture. The file is square too: 446 bytes for 16 by 12.
- `ListImages(1).Draw` afterwards draws the entry in its own shape, 16 by 12, pixel for pixel.

**With `UseMaskColor = False` a pure white pixel of the icon is drawn as the ground's opposite:** black on white, magenta on green. `&HFEFEFE` stays, and so do the other colours. `Draw` has white there. With `UseMaskColor` True white is white. That's a fault of VB6's, not to be copied.

**An icon file of 32 bits with an alpha channel, 0 or 255 for each pixel, is read well:** 16, 24, 32 and 48 pixels, with and without transparent ones. `LoadPicture`, `PaintPicture`, `Picture`, `Icon`, `MouseIcon` and an ImageList all take it, and every pixel is right. `SavePicture` makes 16 colours of it again.

### A picture's `Handle` and `hPal`, and a picture used as a number (2026-12-31, #9348, `/make`, native and p-code, SP6)

**The question.** Programs ask `If Picture1.Picture.Handle = 0 Then`, or `If Picture1.Picture = 0`, to see whether there's a picture. What does every place give when it's empty, and does the number stay with the picture?

**The probe:** 1,215 statements, each on a new form. 30 places with nothing in them; an icon, a bitmap, a GIF, a JPEG, two cursors, a WMF and an EMF, each through 28 expressions and into 11 properties. Handles aren't the same twice, so the rows compare them and don't print them.

**Empty:** `Handle` 0, `Type` 0, `Width` and `Height` 0, `TypeName` `Picture`, not Nothing. The `Picture` of a PictureBox, Image, form, MDI form, UserControl, CommandButton, OptionButton, CheckBox and SSTab, `DownPicture`, `DisabledPicture`, `TabPicture(0)`, `MaskPicture`, `MouseIcon`, `DragIcon`, `Screen.MouseIcon`, `LoadPicture()`, `LoadPicture("")`, `Clipboard.GetData` after `Clear`.

| Otherwise | |
|---|---|
| a form's and an MDI form's `Icon`, none saved | a `Handle`, `Type` 3, 847 wide |
| `Image` of a PictureBox and a form, nothing drawn | a `Handle`, `Type` 1, `hPal` 0 |
| a ListView's and a Panel's `Picture` | Nothing, so `.Handle` is error 91 |
| `New StdPicture` | `Handle` 0, and `Type` -1 **until it has been looked into**: `Handle`, `Type` or `Width` read once, the picture used as a number, or given to a control (but an SSTab leaves it, see below). Then it's 0. `p.Type & p.Type` is `-10`. `TypeName(p)` and `DoEvents` leave it at -1 |

**With something in it** the `Handle` is a Long, not 0. **It belongs to the picture object:**

- the same at every read, after `Set b = a`, and in every property that takes the picture, with `Set` and without. There `x.Picture Is p` is True as well.
- another one after a second `LoadPicture` of the same file, and `a = b` is False
- `Set Picture1.Picture = Nothing`: the box's is 0, one in a variable stays
- a PictureBox's `Image` keeps it after `Line`, a smaller box, `AutoRedraw` off and on. A new one after a larger box, `Picture =`, `BackColor =`, and `Cls` with `AutoRedraw` on
- What it is, by `GetObjectType`: a bitmap (7), a metafile (9), an enhanced metafile (13); an icon's and a cursor's is one that `CopyIcon` takes. A 24-bit `.bmp` and a JPEG stay at 24 bits, a GIF of two colours at 1, and `Image` has the display's 32.

**As a number a picture is its `Handle`:** `x = p`, `VarType(p)` 3, `CLng`, `CStr`, `CBool`, `&`, `Print`, `Hex$`, `Str$`, `Select Case`, an index. So `If p Then` works, **but `If Not p Then` is taken for a full one too**, as `Not` works on the bits. `IsNumeric(p)` is True, `IsObject(p)` too, `TypeName(CVar(p))` `Picture`, `Len(p)` doesn't compile.

| | bitmap, GIF, JPEG, `Image` | icon, cursor, WMF, EMF, empty |
|---|---|---|
| `hPal` | 0; it takes a value, and `hPal = 1` is kept unchecked | error -2147467259 |

`Handle =`, `Type =`, `Width =`, `Height =` are 438, and so are **`Attributes`, `CurDC` and `KeepOriginalFormat`**, through StdPicture and through Object. Only a variable `As IPicture` has them: `Attributes` 0, 2 for an icon, 3 for a WMF; `KeepOriginalFormat` False; `CurDC` 0 for a bitmap and an error for the others.

### A `New StdPicture` given to things, before and after it has been read (2026-12-31, #9134, #9348, `/make`, native and p-code, SP6)

**The question.** A new picture has `Type` -1 until something reads it, and then 0. Does what a property makes of it change too?

**The probe:** 229 rows, native and p-code alike: 19 properties, `ListImages.Add`, `Panels.Add`, `PaintPicture`, `SavePicture` and a `PropertyBag`, each with a new picture as it comes, one after `t = p.Type`, after `p.Handle`, after `p.Width`, after `TypeName(p)`, with `LoadPicture()`'s, and with a bitmap.

**It does. Read once, by `Type`, `Handle` or `Width`, it's `LoadPicture()`'s,** but for one row. `TypeName(p)` leaves it as it was.

| `Set d = p` | As it comes | Read, or `LoadPicture()` |
|---|---|---|
| `Form.Icon`; `MouseIcon` of a form, a PictureBox, a CommandButton and `Screen`; `DragIcon` of a PictureBox and a TextBox | **error 380,** the old one stays | taken, `Type` 0, `d Is p` |
| a Panel's `Picture` | **error 481,** stays Nothing | taken, `d Is p` |
| `Panels.Add , , "x", , p` | **error 481,** no panel | a panel |
| `Picture` of a PictureBox, Image, form, CheckBox, OptionButton and CommandButton, `DownPicture`, `DisabledPicture` | taken, `d Is p` | the same |
| an SSTab's `Picture` and `TabPicture(0)` | no error; `Type` 0, but not `p` | taken, `d Is p` |
| a ListView's `Picture` | no error, reads Nothing | the same |
| `ListImages.Add`, `PaintPicture` | error 481 | **the same** |
| `SavePicture` | a file of 0 bytes | error 380, no file |

Without `Set`, asked for the picture as it comes, the 19 properties did the same.

**In a `PropertyBag`:** `WriteProperty "p", p` made the same 48 bytes of `Contents` for each empty one, and `ReadProperty("p")` gave a `Picture` with `Type` 0, another object, also from a second bag given those `Contents`. The bitmap, 16 by 16, made 868. **The one difference:** `WriteProperty "p", p, Nothing` wrote nothing for `LoadPicture()`'s, and the 48 bytes for a new one, read or not.

**Which of them use up the -1?** 31 more rows, with `p.Type` as the first thing asked of `p` afterwards:

| `p.Type` after it | |
|---|---|
| 0 | every one of the table that refuses it, and those that take it: `Picture` of a PictureBox, Image, form, CheckBox, OptionButton, CommandButton and ListView, `DownPicture`, `DisabledPicture`, `SavePicture`, `Clipboard.SetData`, `WriteProperty` |
| still -1 | **`Set SSTab1.Picture = p` and `Set SSTab1.TabPicture(0) = p`**; `p Is x`, `x Is p`, `p Is Nothing`, `Set q = p`, `p` given to a Function |

Reading `SSTab1.Picture.Type` afterwards used it up as well, though `SSTab1.Picture Is p` was False.
