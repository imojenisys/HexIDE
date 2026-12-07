# Row 3794: LoadResourceTests.LoadPictureSharesTypedProperties

- **Test:** `HexIDE.Runtime.Tests.LoadResourceTests.LoadPictureSharesTypedProperties(imageCount: 1, extent: 423)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: LoadResourceTests.cs:249: // Measured shapes: docs/vb6-fidelity-oracle/an-icon-pictures-size-and-the-image-it-draws.md (#3969).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
- A probe was tried, but it couldn't reproduce the test's setup (fonts, locale, project constants or the like), so the cited measurement stands.
- The test wrote a file at run time and passed its path in. We've shortened that path to `C:\Temp\...`; the file itself isn't included.
