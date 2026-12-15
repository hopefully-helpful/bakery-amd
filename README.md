# Bakery on an AMD Radeon

Bakery, the GPU lightmapper for Unity, needs an NVIDIA graphics card: on a Radeon its tracer stops with "A supported
NVIDIA GPU could not be found". This project is a small add-on for a Unity project that lets Bakery's own Render button
bake on an AMD Radeon instead. It is for people who own Bakery and a Radeon.

It installs nothing on the machine: no driver, no registry key, no system setting. It does not change Bakery's files.
It is one folder next to your project's `Assets` and one editor script, and removing it is deleting three things.

Bakery is not included. You need your own copy from the Unity Asset Store.

## What it needs, and what was tested

Required:

- Windows 64-bit
- an AMD Radeon graphics card with a current AMD driver
- a Unity 2022.3 project with Bakery 1.98 already imported

Tested, on one machine only: a Radeon RX 7900 XTX (the only graphics card in it), AMD Adrenalin 25.6.3, Windows 11,
Unity 2022.3.22f1 with the Built-in render pipeline, Bakery 1.98. On it the sun, point lights with Bakery's default
falloff, bounced light, directional (MonoSH) lightmaps and the OpenImageDenoise denoiser bake correctly, in small test
scenes and in a whole game level. Spot lights and "Render Selected Groups" were checked in a small test scene and work
too, with the notes under Limits.

Only documented, not tested:

- other Radeon cards, other drivers, other Unity and Bakery versions
- a machine with two AMD graphics devices (two cards, or a card plus a processor with built-in graphics). ZLUDA's
  documentation says it may pick the built-in one. The add-on has a menu that shows which device will bake and a
  setting to choose another; on the test machine there was only one device to choose.

## Limits

- Bakery's RTX mode must be off, and the denoiser must be OpenImageDenoise or none. The other tracers and denoisers
  need NVIDIA's own libraries. The add-on stops a bake with a clear message if one of them is selected.
- Version v1.0 could bake black areas with "Render Selected Groups". This is fixed in v1.0.1: if you have v1.0, update
  and bake those groups again. The package's README says when it happened.
- Spot lights do not look the same as Unity's. Bakery's own formulas make a spot that is smaller or softer towards its
  edge than a Unity spot with the same values; the add-on bakes what those formulas give.
- Cubemap cookies and IES profiles on point lights do not work: the light bakes without its shape.
- Light probes ran in test bakes, but their light was never compared with a reference.
- The sky light, light meshes and emissive surfaces may run, but nobody has checked that their light is correct.
- The project folder's path must be plain ASCII and short. Bakery itself fails from a path with other letters.
- Light colours: in a project where Unity's linear light intensity setting is off, Bakery's "Match lightmapped to
  real-time" button converts a light's colour twice, so a coloured light bakes darker than Unity's. With the setting on,
  Match copies the colour correctly. This is Bakery's behaviour on any card, not this add-on's.
- Running translated GPU code can, in principle, reset the display driver. It did not happen in any test bake. The test
  machine did blue-screen once (DPC watchdog, 0x133) during a bake of a large project with four other Unity editors open.
  The cause was never found and it has not happened again. As a precaution, close other Unity editors before a bake.

The package's own README, [tools/dropin/README.md](tools/dropin/README.md), has the details of each of these.

## How to get it

Either download `BakeryAMD-package.zip` from this repository's Releases page, or build the same zip yourself by
following [BUILD.md](BUILD.md).

To install, unzip it into your Unity project's folder, the one that holds `Assets` (not into `Assets` itself), switch
to Unity, wait for the scripts to compile, and press Bakery's Render button as usual. The zip carries a README
(`BakeryAMD\README.md`, the same file as [tools/dropin/README.md](tools/dropin/README.md)) with the Bakery settings to
use, how to check which graphics card bakes, what to do when a bake fails, and how to uninstall. Read it before the
first bake.

## Reporting a problem, or a setup that works

Use this repository's Issues page. There are two forms: one for a bake that fails or looks wrong, and one to report
that it works on a card, driver or version not listed above. Both ask for your graphics card, driver and versions,
because the add-on was tested on one machine only. For a failed bake, the package's README says how to switch on full
logs first.

## How it works

Bakery does its GPU work in separate programs (its tracer `ftrace.exe`, its denoisers and a few helpers), written for
NVIDIA's CUDA. [ZLUDA](https://github.com/vosen/ZLUDA) is a layer that runs CUDA programs on AMD cards.

- While a bake runs, the editor script puts a folder of small launcher programs in front of Bakery's own, one per
  Bakery program and under the same name. It does this only on an AMD card, and puts everything back when the bake
  ends.
- The launchers for the tracer and the denoiser start Bakery's real program through ZLUDA. The others start Bakery's
  real program directly.
- Bakery's tracer uses NVIDIA's OptiX 5, which generates GPU code (PTX) at run time. Some of that code ZLUDA cannot
  run as written. So a stand-in `nvcuda.dll` sits in front of ZLUDA's driver: it rewrites those parts of the PTX as
  it is loaded and passes every other call through unchanged.

The sources are small: the editor script (`tools/dropin/BakeryAmdRoute.cs`), the launcher
(`tools/native/tracer_launcher.c`), the stand-in (`tools/native/nvcuda_standin.c`), a program that lists the graphics
devices ZLUDA sees (`tools/native/gpu_check.c`), and the build and packaging scripts.

## Credits and licences

- This project's own code is under the MIT licence: see [LICENSE](LICENSE).
- [ZLUDA](https://github.com/vosen/ZLUDA) by Andrzej Janik does the real work of running CUDA on a Radeon. It is
  licensed MIT OR Apache-2.0. The package includes the files of ZLUDA v7-preview.21 that a bake needs, as published,
  one of them renamed (`nvcuda.dll` to `nvcuda_z.dll`, so the stand-in can take its place).
- [llvm-mingw](https://github.com/mstorsjo/llvm-mingw) by Martin Storsjö is the compiler used to build the launcher
  and the stand-in. Two runtimes are built into our programs by it: LLVM's (Apache-2.0 with LLVM exceptions,
  `llvm-mingw-LICENSE.txt`) and mingw-w64's (several permissive licences, listed in `COPYING.MinGW-w64-runtime.txt`).
- [Bakery](https://assetstore.unity.com/packages/slug/122218) by Mr F is not
  included, in whole or in part. Buy it on the Unity Asset Store.
- No NVIDIA file is included. The files in the package with CUDA library names are ZLUDA's own replacements, from
  ZLUDA's release.

The licence texts are in `tools/dropin/licences/` and are shipped in the package.

This project is not affiliated with or endorsed by NVIDIA, AMD, Unity, Bakery's author or ZLUDA's author. It comes
with no warranty; keep a backup of your project before the first bake.
