# vb6_to_twinproj

Packs a VB6 project's `.bas` and `.cls` files into a twinBASIC project, so twinBASIC can build VB6 code that was
never opened in its IDE (#5138). twinBASIC BETA 1044 builds from a `.twinproj` or an exported project folder, not from
loose VB6 files. It is a developer tool: nothing here ships, and CI never runs it. Python 3, standard library only.

```text
python -I vb6_to_twinproj.py <project.vbp | folder> <out.twinproj | out folder> [options]
```

| Option | What it does |
|---|---|
| *(none)* | Writes a `.twinproj`. |
| `--folder` | Writes an exported project folder (`Settings`, `Sources\...`) instead. tblaunch takes either. |
| `--name <name>` | The project name. Default: the `.vbp`'s `Name`, else the folder's name. |
| `--startup <name>` | The startup object. Default: the `.vbp`'s `Startup`, else `Sub Main`. |
| `--console`, `--no-console` | Sets or clears Is Console Application. Default: on when the `.vbp` links `/SUBSYSTEM:CONSOLE`. |
| `--option-explicit` | Turns the project-wide Option Explicit setting on. It's off by default, as twinBASIC's VB6 importer leaves it. A module's own `Option Explicit` line still applies. |
| `--project-id <guid>` | The project's id. Default: a fresh one. |
| `--skip forms,references,resources,condcomp` | Leaves those out with a warning, instead of refusing the project. `condcomp` is a non-empty `CondComp=`, which would change what `#If` blocks compile. |
| `--recurse` | With a folder, also takes `.bas` and `.cls` files from its subfolders. |

Exit codes: 0 written, 1 refused (the reason is on standard error), 2 a usage error.

## What it writes

- **Each `.bas` and `.cls` file goes into `Sources` byte for byte.** The one change: a line feed with no carriage
  return before it becomes CR LF.
  - twinBASIC keeps these files in the VB6 format and the ANSI code page, `Attribute` lines included. Its VB6 import
    copies them unchanged (docs.twinbasic.com, *Importing a VB6 project*).
  - So nothing is decoded or re-encoded.
- **Forms, UserControls, property pages and designers are refused.** twinBASIC's importer turns each into a designer
  file and a `.twin` class, and that conversion is the compiler's. `Reference=`, `Object=` and `ResFile32=` lines
  are refused too, except a reference to stdole, which the settings already carry. So is a non-empty `CondComp=`.
- **A `.vbp`'s native-code compile switches aren't carried over** (`BoundsCheck`, `OptimizationType` and the rest). Each one present is named in a warning, and twinBASIC's own code generation settings apply.
- **Settings** are the twinBASIC IDE's Standard EXE template (BETA 1044), with these changes:
  - the project's name and a fresh id;
  - the startup object;
  - Option Explicit off;
  - Is Console Application, when asked.

  Code generation settings stay at the template's defaults.
- **The container's layout is impexp's,** which is how `tblaunch pack` packs a folder:
  - the five standard folders and `Settings` at the root;
  - folders before files, each sorted by UTF-16 code unit;
  - a file's revision 2 and a folder's 0.

  For the same files and settings, the output is byte for byte `tblaunch pack <folder>`'s (checked 2026-12-06).

## Building the result

Measured on 2026-12-06 in the twinBASIC-Win11 VM, BETA 1044, with `sample/`. Its module and its class both feed
one line of output, and that line includes `café` in Windows-1252.

**The IDE builds the packed project under Community.**
- `twinBASIC.exe --buildAndExit32 Sample.twinproj` wrote `Build\Sample_win32.exe` in 7 s.
- Run with a file name, the EXE wrote `total=42 word=café type=Counter`, with `é` as the single byte `E9`.

**tblaunch 9.0, as released, never finishes compiling a project made only of `.bas` and `.cls` files.**
- It counts a compile as done once the compiler has published every source, and it counts only names ending
  `.twin`.
- With no `.twin` file there's nothing to wait for. The compile ends with exit 3: `no finished compile within ...
  ms (latest compilationStarted "00000001", 0 source file(s))`.
- **The compiler did load the files.** tblaunch's own `--trace` shows it publishing diagnostics for
  `Sources/Main.bas` and `Sources/Counter.cls` about 2 s in.
- **Patched to count `.bas` and `.cls` as well:**
  - `tblaunch compile` exits 0 and lists both files as sources, for the `.twinproj` and the folder alike.
  - A copy with a broken line in `Counter.cls` exits 1, with both errors at `Counter.cls [19,24]`.
- tblaunch's source isn't published yet, so the patch is being offered to its author rather than kept in this tree.

**Under Community, tblaunch's `build` and `run` are refused:** `[BUILD] licence restriction - unable to compile
autonomously with this licence`. They need a licence key in the registry.
- **With a Professional key in the registry, the patched tblaunch builds the sample.** `tblaunch build` (win32) took
  3.7 s, and `--llvm` 4.8 s. Each EXE wrote `total=42 word=café type=Counter`, with `é` as `E9`. Measured on
  2026-12-06 in the same VM, after the key was entered.

**A module named after the startup procedure isn't found.**
- With the module named `Main` and its `Sub Main` as the startup object, the build failed with
  `[COMPILER] subroutine Main() not found`.
- Renamed to `Program`, it built.
- What VB6 itself does with that name wasn't checked.

## The compiler is off-limits

This tool writes files and nothing else. Testing only started the twinBASIC IDE, or tblaunch, and read what came
back: the files saved, the build's output, the EXE's output and tblaunch's trace of the messages. Nothing reads,
hooks or instruments the compiler.
