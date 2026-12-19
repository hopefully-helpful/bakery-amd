# Bakery on an AMD Radeon

Bakery, the GPU lightmapper for Unity, needs an NVIDIA graphics card: on a Radeon its tracer stops with "A supported
NVIDIA GPU could not be found". This add-on lets Bakery's own Render button bake on an AMD Radeon instead. It is for
people who own Bakery and a Radeon. It began with a VRChat world originally baked with Bakery, so the aim was to make
comparable bakes on a Radeon.

It installs nothing on the machine (no driver, registry key or system setting) and does not change Bakery's files. It
is one folder next to your project's `Assets` and one editor script; removing it is deleting three things.

Bakery is not included. You need your own copy from the Unity Asset Store.

This page describes the current version, v1.1. What changed in each version is on the Releases page.

## What it needs, and what was tested

Required:

- Windows 64-bit
- an AMD Radeon graphics card with a current AMD driver
- a Unity 2022.3 project with Bakery 1.98 already imported

Tested on one machine only: a Radeon RX 7900 XTX (its only graphics card), AMD Adrenalin 25.6.3, Windows 11, Unity
2022.3.22f1 with the Built-in render pipeline, Bakery 1.98. Bakery's features were baked in small test scenes and
compared with Unity's own lightmapper, with exact values, with a whole level's lightmaps made on an NVIDIA card or,
where none of these exists, with Bakery's own results. Of 44 features, 40 work and 3 cannot work on a Radeon: see
"What was checked, feature by feature". A whole game level was baked too.

Not tested:

- other Radeon cards, drivers, Unity and Bakery versions
- a machine with two AMD graphics devices (two cards, or a card plus a processor with built-in graphics). A ZLUDA
  fork's README says ZLUDA then uses the built-in one; this package's ZLUDA may do the same. The add-on has a menu that
  shows which device will bake and a setting to choose another.

## Proof: Bakery beside Unity

Each picture shows the same test room: on the left Bakery, baked on the Radeon through this add-on, on the right
Unity's own lightmapper. Reflections and ambient light are off, so only the baked light shows. The numbers compare the
two bakes point by point.

![Light mesh: Bakery on the left, Unity on the right](pictures/light-mesh.png)

Light mesh (area light): Bakery's light is 0.997 of Unity's (median difference 1.2 %). The bright panel shows only on
the left because Bakery's light is a visible mesh and Unity's area light is not drawn.

![Point light with a cubemap: Bakery on the left, Unity on the right](pictures/cubemap-light.png)

