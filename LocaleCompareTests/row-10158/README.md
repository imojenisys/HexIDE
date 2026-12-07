# Row 10158: LocaleCompareTests.InStr_matches_the_measured_locale_columns

- **Test:** `HexIDE.Runtime.Tests.LocaleCompareTests.InStr_matches_the_measured_locale_columns(expression: "InStr(1, \"Straße\", \"ss\", 1024)", expected: 0)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: LocaleCompareTests.cs: // vb6.exe SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/4151,
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
