# Row 9327: DebugPrintListTests.A_date_prints_as_it_reads_then_a_space

- **Test:** `HexIDE.Runtime.Tests.DebugPrintListTests.A_date_prints_as_it_reads_then_a_space`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: DebugPrintListTests.cs: /// compiled probe, native and p-code (the oracle's "Sequential files", under "Debug.Print is the same Print").
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
- A probe was tried, but it couldn't reproduce the test's setup (fonts, locale, project constants or the like), so the cited measurement stands.
