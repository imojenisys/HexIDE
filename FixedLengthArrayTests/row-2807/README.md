# Row 2807: FixedLengthArrayTests.Redim_As_rejects_changed_type

- **Test:** `HexIDE.Runtime.Tests.FixedLengthArrayTests.Redim_As_rejects_changed_type(preserve: "", declared: "String * 4", redim: "String * 6", message: "Can't change data types of array elements")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** refused to build it on 30 November, as native code and as p-code; `vb6.exe.txt` has its message.
- **How RDCore ran it:** this folder through the debug adapter, `launch` with module `Module1` and entry point `HexDumpMain`.
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
