### Fixed

- **A `Type` can declare `ADODB.Recordset` and `ADODB.Connection` fields** (#3924).
  Their fields start as Nothing and enforce their declared class on `Set`.
  Creating an ADODB object is still subject to the runtime's library support.
  Assigning to a `ListItems` or `ADODB.Recordset` field without `Set` raises a
  compile error. `Get` rejects a dynamic object-array field before changing its bounds.
