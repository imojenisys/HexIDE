r"""Packs a VB6 project's .bas and .cls files into a twinBASIC project, a .twinproj or an exported project folder (#5138).

usage:
  python -I vb6_to_twinproj.py <project.vbp | folder> <out.twinproj | out folder> [options]

  <project.vbp>     takes the files its Module= and Class= lines name, and its Name, Startup and
                    /SUBSYSTEM:CONSOLE link switch.
  <folder>          takes every .bas and .cls file directly in it (with --recurse, in its subfolders too).

  --folder           writes an exported project folder (Settings and Sources\...) instead of a .twinproj.
                     tblaunch takes either.
  --name <name>      the project name (default: the .vbp's Name, else the folder's name).
  --startup <name>   the startup object (default: the .vbp's Startup, else "Sub Main").
  --console          sets Is Console Application (default: on when the .vbp links /SUBSYSTEM:CONSOLE).
  --no-console       clears it.
  --option-explicit  turns the project-wide Option Explicit setting on. It is off by default, as twinBASIC's
                     VB6 importer leaves it; a module's own Option Explicit line still applies.
  --project-id <guid>  the project's id (default: a fresh one).
  --skip <kinds>     leaves out files of these kinds with a warning instead of refusing the project, as a
                     comma-separated list of: forms (.frm, .ctl, .pag, .dsr, .dob), references (Reference= and
                     Object= lines of a .vbp), resources (ResFile32=), condcomp (a non-empty CondComp=, the
                     conditional compilation arguments, which would change what #If blocks compile).
  --recurse          with a folder, also takes .bas and .cls files from its subfolders.

What it writes, and why:
  - Each .bas and .cls file goes into Sources under its own file name, byte for byte, except that a line feed
    with no carriage return before it becomes CR LF. twinBASIC keeps .bas and .cls files in the VB6 format and
    the ANSI code page, Attribute lines included, so nothing is decoded or re-encoded. This is what its VB6
    import does with them (docs.twinbasic.com, IDE > Starting a project > Importing a VB6 project).
  - Forms, UserControls, property pages and designers are refused: twinBASIC's importer converts each into a
    designer file and a .twin class, and that conversion is the compiler's, not something this tool can redo.
  - So are a .vbp's references, resource file and conditional compilation arguments, unless --skip leaves them
    out. Its native-code compile switches (BoundsCheck, OptimizationType and the rest) aren't carried over either:
    each one present is named in a warning, and twinBASIC's own code generation settings apply.
  - Settings are those of the twinBASIC IDE's Standard EXE template (BETA 1044), with the project's name, a
    fresh id, the startup object, Option Explicit off and, when asked, Is Console Application. Code generation
    settings are left at the template's defaults.
  - The container is laid out as twinBASIC's impexp packs a folder: the five standard folders and Settings at
    the root, folders before files, each sorted by UTF-16 code unit, a file's revision 2 and a folder's 0, every flag
    0. For the same files and Settings, the bytes equal those of tblaunch pack <folder>.

Exit codes: 0 written, 1 refused (the reason is on standard error), 2 a usage error.

This file is MIT-licensed, as is the rest of the HexIDE repository. It reads only the files it is given and
writes only the output named.
"""
import argparse
import json
import os
import re
import struct
import sys
import uuid

MAGIC = 0xEA0BA51C
FORMAT_VERSION = 1
STANDARD_FOLDERS = ["ImportedTypeLibraries", "Miscellaneous", "Packages", "Resources", "Sources"]
ROOT_CATEGORIES = {
    "Resources": 2,
    "Sources": 3,
    "Settings": 4,
    "ImportedTypeLibraries": 5,
    "Miscellaneous": 6,
    "Packages": 7,
}
CODE_KINDS = {".bas", ".cls"}
FORM_KINDS = {".frm", ".ctl", ".pag", ".dsr", ".dob"}
# The .vbp's native-code compile switches. twinBASIC has settings of its own for code generation, and this tool
# doesn't map these onto them, so each one present is named on standard error rather than passed over in silence.
COMPILE_SWITCHES = {"compilationtype", "optimizationtype", "favorpentiumpro(tm)", "codeviewdebuginfo", "noaliasing",
                    "boundscheck", "overflowcheck", "flpointcheck", "fdivcheck", "unroundedfp"}
