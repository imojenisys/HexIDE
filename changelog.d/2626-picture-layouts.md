### Fixed

- **`LoadResPicture` reads more pictures from a project's resource file** (#2626). It handles the measured indexed,
  bitfield and RLE bitmap layouts and colour and PNG images in icon and cursor groups. Groups choose the closest
  image to 32 pixels, using the entry's bit depth to break ties, and return a 32×32 picture. Empty groups and
  missing images raise error 326 with the requested resource identifier.
