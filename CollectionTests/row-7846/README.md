# Row 7846: CollectionTests.Width_and_kana_equivalent_keys_find_the_item

- **Test:** `HexIDE.Runtime.Tests.CollectionTests.Width_and_kana_equivalent_keys_find_the_item(key: "Ａ", lookup: "a")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: CollectionTests.cs:55: // #5253's key cases use the text equality measured in oracle PR #5252.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
