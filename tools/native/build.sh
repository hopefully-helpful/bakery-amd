#!/usr/bin/env bash
# build.sh -- builds tools/native into tools/native/bin/ (gitignored) with llvm-mingw from third_party.
# usage: bash tools/native/build.sh        env PY = Python (default: python, else python3, on PATH)
#   env BAKERY_DIR = Bakery's folder (default unity/Assets/Editor/x64/Bakery); may be absent: the shipped set
#   (nvcuda.dll, zluda-sti/, launch/) builds without it, the two probes that read Bakery's DLLs are skipped.
#   Each probe below is built only when its source is present (the public export ships none of them)
#   bin/fwdtest.dll   forwarder proof (fwdtest.def)
#   bin/nvcuda.dll    ZLUDA nvcuda.dll stand-in: .def generated from v7-preview.21's export table by mkdef.py
#   bin/optix.1.dll   Bakery optix.1.dll stand-in: .def generated from Bakery's optix.1.dll export table (-> optix_o);
#                     only when Bakery is present
#   bin/ptxload.exe   loads one PTX file through a given nvcuda.dll, prints load and per-entry results
#   bin/opprobe.exe   runs PTX constructs OptiX uses (rewritten ones, warp ops, texref via register) on the card vs CPU
#   bin/texprobe.exe  CUDA texture probe (limits, 2D/3D/mipmapped texture objects) via nvcuda.dll by name
#   bin/cudart64_91.dll  Bakery cudart64_91.dll pass-through (-> cudart64_91_o): exe IAT LoadLibrary hook;
#                     only when Bakery is present
#   bin/nvoptix.dll   OptiX 9 call logger: optixQueryFunctionTable, numbered logging stubs
#   bin/zluda-sti/    copy of ZLUDA v7-preview.21: its nvcuda.dll renamed nvcuda_z.dll, bin/nvcuda.dll in its place,
#                     + gpu_check.exe (gpu_check.c: lists the GPUs ZLUDA sees)
#   bin/launch/       tracer_launcher.c under the name of every program in `dropin.py programs` (pass-through for
#                     all but zluda_names; names from dropin.py, not Bakery's folder) + launch.ini (ftrace, denoiserOIDN under zluda-sti, STI_PTX=fix, STI_LOOPNOP=1000000: texgi hang workaround); the drop-in puts it
#                     first on PATH
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); R=$(cd "$here/../.." && pwd)
L=$R/third_party/llvm-mingw-20261202/bin
Z=$R/third_party/vosen-v7-preview.21/zluda/nvcuda.dll
B=${BAKERY_DIR:-$R/unity/Assets/Editor/x64/Bakery}
O=$B/optix.1.dll
PY=${PY:-$(command -v python || command -v python3 || true)}
[ -n "$PY" ] || { echo "build.sh: no Python: set PY or put python on PATH"; exit 2; }
[ -x "$L/clang.exe" ] || { echo "build.sh: $L/clang.exe missing: fetch llvm-mingw per BUILD.md"; exit 2; }
[ -f "$Z" ] || { echo "build.sh: $Z missing: fetch ZLUDA v7-preview.21 per BUILD.md"; exit 2; }
cd "$here"; mkdir -p bin
[ -f fwdtest.c ] && [ -f fwdtest.def ] && "$L/clang" -O2 -Wall -shared -o bin/fwdtest.dll fwdtest.c fwdtest.def
"$L/llvm-readobj" --coff-exports "$Z" > bin/nvcuda_z.exports.txt
"$PY" mkdef.py bin/nvcuda_z.exports.txt nvcuda_standin.c nvcuda_z > bin/nvcuda_standin.def
"$L/clang" -O2 -Wall -shared -o bin/nvcuda.dll nvcuda_standin.c bin/nvcuda_standin.def
for p in ptxload opprobe texprobe; do [ -f $p.c ] && "$L/clang" -O2 -Wall -o bin/$p.exe $p.c; done
rm -rf bin/zluda-sti; cp -r "$(dirname "$Z")" bin/zluda-sti
mv bin/zluda-sti/nvcuda.dll bin/zluda-sti/nvcuda_z.dll; cp bin/nvcuda.dll bin/zluda-sti/nvcuda.dll
"$L/clang" -O2 -Wall -o bin/zluda-sti/gpu_check.exe gpu_check.c   # GPUs ZLUDA sees (drop-in Check GPUs)
rm -rf bin/launch; mkdir -p bin/launch
"$L/clang" -O2 -Wall -municode -o bin/launch/ftrace.exe tracer_launcher.c -lshell32
progs=$("$PY" ../dropin/dropin.py programs | tr -d '\r')
for n in $progs; do [ "$n" = ftrace ] || cp bin/launch/ftrace.exe "bin/launch/$n.exe"; done
win() { cygpath -w "$1" 2>/dev/null || echo "$1"; }
cat > bin/launch/launch.ini <<EOF
# written by tools/native/build.sh; read by tracer_launcher.c (keys in its header)
bakery=$(win "$B")
zluda=$(win "$here/bin/zluda-sti/zluda.exe")
zluda_names=ftrace,denoiserOIDN
env=STI_PTX=fix
env=STI_LOOPNOP=1000000
# Cubemap lights, IES lights and cubemap skies sample their texture; env=STI_CUBE=off switches that off.
# Light meshes and RNM light store their coverage value 1.0 as a constant (2.2); env=STI_RNMALPHA=off switches that off.
env_run=STI_LOG=sti\\sti.log
env_run=ZLUDA_LOG_DIR=zlog
EOF
# bin/cudart64_91.dll pass-through (-> cudart64_91_o, IAT LoadLibrary hook), bin/nvoptix.dll logger
# optix.1.dll stand-in and cudart64_91.dll hook read Bakery's DLLs: only when Bakery is present (and their sources are)
C=$B/cudart64_91.dll
if [ -f "$O" ] && [ -f "$C" ] && [ -f optix_standin.c ] && [ -f cudart_hook.c ]; then
"$L/llvm-readobj" --coff-exports "$O" > bin/optix1.exports.txt
"$PY" mkdef.py bin/optix1.exports.txt optix_standin.c optix_o '"optix.1.dll"' > bin/optix_standin.def
"$L/clang" -O2 -Wall -shared -o bin/optix.1.dll optix_standin.c bin/optix_standin.def
"$L/llvm-readobj" --coff-exports "$C" > bin/cudart91.exports.txt
"$PY" mkdef.py bin/cudart91.exports.txt cudart_hook.c cudart64_91_o '"cudart64_91.dll"' > bin/cudart_hook.def
"$L/clang" -O2 -Wall -shared -o bin/cudart64_91.dll cudart_hook.c bin/cudart_hook.def
else
echo "build.sh: optix.1.dll stand-in and cudart64_91.dll hook skipped (Bakery absent: $B, or their sources absent)"
fi
[ -f nvoptix_logger.c ] && "$L/clang" -O2 -Wall -shared -o bin/nvoptix.dll nvoptix_logger.c
ls -l bin/*.dll bin/launch
