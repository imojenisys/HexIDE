# Row 827: ConditionalCompilationTests.A_program_vb6_exe_refused_is_refused

- **Test:** `HexIDE.Runtime.Tests.ConditionalCompilationTests.A_program_vb6_exe_refused_is_refused(name: "4/s-divzero-elseif-after-taken")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ConditionalCompilationTests.cs:589: // Every probe vb6.exe refused to build, refused here as the module loads. A null message is a line that is not a
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
