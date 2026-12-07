# Row 9619: ParameterizedDefaultMemberTests.Default_result_Let_values_and_failed_targets

- **Test:** `HexIDE.Runtime.Tests.ParameterizedDefaultMemberTests.Default_result_Let_values_and_failed_targets(kind: "CoNd", binding: "Variant", expected: "Item 1|Empty |err 438")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ParameterizedDefaultMemberTests.cs: // vb6.exe SP6, native and p-code: #4606's supervisor comment (2026-11-18), and
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `CoNd.cls`, `Thing.cls`, `ThingG.cls`, `ThingN.cls`, `ThingA.cls`, `ThingF.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