SKIPPABLE = {"forms", "references", "resources", "condcomp"}

# The Standard EXE template's references, as the twinBASIC IDE (BETA 1044) saved them in a new project.
TEMPLATE_REFERENCES = [
    {
        "hasBeenSplit": True,
        "id": "{F50B82D0-DCAB-43FE-9631-11959D4A4728}",
        "isCompilerPackage": True,
        "licence": "MIT",
        "name": "[COMPILER PACKAGE] WinNativeForms Package",
        "path32": "/Packages/WindowsControlsPackage",
        "path64": "/Packages/WindowsControlsPackage",
        "publishedDate": "09-FEB-2022",
        "publishedTime": "15:48:54",
        "publisher": "TWINBASIC-COMPILER",
        "symbolId": "WindowsControlsPackage",
        "versionBuild": 0,
        "versionMajor": 0,
        "versionMinor": 0,
        "versionRevision": 31,
    },
    {
        "id": "{00020430-0000-0000-C000-000000000046}",
        "lcid": 0,
        "name": "OLE Automation",
        "path32": "C:\\Windows\\SysWow64\\stdole2.tlb",
        "path64": "C:\\Windows\\System32\\stdole2.tlb",
        "versionMajor": 2,
        "versionMinor": 0,
    },
    {"id": "{D63CB78D-9F5B-42FE-B94C-A545F2B2BFC3}"},
]


class Refused(Exception):
    pass


def warn(message):
    print(f"warning: {message}", file=sys.stderr)


def to_crlf(data):
    """A line feed with no carriage return before it becomes CR LF; every other byte is kept."""
    return re.sub(rb"(?<!\r)\n", b"\r\n", data)


def ansi_codec():
    """The codec for a .vbp's own text: the machine's ANSI code page on Windows, Windows-1252 elsewhere."""
    try:
        "".encode("mbcs")
        return "mbcs"
    except LookupError:
        return "cp1252"


def read_vbp(path, skip):
    """Returns (name, startup, console, [file paths]) from a .vbp, refusing what this tool cannot carry."""
    with open(path, "rb") as f:
        text = f.read().decode(ansi_codec(), errors="strict")
    base = os.path.dirname(os.path.abspath(path))
    name = startup = None
    console = False
    files = []
    switches = []
    section = ""
    for raw in text.splitlines():
        line = raw.strip()
        if not line:
            continue
        if line.startswith("[") and line.endswith("]"):
            section = line[1:-1]
            continue
        key, sep, value = line.partition("=")
        if not sep:
            continue
        key = key.strip()
        value = value.strip()
        lkey = key.lower()
        if section and lkey != "linkswitches":
            continue
        if lkey == "type" and value.lower() != "exe":
            raise Refused(f"{path}: Type={value}. Only a Standard EXE (Type=Exe) is packed.")
        elif lkey in ("module", "class"):
            # Module=Name; path  (VB6 writes "; " between the name and the path)
            _, _, rel = value.partition(";")
            files.append(os.path.join(base, rel.strip().replace("\\", os.sep)))
        elif lkey in ("form", "usercontrol", "propertypage", "designer", "userdocument"):
            if "forms" not in skip:
                raise Refused(f"{path}: {key}={value} can't be packed: twinBASIC's importer converts it, and this "
                              "tool doesn't. Pass --skip forms to leave it out.")
            warn(f"left out {key}={value}")
        elif lkey in ("reference", "object"):
            if lkey == "reference" and "{00020430-0000-0000-C000-000000000046}" in value.upper():
                continue  # stdole, which the template already references
            if "references" not in skip:
                raise Refused(f"{path}: {key}={value} isn't carried over. Pass --skip references to leave it out.")
            warn(f"left out {key}={value}")
        elif lkey in ("resfile32",):
            if "resources" not in skip:
                raise Refused(f"{path}: {key}={value} isn't carried over. Pass --skip resources to leave it out.")
            warn(f"left out {key}={value}")
        elif lkey == "condcomp":
            if value.strip('"').strip():
                if "condcomp" not in skip:
                    raise Refused(f"{path}: {key}={value} isn't carried over, so #If blocks could compile differently. "
                                  "Pass --skip condcomp to pack without it.")
                warn(f"left out {key}={value}")
        elif lkey in COMPILE_SWITCHES:
            switches.append(f"{key}={value}")
        elif lkey == "name":
            name = value.strip('"')
        elif lkey == "startup":
            startup = value.strip('"')
        elif lkey == "linkswitches":
            # twinBASIC's importer honours the switch only in capitals; this does the same.
            if "/SUBSYSTEM:CONSOLE" in value:
                console = True
    if switches:
        warn("ignored the .vbp's compile switches, so twinBASIC's own code generation settings apply: "
             + ", ".join(switches))
    return name, startup, console, files


