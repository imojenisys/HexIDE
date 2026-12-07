# Row 5028: ErrorLocationTests.A_load_time_compile_error_carries_its_module_and_preprocessed_file_line

- **Test:** `HexIDE.Runtime.Tests.ErrorLocationTests.A_load_time_compile_error_carries_its_module_and_preprocessed_file_line(statement: "x = `")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** ran on 18 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Broken.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
