# Row 6847: ErrorFidelityTests.RaiseHresult_MapsBeforeDescriptionAndHelp

- **Test:** `HexIDE.Runtime.Tests.ErrorFidelityTests.RaiseHresult_MapsBeforeDescriptionAndHelp(input: "&H800AFFFF", number: 65535, help: 1000095)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ErrorFidelityTests.cs:102: // vb6.exe SP6 IDE measurements: https://github.com/hexide-io/HexIDE/issues/4730 (oracle PR #4731).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
