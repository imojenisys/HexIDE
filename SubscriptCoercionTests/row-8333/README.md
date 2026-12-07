# Row 8333: SubscriptCoercionTests.UBounds_dimension_is_coerced_as_CInt

- **Test:** `HexIDE.Runtime.Tests.SubscriptCoercionTests.UBounds_dimension_is_coerced_as_CInt(dimension: "\"40000\"", error: 6, value: "")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: SubscriptCoercionTests.cs: /// vb6.exe; the probe is in docs/vb6-fidelity-oracle/subscripts-bounds-and-a-method-called-from-class_initialize.md, "Subscripts, bounds, and a method called f
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
