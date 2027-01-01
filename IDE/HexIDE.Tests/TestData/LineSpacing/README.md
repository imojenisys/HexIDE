# How VB6 spaces a line

`as-vb6-writes-it.tsv` has 1,427 lines as they were typed and as VB6 SP6's IDE (6.00.9782) wrote them back, measured on 2027-01-01 for
[#8329](https://github.com/hexide-io/HexIDE/issues/8329): a module and a class with these lines were opened, one comment was added, and the file
was saved. 48 lines typed into the code window came out the same way.

Three columns, parted by tabs: kind, as typed, as VB6 writes it. `<tab>` in a line stands for a tab.

- **The kinds that begin with `class`** come from the class, all others from the module. Two lines have two answers, since a module can't hold them.
- **`multi+`** is a line behind a continued one. It means nothing without the `multi` line above it.
- **A line that VB6 can't read** stays as it was typed.
- **VB6 changes more than blanks in some lines:** numbers (`1.50`), `=<`, `?`, a `GoTo` behind `Then`. Without the blanks, and without regard to case, the two columns
  then differ.
