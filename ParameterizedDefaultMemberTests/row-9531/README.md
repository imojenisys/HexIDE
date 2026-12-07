# Row 9531: ParameterizedDefaultMemberTests.Invalid_object_defaults_fail_before_calling_Item

- **Test:** `HexIDE.Runtime.Tests.ParameterizedDefaultMemberTests.Invalid_object_defaults_fail_before_calling_Item(kind: "CoG", statement: "c(1) = 5", message: "Invalid use of property")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `CoG.cls`, `Thing.cls`, `ThingG.cls`, `ThingN.cls`, `ThingA.cls`, `ThingF.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
