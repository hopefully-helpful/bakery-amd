"""mkdef.py -- write a .def that forwards every export of a DLL to <target>, except the ones a C source implements.

usage: PY mkdef.py <llvm-readobj --coff-exports output> <source.c> <target module name> [library name] > out.def
Own exports: functions defined in the source as `STI_API <type> <name>(` (any return type, e.g. `const char *`)
or `STI_THUNK(<name>)` (one per line). Exits 1 if a `STI_API` line does not parse to a name (counts differ).
Ordinals are kept. Library name defaults to nvcuda.
Exits 1 if an own export is not in the DLL's export table (the stand-in would export a name the original lacks).
"""
import re
import sys

exports_txt, src, target = sys.argv[1:4]
library = sys.argv[4] if len(sys.argv) > 4 else "nvcuda"
exports = re.findall(r"Ordinal: (\d+)\s+Name: (\S+)", open(exports_txt, encoding="utf-8").read())
text = open(src, encoding="utf-8").read()
api = re.findall(r"^STI_API\s+[^(\n]*?\b(\w+)\s*\(", text, re.M)
n_api = len(re.findall(r"^STI_API\b", text, re.M))
if len(api) != n_api:
    sys.exit(f"mkdef: {n_api} STI_API lines but {len(api)} parsed names in {src}")
own = set(api) | set(re.findall(r"^STI_THUNK\((\w+)\)", text, re.M))
missing = own - {n for _, n in exports}
if missing:
    sys.exit(f"mkdef: not exported by the original: {sorted(missing)}")
print(f"LIBRARY {library}\nEXPORTS")
for ordinal, name in exports:
    print(f"{name} @{ordinal}" if name in own else f"{name}={target}.{name} @{ordinal}")
print(f"; {len(exports)} exports, {len(own)} own: {' '.join(sorted(own))}", file=sys.stderr)
