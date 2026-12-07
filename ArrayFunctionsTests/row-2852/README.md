# Row 2852: ArrayFunctionsTests.Join_reads_a_Null_delimiter_only_when_the_array_has_an_element

- **Test:** `HexIDE.Runtime.Tests.ArrayFunctionsTests.Join_reads_a_Null_delimiter_only_when_the_array_has_an_element(declaration: "Dim d\nd = Split(\"\")", error: 0)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ArrayFunctionsTests.cs: /// expected value pinned against vb6.exe: Split's default delimiter is a space, Split("") and an empty Filter
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
