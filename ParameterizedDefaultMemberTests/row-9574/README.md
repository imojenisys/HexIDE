# Row 9574: ParameterizedDefaultMemberTests.Default_result_Let_values_and_failed_targets

- **Test:** `HexIDE.Runtime.Tests.ParameterizedDefaultMemberTests.Default_result_Let_values_and_failed_targets(kind: "CoZ", binding: "CoZ", expected: "Item 1|Empty |err 91")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `CoZ.cls`, `Thing.cls`, `ThingG.cls`, `ThingN.cls`, `ThingA.cls`, `ThingF.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
