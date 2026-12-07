# Row 21: CollectionEnumeratorTests.Enumerator_let_follows_p_code

- **Test:** `HexIDE.Runtime.Tests.CollectionEnumeratorTests.Enumerator_let_follows_p_code`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November. Native code and p-code differ: `vb6.exe-native.txt` and `vb6.exe-pcode.txt`. HexIDE follows p-code.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
