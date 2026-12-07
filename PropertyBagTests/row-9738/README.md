# Row 9738: PropertyBagTests.Font_Contents_and_read_back_match_measured_rows

- **Test:** `HexIDE.Runtime.Tests.PropertyBagTests.Font_Contents_and_read_back_match_measured_rows(setup: "f.Name = \"Courier New\": f.Size = 10: v = f.Name", stream: "010000009001DC7C01000B436F7572696572204E6577", name: "Courier New", size: 9.75, weight: 400, charset: 0, flags: 0)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: PropertyBagTests.cs: // vb6.exe SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/4680 (oracle PR #4686).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
