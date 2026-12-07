# Row 1303: LetIntoObjectTests.Measured_Let_into_a_class_default

- **Test:** `HexIDE.Runtime.Tests.LetIntoObjectTests.Measured_Let_into_a_class_default(code: "Private Function GetD() As Dc\nSet GetD = New Dc\n"···, expected: "Let 21\nDc")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: LetIntoObjectTests.cs: /// transcript is what <c>vb6.exe</c> logged for the same program under en-GB, native and p-code agreeing (the oracle's
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Dc.cls`, `Dg.cls`, `Df.cls`, `Dfn.cls`, `Dl.cls`, `Dt.cls`, `Holder.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
