# Row 2327: FixedLengthArrayTests.Matching_array_parameter_shares_elements_and_Redim

- **Test:** `HexIDE.Runtime.Tests.FixedLengthArrayTests.Matching_array_parameter_shares_elements_and_Redim(declaration: "Dim a() As String * 3\nReDim a(1)", redim: False)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: FixedLengthArrayTests.cs: // vb6.exe SP6 native/p-code rows from #179's brief and its review (oracle: fixed-length-strings.md, "Arrays of
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
