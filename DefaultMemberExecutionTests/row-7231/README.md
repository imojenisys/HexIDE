# Row 7231: DefaultMemberExecutionTests.Measured_value_uses_read_the_member

- **Test:** `HexIDE.Runtime.Tests.DefaultMemberExecutionTests.Measured_value_uses_read_the_member(code: "Debug.Print Len(o)", expected: "2")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 18 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **How RDCore ran it:** this folder through the debug adapter, `launch` with module `Module1` and entry point `HexDumpMain`.
- **Files:** `Module1.bas`, `Widget.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
