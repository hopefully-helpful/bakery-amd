"""dropin.py -- Bakery AMD drop-in: build the package, install it into / uninstall it from a Unity project.

usage:
  PY tools/dropin/dropin.py build                      (after: bash tools/native/build.sh)
  PY tools/dropin/dropin.py package                    (build, then package/BakeryAMD-package/ + package/BakeryAMD-package.zip)
  PY tools/dropin/dropin.py install <unity project>    (our tests only; users unzip the package into the project folder)
  PY tools/dropin/dropin.py uninstall <unity project>
  PY tools/dropin/dropin.py programs                   (prints PROGRAMS, one per line; build.sh names its launchers from it)

Stage (STAGE): tools/native/bin/dropin/ (gitignored), laid out as in a Unity project folder:
  BakeryAMD/launch/               the 15 launcher copies from tools/native/bin/launch (tracer_launcher.c; names in PROGRAMS)
                                  + launch.ini = TEMPLATE (no bakery=/zluda=: BakeryAmdRoute.cs writes them at each bake)
  BakeryAMD/zluda/                tools/native/bin/zluda-sti, the files in ZLUDA_FILES
  Assets/BakeryAMD/Editor/BakeryAmdRoute.cs   from tools/dropin/BakeryAmdRoute.cs (routes Bakery's bare-name starts)
build: makes the stage.
package: build, then <repo>/package/BakeryAMD-package/ (gitignored, wiped first) = the stage + BakeryAMD/README.md
  (tools/dropin/README.md), BakeryAMD/licences/ (tools/dropin/licences), BakeryAMD/.gitignore (`logs/`, so a project
  under git does not track the bake logs), BakeryAMD/MANIFEST.txt (versions, source
  commit, sha256 per file, paths relative to the project folder); then <repo>/package/BakeryAMD-package.zip with
  BakeryAMD/... and Assets/... at the zip root (the user unzips it into the project folder). Fails if any package file
  holds this repo's path or %USERPROFILE% (same scan as install) or any __pycache__/.pyc/.log.
install (our tests): refuses unless <p>/Assets/Editor/x64/Bakery/ftrace.exe exists and <p>/BakeryAMD,
  <p>/Assets/BakeryAMD are absent. Copies the stage's BakeryAMD/ and Assets/BakeryAMD/ into <p> (the files an unzip
  gives) + <p>/BakeryAMD/INSTALLED_BY_BAKERY_AMD.txt (the marker uninstall looks for). Then scans the installed files
  (bytes, UTF-8 and UTF-16LE, any case, both slash forms) for this repo's path, occurrences of <p>'s own path removed
  first; fails if any remain. On any failure after the checks it deletes what it created (<p>/BakeryAMD,
  <p>/Assets/BakeryAMD) and exits 1.
uninstall: deletes <p>/BakeryAMD/ (with its marker INSTALLED_BY_BAKERY_AMD.txt), <p>/Assets/BakeryAMD/,
  <p>/Assets/BakeryAMD.meta and nothing else; prints each. Refuses (deletes nothing) if <p>/BakeryAMD has no marker, if
  <p>/BakeryAMD is absent and <p>/Assets/BakeryAMD holds more than Editor/BakeryAmdRoute.cs and .meta files, or if this
  script runs from inside <p>/BakeryAMD or <p>/Assets/BakeryAMD.
Bakery's own folder is only checked for ftrace.exe, never written.
Exit: 0 ok; 1 refused, failed (one line) or scan found the repo path; 2 build input missing (names the command that
rebuilds it).
"""
import hashlib
import os
import shutil
import subprocess
import sys
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
BIN = os.path.join(REPO, "tools", "native", "bin")
STAGE = os.path.join(BIN, "dropin")
SCRIPT_REL = os.path.join("Assets", "BakeryAMD", "Editor", "BakeryAmdRoute.cs")
SCRIPT_SRC = os.path.join(REPO, "tools", "dropin", "BakeryAmdRoute.cs")
PKG = os.path.join(REPO, "package", "BakeryAMD-package")
MARKER = "INSTALLED_BY_BAKERY_AMD.txt"
PROGRAMS = ["denoiser", "denoiserOIDN", "denoiserOIDN2", "denoiser72", "denoiserLegacy", "ftrace", "ftraceRTX",
            "ftraceRTX9", "seamfixer", "combineMasks", "combineSH", "ies2tex", "rgba2tga", "halffloat2hdr", "ftServer"]
