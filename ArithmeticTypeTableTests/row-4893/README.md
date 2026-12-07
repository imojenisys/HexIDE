# Row 4893: ArithmeticTypeTableTests.All49PairsAcross7Operators

- **Test:** `HexIDE.Runtime.Tests.ArithmeticTypeTableTests.All49PairsAcross7Operators(op: "/", l: 6, r: 4, expected: "Decimal")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ArithmeticTypeTableTests.cs: // Oracle: "Numeric type pairs — five arithmetic tables" (2026-09-03), #230.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
