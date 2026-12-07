# Row 4303: CVarTests.What_VB6_refuses_to_compile_is_refused

- **Test:** `HexIDE.Runtime.Tests.CVarTests.What_VB6_refuses_to_compile_is_refused(program: "Sub S()\n    Debug.Print CVar(Expression:=5)\nEnd "···, message: "*Syntax error*")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
