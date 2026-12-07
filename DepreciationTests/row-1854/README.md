# Row 1854: DepreciationTests.Ddb_approved_model_returns_Double_bits

- **Test:** `HexIDE.Runtime.Tests.DepreciationTests.Ddb_approved_model_returns_Double_bits(expression: "DDB(2400, 300, 10, 10)", bits: "40361F5F40D83791")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