def read_folder(path, recurse, skip):
    files = []
    for dirpath, dirnames, filenames in os.walk(path):
        dirnames.sort()
        for fn in sorted(filenames):
            ext = os.path.splitext(fn)[1].lower()
            full = os.path.join(dirpath, fn)
            if ext in CODE_KINDS:
                files.append(full)
            elif ext in FORM_KINDS:
                if "forms" not in skip:
                    raise Refused(f"{full} can't be packed: twinBASIC's importer converts it, and this tool doesn't. "
                                  "Pass --skip forms to leave it out.")
                warn(f"left out {full}")
        if not recurse:
            break
    return files


def settings_text(name, project_id, startup, console, option_explicit):
    s = {
        "configuration.inherits": "Defaults",
        "project.appTitle": name,
        "project.buildPath": "${SourcePath}\\Build\\${ProjectName}_${Architecture}.${FileExtension}",
        "project.buildType": "Standard EXE",
        "project.description": name,
        "project.exportPathIsV2": True,
        "project.id": project_id,
        "project.name": name,
        "project.optionExplicit": option_explicit,
        "project.references": TEMPLATE_REFERENCES,
        "project.settingsVersion": 1,
        "project.startupObject": startup,
        "project.warnings": {"errors": [], "ignored": []},
        "runtime.useUnicodeStandardLibrary": True,
        "project.largeAddressAware": True,
    }
    if console:
        s["project.isConsoleApplication"] = True
    return json.dumps(s, indent="\t", ensure_ascii=False).replace("\r\n", "\n") + "\n"


def utf16_key(name):
    units = name.encode("utf-16-le")
    return struct.unpack(f"<{len(units) // 2}H", units)


def write_entry(out, name, children=None, content=None, category=0, kind=None):
    encoded = name.encode("utf-8")
    out += struct.pack("<hI", kind, len(encoded)) + encoded
    # impexp gives a new file revision 2 and a folder 0; this matches it, so the bytes equal tblaunch pack's.
    out += struct.pack("<QIB", 2 if content is not None else 0, 0, category)
    if content is not None:
        out += struct.pack("<I", len(content)) + content + struct.pack("<I", 0)
    else:
        out += struct.pack("<I", len(children))
        for child in children:
            child(out)


def container_bytes(project_name, settings, sources):
    """sources: [(entry name, bytes)]. Folders before files, each sorted by UTF-16 code unit, as impexp packs."""
    out = bytearray(struct.pack("<I", MAGIC))

    def folder(name, kids, category):
        return lambda o: write_entry(o, name, children=kids, category=category, kind=2)

    def file(name, data, category):
        return lambda o: write_entry(o, name, content=data, category=category, kind=1)

    source_kids = [file(n, d, 0) for n, d in sorted(sources, key=lambda s: utf16_key(s[0]))]
    root_kids = []
    for f in sorted(STANDARD_FOLDERS, key=utf16_key):
        root_kids.append(folder(f, source_kids if f == "Sources" else [], ROOT_CATEGORIES[f]))
    root_kids.append(file("Settings", settings, ROOT_CATEGORIES["Settings"]))
    write_entry(out, project_name, children=root_kids, category=0, kind=FORMAT_VERSION)
    return bytes(out)


