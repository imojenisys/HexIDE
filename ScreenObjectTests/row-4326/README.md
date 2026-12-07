# Row 4326: ScreenObjectTests.A_Fonts_index_is_converted_as_an_Integer

- **Test:** `HexIDE.Runtime.Tests.ScreenObjectTests.A_Fonts_index_is_converted_as_an_Integer(index: "2.5", expected: "0 Courier New")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ScreenObjectTests.cs: /// The global <c>Screen</c> object (#2431). Every expectation was measured on vb6.exe, native and p-code agreeing, on a 1024 by
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
- A probe was tried, but it couldn't reproduce the test's setup (fonts, locale, project constants or the like), so the cited measurement stands.
