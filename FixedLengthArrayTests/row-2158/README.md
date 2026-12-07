# Row 2158: FixedLengthArrayTests.Measured_compile_errors

- **Test:** `HexIDE.Runtime.Tests.FixedLengthArrayTests.Measured_compile_errors(declarations: "", source: "Dim e(1) As String * 3", statement: "P e\nSub P(ByVal x As Variant)\nEnd Sub", message: "Can't assign or coerce array of fixed-length strin"···)`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** refused to build it on 30 November, as native code and as p-code; `vb6.exe.txt` has its message.
- **How RDCore ran it:** this folder through the debug adapter, `launch` with module `Module1` and entry point `HexDumpMain`.
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
