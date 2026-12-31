### Fixed

- **Running MDI forms can tile or cascade their child windows** (#7850). Several minimized children lie side by side at the bottom. A child's
  QueryUnload or Unload can cancel closure of the MDI form, and `Show vbModal` on a child raises run-time error 404.
- **`TypeOf f Is MDIForm` is True for the MDI form** (#7850), so the usual loop that closes all children no longer closes the MDI form with them.
