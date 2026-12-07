# Row 5691: ArrayFunctionsTests.Filter_of_an_array_with_no_element_gives_an_unallocated_String_array

- **Test:** `HexIDE.Runtime.Tests.ArrayFunctionsTests.Filter_of_an_array_with_no_element_gives_an_unallocated_String_array(declaration: "Dim d", call: "Filter(Array(), \"a\", True, 2)")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ArrayFunctionsTests.cs: /// expected value pinned against vb6.exe: Split's default delimiter is a space, Split("") and an empty Filter
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
