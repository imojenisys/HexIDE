# Row 2485: ConditionalCompilationTests.A_program_runs_as_vb6_exe_ran_it

- **Test:** `HexIDE.Runtime.Tests.ConditionalCompilationTests.A_program_runs_as_vb6_exe_ran_it(name: "4/s-cond-false-string")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ConditionalCompilationTests.cs:574: // Every other probe that vb6.exe built, one row or shape each.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
