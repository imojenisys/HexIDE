# Row 10443: OptionCompareTextTests.Option_Compare_Text_compares_with_the_operators_and_Select_Case_in_its_own_module

- **Test:** `HexIDE.Runtime.Tests.OptionCompareTextTests.Option_Compare_Text_compares_with_the_operators_and_Select_Case_in_its_own_module`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Module2.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
- vb6.exe's build renamed this program's `Sub Main`, since the probe harness has its own.
