# Row 4882: VbLocaleTests.A_time_uses_an_ordinary_space_before_AM_or_PM

- **Test:** `HexIDE.Runtime.Tests.VbLocaleTests.A_time_uses_an_ordinary_space_before_AM_or_PM(space: 0x202f)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: VbLocaleTests.cs: /// thread's culture, which the IDE pins to the invariant one (#777). Expectations marked measured are vb6.exe output
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
- A probe was tried, but it couldn't reproduce the test's setup (fonts, locale, project constants or the like), so the cited measurement stands.
