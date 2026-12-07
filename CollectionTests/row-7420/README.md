# Row 7420: CollectionTests.What_VB6_refuses_to_compile_is_refused

- **Test:** `HexIDE.Runtime.Tests.CollectionTests.What_VB6_refuses_to_compile_is_refused(statement: "For Each sv In c: Next", message: "*For Each control variable must be Variant or Obje"···)`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: CollectionTests.cs: /// <c>vb6.exe</c> logged for the same program under en-GB, native and p-code agreeing (the oracle's "Collection"). The
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