TEMPLATE = """# Bakery AMD drop-in launch.ini; read by tracer_launcher.c (keys in its header).
# Template from tools/dropin/dropin.py; the editor script (BakeryAmdRoute.cs) writes bakery= and zluda= at each bake.
zluda_names=ftrace,denoiserOIDN
env=STI_PTX=fix
env=STI_LOOPNOP=1000000
# Cubemap lights, IES lights and cubemap skies sample their texture; env=STI_CUBE=off switches that off.
# Light meshes and RNM light store their coverage value 1.0 as a constant (2.2); env=STI_RNMALPHA=off switches that off.
# GPU choice: add env=HIP_VISIBLE_DEVICES=<n> (n from Tools > Bakery AMD > Check GPUs); none = ZLUDA's default GPU.
# keep_logs is the one switch. Quiet by default: keep_logs=failed writes no stand-in log or PTX dumps (no
# STI_LOG) and sends ZLUDA's trace to NUL (never %TEMP%\\zluda; the trace layer itself is needed to load the stand-in).
# BakeryAMD\\logs\\launcher.log (every start and exit code) is always kept. After a failed bake, set keep_logs=all and
# bake again: full logs (~456 MB per small bake) under BakeryAMD\\logs\\launch\\<name>-<pid>\\. No reinstall needed.
# all:/failed: lines apply only in that mode (keys in tracer_launcher.c's header).
keep_logs=failed
all:env_run=STI_LOG=sti\\sti.log
all:env_run=ZLUDA_LOG_DIR=zlog
failed:env=ZLUDA_LOG_DIR=NUL
"""
# What BakeryAMD/zluda/ holds, copied from bin/zluda-sti. Left out by
# removal (a Render bake with OIDN passed without them): 32/, top-level cublas*/cudnn*/cufft*/cusparse*, nvml.dll,
# nvapi64.dll, zluda_precompile.exe, ptxas.exe, zluda64_server.exe, nvcudart_hybrid64.dll. trace/ stays whole: without
# any one of its DLLs ftrace exits 0xC0000135 (DLL not found). Ours: nvcuda.dll (stand-in), gpu_check.exe.
_TRACE = ["cublas64_11", "cublas64_12", "cublas64_13", "cublasLt64_11", "cublasLt64_12", "cublasLt64_13", "cudnn64_8",
          "cudnn64_9", "cufft64_10", "cufft64_11", "cufft64_12", "cusparse64_10", "cusparse64_11", "cusparse64_12",
          "nvapi64", "nvcuda", "nvml"]
ZLUDA_FILES = (["zluda.exe", "zluda_redirect.dll", "nvcuda.dll", "nvcuda_z.dll", "gpu_check.exe", "cuda_check.exe"]
               + ["trace/%s.dll" % n for n in _TRACE])


def die(code, msg):
    print("dropin: " + msg, file=sys.stderr)
    sys.exit(code)


def build():
    launch = os.path.join(BIN, "launch")
    zl = os.path.join(BIN, "zluda-sti")
    if not os.path.isfile(os.path.join(zl, "zluda.exe")) or not os.path.isdir(launch):
        die(2, "tools/native/bin/launch or zluda-sti/zluda.exe missing -> bash tools/native/build.sh")
    have = sorted(f[:-4] for f in os.listdir(launch) if f.lower().endswith(".exe"))
    if have != sorted(PROGRAMS):
        die(2, "tools/native/bin/launch holds %s, expected %s -> bash tools/native/build.sh" % (have, sorted(PROGRAMS)))
    missing = [n for n in ZLUDA_FILES if not os.path.isfile(os.path.join(zl, n))]
    if missing:
        die(2, "tools/native/bin/zluda-sti lacks %s -> bash tools/native/build.sh" % ", ".join(missing))
    if not os.path.isfile(SCRIPT_SRC):
        die(2, "missing " + SCRIPT_SRC)
    if os.path.isdir(STAGE):
        shutil.rmtree(STAGE)
    dl = os.path.join(STAGE, "BakeryAMD", "launch")
    os.makedirs(dl)
    for n in PROGRAMS:
        shutil.copy2(os.path.join(launch, n + ".exe"), os.path.join(dl, n + ".exe"))
    with open(os.path.join(dl, "launch.ini"), "w", encoding="utf-8", newline="\n") as f:
        f.write(TEMPLATE)
    for n in ZLUDA_FILES:
        dst = os.path.join(STAGE, "BakeryAMD", "zluda", n)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.copy2(os.path.join(zl, n), dst)
    os.makedirs(os.path.dirname(os.path.join(STAGE, SCRIPT_REL)))
    shutil.copy2(SCRIPT_SRC, os.path.join(STAGE, SCRIPT_REL))
    print("dropin: built " + STAGE)


