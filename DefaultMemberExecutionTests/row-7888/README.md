# Row 7888: DefaultMemberExecutionTests.An_As_Object_default_compares_with_a_String_as_a_Variant_does

- **Test:** `HexIDE.Runtime.Tests.DefaultMemberExecutionTests.An_As_Object_default_compares_with_a_String_as_a_Variant_does(type: "Long", expression: "ob > \"5\"", expected: False)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Widget.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
