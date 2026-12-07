# Row 10255: PropertyBagTests.Measured_error_descriptions

- **Test:** `HexIDE.Runtime.Tests.PropertyBagTests.Measured_error_descriptions(statement: "p.WriteProperty \"coll\", c", description: "Illegal parameter.  Can't write object because it "···)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: PropertyBagTests.cs:55: // vb6.exe SP6, native and p-code, #4680 (oracle PR #4686): the descriptions, two spaces after "parameter." included.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
