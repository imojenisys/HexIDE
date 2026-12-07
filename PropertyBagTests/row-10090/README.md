# Row 10090: PropertyBagTests.Every_supported_full_dump_entry_matches

- **Test:** `HexIDE.Runtime.Tests.PropertyBagTests.Every_supported_full_dump_entry_matches(name: "dt", expression: "#1/2/2003 4:05:06 AM#", entryHex: "0700020074800C00000000006400740026BF5872E55EE240")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: PropertyBagTests.cs: // vb6.exe SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/4680 (oracle PR #4686).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
