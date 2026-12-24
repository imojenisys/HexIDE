### Fixed

- **An object that a procedure puts in an argument left out by its caller is released when the procedure ends** (#8198), so its
  `Class_Terminate` runs, as in VB6. After `If Log Is Nothing Then Set Log = New Logger`, it never did.
