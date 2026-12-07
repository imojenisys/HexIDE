# Row 7941: DefaultMemberExecutionTests.An_As_Object_default_compares_with_a_String_as_a_Variant_does

- **Test:** `HexIDE.Runtime.Tests.DefaultMemberExecutionTests.An_As_Object_default_compares_with_a_String_as_a_Variant_does(type: "Long", expression: "ob = \"42.0\"", expected: False)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: DefaultMemberExecutionTests.cs:107: // vb6.exe SP6, native and p-code agreeing, for #174's review (2026-11-16): the As Object rows had been extrapolated
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Widget.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