Point light with a cubemap cookie: 0.938 of Unity's brightness (median difference 7.5 %). The rest is Bakery's default
falloff, which its plain point light shows too (0.954 of Unity's). One small cubemap, on a light that is not turned.

![Sky light from a cubemap: Bakery on the left, Unity on the right](pictures/cubemap-sky.png)

Sky light from an HDR cubemap, through the open roof: 0.996 of Unity's brightness (median difference 3.0 %). One small
test cubemap with values up to 1, not turned.

![Speed test room: Bakery on the left, Unity's GPU lightmapper on the right](pictures/speed-room-20.png)

Speed test room at 20 texels per unit, against Unity's Progressive GPU lightmapper: overall 0.947 of Unity's light. The
spot differs by each lightmapper's own formula: Bakery's cone fades towards its edge and its patch is smaller. Bakery's
side was baked before the release package was made, not from its zip.

### Baking times

Bakery, Render Lightmap window:

```
Texels per unit:    20 / 80
Bounces:            2
Samples:            16
```

Unity, Lighting window:

```
Lightmapper:          Progressive GPU
Direct Samples:       16
Indirect Samples:     64
Environment Samples:  32
Max Bounces:          2
Filtering:            Auto
Lightmap Resolution:  20 / 80
```

| Lightmap detail | Bakery through this add-on | Unity's Progressive GPU lightmapper |
|---|---|---|
| 20 texels per unit | 48.3 s (48.3 to 48.3) | 16.7 s (16.6 to 16.8) |
| 80 texels per unit | 60.6 s (60.5 to 60.9) | 409.6 s (408.9 to 414.9) |

Middle time of three timed bakes of one test room, fastest and slowest in brackets, on a Radeon RX 7900 XTX on 17
December 2026. Each lightmapper had one untimed warm-up bake first. Bakes disturbed by other programs were thrown away,
and the Unity editor was kept at full pace, because Windows slows editors in the background. Unity's lightmapper never
fell back to the processor, and both baked the same light: Bakery about 0.95 of Unity's. The timed build is identical
in code to the download; only build time stamps differ. Unity's times do not depend on this add-on.

What these times do not show:

- Speed against Bakery on an NVIDIA card: none was in the test.
- That one lightmapper is faster in general: their sample settings mean different things, their denoisers differ, and
  Bakery's walls come out about 1.2 times finer. It is one scene on one PC.
- A fair comparison at 80 texels per unit: nearly all of Unity's time went into its filtering on Auto. In an earlier,
  rougher run without it, Unity took about 33 s.

Bakery at 80 texels per unit was timed twice. The first set, 61.8 s (61.0 to 88.1), had one slow bake whose cause was
not found; the retake was decided before its result was known.

## Limits

- Bakery's RTX mode must be off, and the denoiser must be OpenImageDenoise or none. The OptiX denoisers and
  OpenImageDenoise2 need NVIDIA's own libraries or code. The add-on stops a bake with a clear message if one of them is
  selected.
- In MonoSH lightmaps a point light with a cubemap comes out about 16 % darker and a sky with a cubemap about 12 %
  darker than in Unity's bake. Plain light meshes and emissive surfaces show a gap of the same kind. It follows from how
  MonoSH stores light.
- Not tried: cubemap lights and cubemap skies that are turned; light probes lit by a cubemap or IES light; a sky picture
  with a bright sun in it; RNM with other lights than a point light.
- Running translated GPU code can, in principle, reset the display driver. It did not happen in any test bake. The test
  machine blue-screened once (DPC watchdog, 0x133) during a bake of a large project with four other Unity editors open;
  the cause was never found. Close other Unity editors before a bake.

Bakery's own behaviour, on any card:

- Spot lights look different from Unity's: Bakery's formulas make a spot that is smaller or softer towards its edge.
- Point lights with the default falloff reach less far than Unity's: about 15 % less light at 5 m from a light with a
  range of 8 m.
- Light probes in the default mode (L1), and Bakery Volumes, show direct light about twice as bright as Unity's probes.
  L2 comes closest to Unity. Keep a Volume's box a few centimetres off the walls, or single voxels can stay dark.
- IES files whose table runs over 0 to 90 or 0 to 360 degrees horizontally come out turned.
- RNM needs a normal map on every material that shows it.
- With Unity's linear light intensity setting off, the "Match lightmapped to real-time" and "Match lightmapped to area
  light" buttons convert a light's colour twice, so a coloured light bakes too dark. With the setting on, Match copies
  the colour correctly.
- The project folder's path must be plain ASCII and short.
- Sectors, RNM materials and cloud shadows have traps of their own.

The package's own README, [tools/dropin/README.md](tools/dropin/README.md), has the details of each of these.

## What was checked, feature by feature

The 44 Bakery features on our list. "Unity": a bake of the same scene by Unity's own lightmapper. "Exact values": a
formula or a known right answer. "The level's NVIDIA-made lightmaps": those of a whole game level, baked earlier on an
NVIDIA card. "Bakery's own results": one Bakery bake compared with another on the same card, which shows consistency,
not correctness.

| Feature | Result | What it rests on |
|---|---|---|
| Sun (direct light) | works | Unity; the level's NVIDIA-made lightmaps |
| Sun with a cloud shadow texture or supersampling | works; the cloud texture is upside down compared with a Unity cookie | Unity and exact values |
| Point light, default falloff | works; fades earlier than Unity's | Unity; the level's NVIDIA-made lightmaps |
| Point light, physical falloff; new sampling method | works | Unity and exact values |
| Point light, Cone type | works; does not look like a Unity spot | Bakery's own cone formula (exact values) and Unity |
| Point light with a round cookie picture (what Match makes of a Unity spot) | works; placed differently from Unity's | the place Bakery's own program gives the picture (exact values) and Unity |
| Point light with a cubemap | works | Unity with the same cubemap, and exact values |
| Point light with an IES profile | works | exact values only: the lamp's own table. Unity cannot read IES files here, so the light bouncing from such a lamp was not compared with anything |
| Light mesh (area light) | works | Unity's area light, exact values, and the level's NVIDIA-made lightmaps |
| Light mesh with a texture | works; tried without a directional mode only | Unity's emissive panel with the same picture, and exact values |
| Emissive surfaces | works | Unity; the level's NVIDIA-made lightmaps |
| Sky light of one colour | works | Unity and exact values |
| Sky light with a cubemap (HDRI) | works | Unity and exact values |
| Bounced light | works | Unity; the level's NVIDIA-made lightmaps |
| Ambient occlusion | works | Unity |
| Render modes Indirect, Shadowmask, Subtractive, Ambient Occlusion Only | works | Unity, exact values and Bakery's own results |
| Subsurface scattering | works | exact values and Bakery's own results |
| Directional mode: none | works | Unity |
| Directional mode: baked normal maps | works | exact values (a known normal map) and Bakery's own results |
| Directional mode: dominant direction | works | Unity's directional mode and Bakery's own results |
| Directional mode: RNM | works; tried with a point light | exact values and Bakery's own results |
| Directional mode: SH | works | exact values and Bakery's own results |
| Directional mode: MonoSH | works | pictures of the level beside the NVIDIA-made ones; no point-by-point check |
| A lightmap group's own directional mode | works | Bakery's own results and exact values |
| Light probes, Legacy | works | Unity |
| Light probes, L1 | works as on an NVIDIA card; direct light twice Unity's | the level's probes from the NVIDIA bake, and exact values |
| Light probes, L2 | works | Unity and exact values |
| "Render Light Probes" button | works | checked for consistency only, against the probes of Bakery's own full Render; not against an independent bake |
| Bakery Volumes | works; keep the box off the walls | checked for consistency only, against Bakery's own L1 probes; not against an independent bake |
| Lightmap group, original UV | works | Unity and exact values |
| Lightmap group, packed atlas | works | Unity and exact values |
| Lightmap group, vertex colours | works | Unity and Bakery's own results |
| Render Selected Groups | works | Bakery's own full Render, and Unity |
| Light and group bitmasks | works | Unity and exact values |
| xatlas packer and unwrapper | works | Unity, exact values and Bakery's own results |
| Fix UV seams | works; does not remove a seam wholly | exact values and Bakery's own results |
| Adjust sample positions | works, for one kind of leak | exact values and Bakery's own results |
| Lightmapped prefabs | works | Unity and Bakery's own results |
| Sectors | works if the colour of what lies outside the sector is in textures | Unity and Bakery's own full Render |
| OpenImageDenoise denoiser | works | exact values (a known clean image), Bakery's own results, and the level's NVIDIA-made lightmaps |
| OpenImageDenoise2 denoiser | cannot work | its filter ships only as code for NVIDIA cards; run alone, it stopped without touching the image |
| OptiX denoisers | cannot work | two need a library from NVIDIA's driver; the third was run alone and stopped while starting up |
| RTX mode | cannot work | its tracers need a library from NVIDIA's driver; run alone, they stopped with an error |
| Baking time | timed, no verdict | one test room against Unity's GPU lightmapper on the same card; see "Baking times" above |

## How to get it

Either download `BakeryAMD-package.zip` from this repository's Releases page, or build it yourself by following
[BUILD.md](BUILD.md), the same steps the release zip is made with.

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
  Bakery program and under the same name. By default it does this only on an AMD card, and puts everything back
  when the bake ends.
- The launchers for the tracer and the denoiser start Bakery's real program through ZLUDA. The others start Bakery's
  real program directly.
- Bakery's tracer uses NVIDIA's OptiX 5, which generates GPU code (PTX) at run time. Some of that code ZLUDA cannot
  run as written. So a stand-in `nvcuda.dll` sits in front of ZLUDA's driver: it rewrites those parts of the PTX as
  it is loaded, answers a few driver calls that ZLUDA does not support (cubemap textures among them), and passes every
  other call through unchanged.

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