def main(argv):
    p = argparse.ArgumentParser(prog="vb6_to_twinproj.py", add_help=True,
                                description="Packs a VB6 project's .bas and .cls files into a twinBASIC project.")
    p.add_argument("source")
    p.add_argument("out")
    p.add_argument("--folder", action="store_true")
    p.add_argument("--name")
    p.add_argument("--startup")
    g = p.add_mutually_exclusive_group()
    g.add_argument("--console", dest="console", action="store_true", default=None)
    g.add_argument("--no-console", dest="console", action="store_false")
    p.add_argument("--option-explicit", action="store_true")
    p.add_argument("--project-id")
    p.add_argument("--skip", default="")
    p.add_argument("--recurse", action="store_true")
    a = p.parse_args(argv)

    skip = {s.strip() for s in a.skip.split(",") if s.strip()}
    unknown = skip - SKIPPABLE
    if unknown:
        p.error(f"--skip takes forms, references, resources and condcomp, not {', '.join(sorted(unknown))}")
    if a.project_id and not re.fullmatch(r"\{[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}\}", a.project_id):
        p.error("--project-id takes a GUID in braces, such as {01234567-89AB-CDEF-0123-456789ABCDEF}")

    try:
        if os.path.isdir(a.source):
            name, startup, console = os.path.basename(os.path.normpath(os.path.abspath(a.source))), None, False
            files = read_folder(a.source, a.recurse, skip)
        elif a.source.lower().endswith(".vbp"):
            name, startup, console, files = read_vbp(a.source, skip)
            name = name or os.path.splitext(os.path.basename(a.source))[0]
        else:
            raise Refused(f"{a.source} is neither a .vbp nor a folder")
        name = a.name or name
        startup = a.startup or startup or "Sub Main"
        console = a.console if a.console is not None else console
        if not files:
            raise Refused(f"{a.source} has no .bas or .cls file to pack")

        sources, seen = [], {}
        for path in files:
            entry = os.path.basename(path)
            if os.path.splitext(entry)[1].lower() not in CODE_KINDS:
                raise Refused(f"{path} is not a .bas or .cls file")
            key = entry.upper()
            if key in seen:
                raise Refused(f"{path} and {seen[key]} would both be Sources/{entry}")
            seen[key] = path
            with open(path, "rb") as f:
                sources.append((entry, to_crlf(f.read())))

        project_id = (a.project_id or "{" + str(uuid.uuid4()).upper() + "}").upper()
        settings = settings_text(name, project_id, startup, console, a.option_explicit).encode("utf-8")

        if a.folder:
            if os.path.exists(a.out) and os.listdir(a.out):
                raise Refused(f"{a.out} exists and isn't empty")
            os.makedirs(os.path.join(a.out, "Sources"), exist_ok=True)
            for f in STANDARD_FOLDERS:
                os.makedirs(os.path.join(a.out, f), exist_ok=True)
            with open(os.path.join(a.out, "Settings"), "wb") as f:
                f.write(settings)
            for entry, data in sources:
                with open(os.path.join(a.out, "Sources", entry), "wb") as f:
                    f.write(data)
        else:
            data = container_bytes(name, settings, sources)
            tmp = a.out + ".tmp"
            with open(tmp, "wb") as f:
                f.write(data)
            os.replace(tmp, a.out)
    except Refused as e:
        print(f"refused: {e}", file=sys.stderr)
        return 1
    except (OSError, UnicodeDecodeError) as e:
        print(f"refused: {e}", file=sys.stderr)
        return 1

    print(f"packed {len(sources)} file(s) into {a.out} as project {name!r}: startup {startup!r}, "
          f"console {'on' if console else 'off'}, id {project_id}")
    for entry, _ in sorted(sources, key=lambda s: utf16_key(s[0])):
        print(f"  Sources/{entry}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
