### Fixed

- **Running MDI forms can tile or cascade their child windows** (#7850). A minimized child keeps its
  place below the others. A child's QueryUnload or Unload can cancel closure of the MDI form, and a
  child's `Show vbModal` displays the child and raises run-time error 404.
