# Row 2328: UdtFieldArgumentTests.Record_copy_shares_created_As_New_instances_only

- **Test:** `HexIDE.Runtime.Tests.UdtFieldArgumentTests.Record_copy_shares_created_As_New_instances_only(created: False, dynamic: True)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: UdtFieldArgumentTests.cs: // vb6.exe SP6 native and p-code: hexide-io/HexIDE#4925, cases 5–7.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
