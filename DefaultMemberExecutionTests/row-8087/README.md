# Row 8087: DefaultMemberExecutionTests.Mixed_String_default_comparisons_follow_the_members_type

- **Test:** `HexIDE.Runtime.Tests.DefaultMemberExecutionTests.Mixed_String_default_comparisons_follow_the_members_type(type: "Variant", expression: "w = \"abc\"", expected: False, error: 0)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: DefaultMemberExecutionTests.cs: // subscripts-bounds-and-a-method-called-from-class_initialize.md under docs/vb6-fidelity-oracle/ (#174).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Widget.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
