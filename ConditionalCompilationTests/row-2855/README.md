# Row 2855: ConditionalCompilationTests.Every_condition_selects_the_branch_vb6_exe_selected

- **Test:** `HexIDE.Runtime.Tests.ConditionalCompilationTests.Every_condition_selects_the_branch_vb6_exe_selected`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ConditionalCompilationTests.cs: /// program is a probe vb6.exe built with <c>/make</c>, native and p-code agreeing, with its <c>L</c> printing where the probe's
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Module2.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
- A probe was tried, but it couldn't reproduce the test's setup (fonts, locale, project constants or the like), so the cited measurement stands.