def files_under(root):
    return [os.path.join(r, n) for r, _, ns in os.walk(root) for n in ns]


def source_commit(repo):
    """Short HEAD (+dirty) when git exists and repo is its own checkout's top level; else "none (no git checkout)"
    (a copy inside another checkout must not report that checkout's commit)."""
    none = "none (no git checkout)"
    if not shutil.which("git"):
        return none
    git = lambda *a: subprocess.run(["git"] + list(a), cwd=repo, capture_output=True, text=True)
    top = git("rev-parse", "--show-toplevel")
    if top.returncode or os.path.normcase(os.path.realpath(top.stdout.strip())) != os.path.normcase(os.path.realpath(repo)):
        return none
    head = git("rev-parse", "--short", "HEAD")
    if head.returncode:
        return none
    return head.stdout.strip() + ("+dirty" if git("status", "--porcelain", "tools/").stdout.strip() else "")


def package():
    build()
    if os.path.isdir(PKG):
        shutil.rmtree(PKG)
    zp = PKG + ".zip"
    if os.path.exists(zp):
        os.remove(zp)
    shutil.copytree(STAGE, PKG)
    shutil.copy2(os.path.join(REPO, "tools", "dropin", "README.md"), os.path.join(PKG, "BakeryAMD", "README.md"))
    shutil.copytree(os.path.join(REPO, "tools", "dropin", "licences"), os.path.join(PKG, "BakeryAMD", "licences"))
    with open(os.path.join(PKG, "BakeryAMD", ".gitignore"), "w", encoding="utf-8", newline="\n") as f:
        f.write("logs/\n")
    commit = source_commit(REPO)
    rel = sorted(os.path.relpath(fp, PKG).replace("\\", "/") for fp in files_under(PKG))
    lines = ["Bakery AMD drop-in: runs Bakery's CUDA programs on an AMD Radeon through ZLUDA (see README.md).",
             "ZLUDA v7-preview.21: zluda-windows-eb89ae3.zip sha256 ebb7e53f2c1f45dc70172fde68ceb83115f1817d7709437e6afeff6fa0b43482",
             "Bakery 1.98, Unity 2022.3.22f1, AMD Adrenalin 25.6.3",
             "Source commit: " + commit,
             "BakeryAMD/zluda/ holds the ZLUDA files a bake needs: zluda.exe, zluda_redirect.dll, nvcuda_z.dll,"
             " cuda_check.exe and trace/; the rest of ZLUDA's release is left out.",
             "Ours there: nvcuda.dll, this project's stand-in (tools/native/nvcuda_standin.c), and gpu_check.exe"
             " (tools/native/gpu_check.c). nvcuda_z.dll is ZLUDA's own nvcuda.dll, renamed.",
             "Paths are relative to the Unity project folder (the one holding Assets). BakeryAMD/launch/launch.ini gains"
             " this machine's bakery=/zluda= lines at the first bake, so its sha256 then differs.", "", "sha256  file"]
    for r in rel:
        with open(os.path.join(PKG, r), "rb") as f:
            lines.append(hashlib.sha256(f.read()).hexdigest() + "  " + r)
    with open(os.path.join(PKG, "BakeryAMD", "MANIFEST.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    files = files_under(PKG)
    junk = [os.path.join(r, n) for r, ds, ns in os.walk(PKG) for n in ds + ns
            if n == "__pycache__" or n.lower().endswith((".pyc", ".log"))]
    if junk:
        die(1, "package holds build leftovers: " + ", ".join(junk))
    bad = scan(files, None, [REPO, os.environ["USERPROFILE"]])
    if bad:
        die(1, "repo path or %USERPROFILE% found in package files: " + ", ".join(bad))
    with zipfile.ZipFile(zp, "w", zipfile.ZIP_DEFLATED) as z:
        for fp in sorted(files):
            z.write(fp, os.path.relpath(fp, PKG).replace("\\", "/"))
    total = sum(os.path.getsize(fp) for fp in files)
    print("dropin: packaged %s (%d files, %d bytes, scan clean); %s %d bytes" % (PKG, len(files), total, zp, os.path.getsize(zp)))


def win(p):
    return os.path.normpath(os.path.abspath(p)).replace("/", "\\")


def needles(path):
    out = []
    for form in (win(path), win(path).replace("\\", "/")):
        out += [form.lower().encode("utf-8"), form.lower().encode("utf-16-le")]
    return out


def scan(files, project, paths):
    repo = [n for p in paths for n in needles(p)]
    proj = needles(project) if project else []
    bad = []
    for fp in files:
        with open(fp, "rb") as f:
            data = f.read().lower()
        for p in proj:
            data = data.replace(p, b"")
        if any(r in data for r in repo):
            bad.append(fp)
    return bad


def install(project):
    p = os.path.abspath(project)
    bakery = os.path.join(p, "Assets", "Editor", "x64", "Bakery")
    if not os.path.isfile(os.path.join(bakery, "ftrace.exe")):
        die(1, "refused: no Bakery at " + bakery + " (ftrace.exe missing)")
    for d in (os.path.join(p, "BakeryAMD"), os.path.join(p, "Assets", "BakeryAMD")):
        if os.path.exists(d):
            die(1, "refused: %s exists (uninstall first)" % d)
    if not os.path.isfile(os.path.join(STAGE, "BakeryAMD", "launch", "launch.ini")) \
            or not os.path.isfile(os.path.join(STAGE, SCRIPT_REL)):
        die(2, "drop-in not built -> PY tools/dropin/dropin.py build")
    dst = os.path.join(p, "BakeryAMD")
    created = (dst, os.path.join(p, "Assets", "BakeryAMD"))   # both checked absent above: rollback deletes only these
    try:
        for d in created:
            shutil.copytree(os.path.join(STAGE, os.path.relpath(d, p)), d)
        with open(os.path.join(dst, MARKER), "w", encoding="utf-8", newline="\n") as f:
            f.write("This folder was installed by the Bakery AMD drop-in (dropin.py install).\n"
                    "dropin.py uninstall deletes it, Assets/BakeryAMD/ and Assets/BakeryAMD.meta.\n"
                    "Without this file uninstall refuses to delete the folder.\n")
        files = files_under(dst) + files_under(created[1])
        bad = scan(files, p, [REPO])
        if bad:
            raise RuntimeError("repo path found in installed files: " + ", ".join(bad))
    except BaseException as e:
        left = []
        for d in created:
            shutil.rmtree(d, ignore_errors=True)
            if os.path.exists(d):
                left.append(d)
        msg = "install failed, rolled back: %s: %s" % (type(e).__name__, str(e).replace("\n", " "))
        die(1, msg + ("; could not delete " + ", ".join(left) if left else ""))
    print("dropin: installed into %s (%d files, repo-path scan clean)" % (p, len(files)))


def inside(path, root):
    path, root = (os.path.normcase(os.path.realpath(x)) for x in (path, root))
    return path == root or path.startswith(root.rstrip(os.sep) + os.sep)


def uninstall(project):
    p = os.path.abspath(project)
    dst, assets = os.path.join(p, "BakeryAMD"), os.path.join(p, "Assets", "BakeryAMD")
    for t in (dst, assets):
        if inside(HERE, t):
            die(1, "refused: this script runs from inside %s; run tools/dropin/dropin.py from the repository" % t)
    if os.path.exists(dst) and not os.path.isfile(os.path.join(dst, MARKER)):
        die(1, "refused: %s has no %s, so it was not installed by this drop-in; nothing deleted" % (dst, MARKER))
    if not os.path.exists(dst) and os.path.isdir(assets):
        other = [f for f in files_under(assets) if not f.lower().endswith(".meta")
                 and os.path.relpath(f, assets).replace("\\", "/") != "Editor/BakeryAmdRoute.cs"]
        if other:
            die(1, "refused: %s holds files the drop-in did not install (%s); nothing deleted" % (assets, other[0]))
    removed = 0
    for t in (dst, assets, os.path.join(p, "Assets", "BakeryAMD.meta")):
        try:
            if t == dst and os.path.isdir(t):   # marker last: a failed delete leaves it, so a rerun is not refused
                for n in sorted(os.listdir(t), key=lambda n: n == MARKER):
                    q = os.path.join(t, n)
                    shutil.rmtree(q) if os.path.isdir(q) and not os.path.islink(q) else os.remove(q)
                os.rmdir(t)
            elif os.path.isdir(t):
                shutil.rmtree(t)
            elif os.path.isfile(t):
                os.remove(t)
            else:
                continue
        except OSError as e:
            die(1, "cannot delete %s: in use or access denied; close the program holding it and run uninstall again"
                % (e.filename or t))
        print("dropin: removed " + t)
        removed += 1
    if not removed:
        print("dropin: nothing installed in " + p)


def main(a):
    if len(a) == 1 and a[0] in ("build", "package"):
        (build if a[0] == "build" else package)()
    elif a == ["programs"]:
        print("\n".join(PROGRAMS))
    elif len(a) == 2 and a[0] in ("install", "uninstall"):
        (install if a[0] == "install" else uninstall)(a[1])
    else:
        die(1, __doc__)


if __name__ == "__main__":
    main(sys.argv[1:])
