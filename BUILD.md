# Building the package

This builds `BakeryAMD-package.zip`, the same zip as on the Releases page, from the sources in this repository.
Bakery, Unity and an AMD card are not needed to build; they are needed only to use the result.

## What you need

- Windows 64-bit
- Git for Windows. All commands below are typed in its "Git Bash" window, which also provides `curl`, `sha256sum`
  and `unzip`.
- Python 3 on `PATH` as `python` (or set the environment variable `PY` to its full path)
- about 1.5 GB of free disk space, most of it for the compiler

## 1. Get the sources

Clone this repository, or download it as a zip and unpack it. Any folder works; a path with spaces is fine. Then go
to its root folder, the one holding this file:

```
cd "/c/path/to/the folder"
```

## 2. Fetch the two pinned downloads

The build uses exactly these two releases:

- ZLUDA v7-preview.21, `zluda-windows-eb89ae3.zip`, 40,163,031 bytes,
  SHA-256 `ebb7e53f2c1f45dc70172fde68ceb83115f1817d7709437e6afeff6fa0b43482`
- llvm-mingw 20261202, `llvm-mingw-20261202-ucrt-x86_64.zip`, 190,692,164 bytes,
  SHA-256 `89853ceeae5863c9e69b13576d0da910b586aff5b250a3a4c2951cd71b497158`

Download both:

```
curl -L -O https://github.com/vosen/ZLUDA/releases/download/v7-preview.21/zluda-windows-eb89ae3.zip
curl -L -O https://github.com/mstorsjo/llvm-mingw/releases/download/20261202/llvm-mingw-20261202-ucrt-x86_64.zip
```

Check them:

```
echo "ebb7e53f2c1f45dc70172fde68ceb83115f1817d7709437e6afeff6fa0b43482  zluda-windows-eb89ae3.zip" | sha256sum -c
echo "89853ceeae5863c9e69b13576d0da910b586aff5b250a3a4c2951cd71b497158  llvm-mingw-20261202-ucrt-x86_64.zip" | sha256sum -c
```

Each must print the file's name followed by `OK`. If one prints `FAILED`, delete that file and download it again; do
not build from it.

## 3. Unpack them into `third_party/`

```
mkdir -p third_party/vosen-v7-preview.21
unzip -q zluda-windows-eb89ae3.zip -d third_party/vosen-v7-preview.21
unzip -q llvm-mingw-20261202-ucrt-x86_64.zip -d third_party
mv third_party/llvm-mingw-20261202-ucrt-x86_64 third_party/llvm-mingw-20261202
```

Afterwards these two files must exist:

- `third_party/vosen-v7-preview.21/zluda/nvcuda.dll`
- `third_party/llvm-mingw-20261202/bin/clang.exe`

The folder names matter: the build script looks for exactly these. The two zips can be deleted now.

## 4. Build the native parts

```
bash tools/native/build.sh
```

It compiles the launcher and the stand-in and puts them, with a copy of ZLUDA, into `tools/native/bin/`. If one of
the two downloads or Python is missing, it stops with exit code 2 and a line naming what is missing.

## 5. Make the package

```
python tools/dropin/dropin.py package
```

It writes:

- `package/BakeryAMD-package.zip`, the zip to unzip into a Unity project's folder
- `package/BakeryAMD-package/`, the same files unpacked

The package's `BakeryAMD/MANIFEST.txt` lists a SHA-256 for every file in it. Before it writes the zip, the script
checks that no packaged file holds this folder's path or your user folder's path, and stops if one does.

How to install and use the zip: [tools/dropin/README.md](tools/dropin/README.md), which is also inside the zip as
`BakeryAMD\README.md`.

## Notes

- `third_party/`, `tools/native/bin/` and `package/` are build inputs and outputs. `.gitignore` keeps them out of git;
  deleting them and repeating steps 2 to 5 gives the same package.
- Two builds of the same sources give programs that differ only in the build time the compiler stamps into each
  file, so a rebuilt zip does not have the same checksum as the released one.
- To build against another ZLUDA or llvm-mingw release, change the two paths at the top of
  `tools/native/build.sh`. Only the versions above were tested.
