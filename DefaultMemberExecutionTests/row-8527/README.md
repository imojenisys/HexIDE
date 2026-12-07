# Row 8527: DefaultMemberExecutionTests.Small_default_reads_as_a_dimension_or_count

- **Test:** `HexIDE.Runtime.Tests.DefaultMemberExecutionTests.Small_default_reads_as_a_dimension_or_count(expression: "LBound(m, w)", expected: "5")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: DefaultMemberExecutionTests.cs: // subscripts-bounds-and-a-method-called-from-class_initialize.md under docs/vb6-fidelity-oracle/ (#174).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Widget.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
