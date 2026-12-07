# Row 10243: PropertyBagTests.A_font_read_back_is_written_again_as_loaded_until_it_is_read

- **Test:** `HexIDE.Runtime.Tests.PropertyBagTests.A_font_read_back_is_written_again_as_loaded_until_it_is_read(setup: "f.Size = 10", readBack: "v = g.Name", rewritten: "010000009001DC7C01000D4D532053616E73205365726966")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: PropertyBagTests.cs:382: // vb6.exe SP6, native and p-code agreeing, 2026-11-20 (#4741's review, R02-R06): a font read back from a bag
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
