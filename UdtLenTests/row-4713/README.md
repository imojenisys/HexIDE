# Row 4713: UdtLenTests.Type_length_sums_fields_without_padding

- **Test:** `HexIDE.Runtime.Tests.UdtLenTests.Type_length_sums_fields_without_padding(fields: "i As Integer\nf As String * 3\ns As String", assign: "", expected: 9)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: UdtLenTests.cs: // VB6 SP6 native and p-code measurements (#4924): docs/vb6-fidelity-oracle/what-len-counts-in-a-user-defined-type.md.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
