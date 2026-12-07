# Row 2279: FixedLengthArrayTests.Matching_array_parameter_shares_elements_and_Redim

- **Test:** `HexIDE.Runtime.Tests.FixedLengthArrayTests.Matching_array_parameter_shares_elements_and_Redim(declaration: "Dim a(1) As String * 3", redim: False)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
