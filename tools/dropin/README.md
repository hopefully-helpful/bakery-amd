# Bakery on an AMD Radeon

Version v1.1. Changes since v1.0.1:

- Fixed: point lights with a cubemap or an IES profile, and sky lights with a cubemap, stopped the bake with the error
  box "Invalid linear texture dimension". They now bake.
- Fixed: RNM lightmaps were too bright on faces turned away from a light. If you baked RNM lightmaps with v1.0.1 or
  earlier, update (see Install) and bake them again.
- Fixed: light meshes also lit faces turned away from them in lightmaps without a directional mode. Bake those again
  too.
- This README: nearly every Bakery feature has now been checked; see "Proven, and not proven".

Changes in v1.0.1:

- Fixed: "Render Selected Groups" could bake black areas. It happened where a selected group's surfaces could see an
  object of a group that was not selected and had no finished colour lightmap, which is always so for a MonoSH group.
  If you baked selected groups with v1.0, update (see Install) and bake them again.
- This README: corrected what it says about light colours, spot lights and light probes.

## What this is

Bakery's GPU programs (its tracer `ftrace.exe` and its helpers) are written for NVIDIA's CUDA, so on a Radeon they stop
with "A supported NVIDIA GPU could not be found". This package lets them run on the Radeon through ZLUDA, a layer that
runs CUDA programs on AMD cards. Nothing is installed on the machine (no driver, no registry key, no system setting),
and Bakery's own folder is never changed. Everything sits inside your Unity project; installing is unzipping, and
uninstalling is deleting three things.

## What it needs, and what it was tested on

Required: Windows 64-bit, an AMD Radeon graphics card with a current AMD driver (ZLUDA uses the HIP runtime the
driver installs, `amdhip64_6.dll`; the separate HIP SDK is not needed), a Unity 2022.3 project with Bakery 1.98
already imported.

Tested on one machine only: one AMD Radeon RX 7900 XTX (the only graphics card in it) with the AMD Adrenalin 25.6.3
driver, Windows 11, Unity 2022.3.22f1 with the Built-in render pipeline, Bakery 1.98. Other Radeon cards, drivers and
Unity versions have not been tried.

Only documented, not tested: a machine with two Radeons, or a Radeon plus an AMD processor with built-in graphics.
The README of a ZLUDA fork says ZLUDA then uses the built-in graphics instead of the graphics card; this package's
ZLUDA may do the same. See "Which graphics card bakes" below for how to check and choose.

## Which graphics card bakes

The menu `Tools > Bakery AMD > Check GPUs` writes one block to the Unity console: the display adapters Windows lists,
the graphics devices ZLUDA sees with their index numbers (0, 1, ...), the current choice, and whether ZLUDA can use
it, plus a check of the project folder's path (below). Its last line is the verdict: a console error when something
is wrong (no `launch.ini`, a device ZLUDA cannot find or use, a path the bake cannot use). Run it once after
installing. On a machine with one Radeon it lists that card as index 0
and nothing needs choosing.

To choose a device, add one line to `<project>\BakeryAMD\launch\launch.ini`, for example for index 1:

```
env=HIP_VISIBLE_DEVICES=1
```

with the index of the card you want, as Check GPUs lists it, then run Check GPUs again to confirm. Without the line,
ZLUDA chooses. The index order is not guaranteed to match Windows' order or to stay the same after a driver update,
so check again after changing drivers or hardware. If the chosen index does not exist, pressing Render stops the bake
at once with a console error naming the choice; remove or correct the line and bake again.

## What it adds to your project

- `<project>\BakeryAMD\`, beside `Assets`: the launchers, ZLUDA, the settings file `launch\launch.ini`, this README,
  `MANIFEST.txt`, `licences\`, a `.gitignore` that keeps `logs\` out of git and, after a bake, `logs\`. Unity does not
  look into it, so none of its programs or DLLs is imported as a plugin.
- `<project>\Assets\BakeryAMD\`: one editor script, plus the `.meta` files Unity makes for it.

In `BakeryAMD\zluda\` two files are ours: `nvcuda.dll` is this package's stand-in, which adjusts Bakery's GPU code for
the Radeon, answers a few driver calls that ZLUDA does not support, and passes every other call on to `nvcuda_z.dll`,
ZLUDA's own `nvcuda.dll`, unchanged apart from its name; and
`gpu_check.exe`, which lists the graphics devices ZLUDA sees (used by Check GPUs, below). The others are files of
ZLUDA's release as published: `zluda.exe`, `zluda_redirect.dll`, `cuda_check.exe` (also used by Check GPUs) and the
`trace\` folder. The files of ZLUDA's release that a bake does not need were left out; they were removed group by group,
with a bake after each step.

Outside the project there is one file: ZLUDA's compile cache, `%LOCALAPPDATA%\zluda\ComputeCache\zluda2.db`
(about 2 to 11 MB on the test machine). It is safe to delete; ZLUDA rebuilds it at the next bake.

## Who it routes for

The editor script sends a bake through ZLUDA only when the editor runs on an AMD graphics card (Unity reports the card's
PCI vendor id, 0x1002 for AMD). On an NVIDIA or Intel machine it changes nothing, so a project shared with someone on
an NVIDIA card keeps baking the normal way on their machine. Each bake writes one line to the Unity console saying
whether it was routed, with the vendor id and the setting below.

To change this on one machine, use the menu `Tools > Bakery AMD`: `Route: Auto` (the default, AMD cards only),
`Route: Always` or `Route: Never`. The choice is stored in Unity's preferences on that machine (EditorPrefs), not in
the project. The script compiles and does nothing (one line in the console) when Bakery is not in the project.

## Install

Unzip `BakeryAMD-package.zip` into your project's folder, the one holding `Assets` (for example
`C:\path\to\YourProject`), not into `Assets` itself. With Windows' "Extract All", browse to the project folder and
check that the destination ends at the project's name, not at an extra `BakeryAMD-package` folder. Afterwards the
project folder holds `BakeryAMD\` next to `Assets`, and `Assets\BakeryAMD\Editor\BakeryAmdRoute.cs` exists.

Then switch to the Unity editor and wait for the scripts to compile before you bake; a bake started earlier fails at
ftrace. At the first bake the editor script writes this project's paths into `BakeryAMD\launch\launch.ini`, and it
keeps them right if the project folder is moved.

If the zip went somewhere inside `Assets`, the Unity console shows one `[BakeryAMD]` warning saying so: delete what
the zip put there (its `BakeryAMD` and `Assets` folders) and unzip again into the project folder. It also warns when
`BakeryAMD\` is missing next to `Assets`. No warning can appear when "Extract All" left the files in an extra
`BakeryAMD-package` folder beside `Assets`: Unity never sees the script there. You can tell by the menu: Unity's menu
bar has no `Tools > Bakery AMD` entry, and pressing Render fails with Bakery's message that no supported NVIDIA GPU
was found. Delete that `BakeryAMD-package` folder and unzip again into the project folder.

To update, uninstall (below), then unzip the new package.

### The project folder's path

The full path of the project folder must use only plain ASCII characters (English letters, digits, spaces and the
usual punctuation). Spaces are fine. Any other letter, such as `é`, `ö`, Cyrillic or Japanese, stops the bake. Bakery
1.98 itself then fails before any tracer runs, with a row of `GenerateGBufferMap error` / `ftGenerateAlphaBuffer error`
boxes. ZLUDA's `zluda.exe` cannot start from such a folder either. So the editor script refuses such a path, and a path
longer than 240 characters, when you press Render, before Bakery starts: one console error names the path and this
workaround, and Check GPUs reports it too. To work around it, give the project an ASCII name through a directory
junction (`mklink /J C:\Projects\MyWorld "D:\Проекты\Мой мир"` in a command prompt) and open the project in Unity by the
junction path. That bake passed on the test machine.

Path length: Windows' 260-character limit may also stop Unity or Bakery; that was not tested. The drop-in's own
programs do not support paths past 260 characters: the bake stops at the first tracer, before ZLUDA starts. Keep the
project folder's path short, well under 100 characters.

Tested on the test machine (long paths setting on, Windows code page 1252): a path with spaces, Cyrillic, Japanese
and `é ö ß` letters, and a drop-in folder path of 318 characters. Not tested: Windows' "Beta: use Unicode UTF-8"
setting, and Bakery from a non-ASCII path on an NVIDIA card.

## Bakery settings

In Bakery's window (Settings: Advanced):

1. RTX mode off ("Performance" foldout). With it on, Bakery starts its RTX tracer, which needs an NVIDIA card.
2. Denoiser: OpenImageDenoise (not OpenImageDenoise2, not OptiX), or no denoising.
3. Temp folder ("Output options" foldout, "Temp path"): any folder with room, for example `<project>\BakeryTemp`.
4. "Always render reflection probes" on; or press "Render reflection probes" after each bake. Otherwise the reflection
   probes come out empty and metal surfaces render black (this happens on any graphics card).

If RTX mode is on, or denoising is on with a denoiser other than OpenImageDenoise, the script writes an error to the
Unity console naming the setting to change and stops the bake when you press Render, before any time is spent on it.
Change the setting and press Render again.

## Bake

Close VRChat and SteamVR before a bake that matters: once, on the test machine, every bake came out near-black while they
were running, and came back once they were closed. The cause was never found.

Press Bakery's own Render button, as on an NVIDIA card. While the bake runs, the editor script puts its launchers in
front of Bakery's programs, and the tracer and the denoiser run through ZLUDA; when it ends, the editor is back as it
was.

Cancel: Bakery's Cancel button stops the bake, but does not stop a tracer that is already running. If it keeps
running, open Task Manager, Details, find the `ftrace.exe` whose path is `<project>\BakeryAMD\launch\ftrace.exe`, and
choose "End process tree" (ZLUDA and Bakery's real tracer end with it).

A display driver reset (the screen goes black or flickers for a few seconds, a "device lost" error) is a possible risk
of running translated GPU code; none happened in any test bake. Let Windows recover, restart Unity if it lost its
device, and bake again. Windows usually logs a reset in Event Viewer (System log, source Display, event 4101). Several
resets within a minute can crash Windows, so do not keep retrying a bake that resets the driver.

The test machine blue-screened once (DPC watchdog, 0x133) during a bake of a large project with four other Unity editors
open. The cause was never found and it has not happened again. As a precaution, close other Unity editors before a bake.

## A note on light colours

Bakery's "Match lightmapped to real-time" button converts a light's colour twice only when Unity's linear light intensity
setting (`GraphicsSettings.lightsUseLinearIntensity`) is off. "Match lightmapped to area light", on light meshes, does
the same. A coloured light then bakes darker than Unity's. With the setting on, Match copies the colour and strength
correctly. This is Bakery's behaviour on any card.

To see which one your project has, select a light with a Bakery Point Light or Bakery Direct Light component. The
component says either "Project is using linear light intensity. This is nice." or "Warning: project is not set up to use
linear light intensity." The button beside that text changes the setting for the whole project, so do not press it only
to bake: it can change how bright every light looks.

## Point lights

- Default falloff: Bakery's light fades earlier than Unity's near the end of its range. In the test, a light with a
  range of 8 m gave about 15 % less light than Unity's at 5 m. This is Bakery's formula on any card.
- Physical falloff: set "Falloff min size" to 0.01 for a true inverse square. With Bakery's default of 1 the light is
  half of that at 1 m.
- The old and the new sampling method give the same light.
- Cubemap: checked with one small test picture and the old sampling method. It matched Unity's bake with the same
  picture, apart from the default falloff. In MonoSH lightmaps it came out about 16 % darker than Unity's.
- IES profiles: checked against the lamp's own table, with a lamp that is the same all round. Unity could not serve as
  a reference, so the light that bounces from such a lamp is not compared with anything. A file whose table runs over 0
  to 90 or 0 to 360 degrees horizontally comes out turned: Bakery's converter `ies2tex.exe` reads it at the wrong angle,
  on any card.

## Spot lights

Bakery has two kinds of spot, both set on its Bakery Point Light component: a light with a round cookie picture, which is
what the Match button makes of a Unity spot light, and the Cone type. Both were checked on the test machine in a small
scene. The Cone's light follows Bakery's own formula and the cookie lands where Bakery's own program puts it, but neither
looks the same as a Unity spot:

- In the middle of the spot both are within 3 % of Unity's brightness.
- Towards the edge Bakery's light fades earlier. In the test, half the brightness was reached 1.66 m from the middle with
  Unity, 1.42 m with Match's cookie and 0.87 m with the Cone type at inner angle 0.

Match's cookie is the closer of the two. A patterned cookie comes out the right way round, with its edges bent and pulled
in compared with Unity's. No bake of a spot light from an NVIDIA card was available to compare with.

## Sun, sky, light meshes and emissive surfaces

- Sun: supersampling works; it only softens the edges of shadows. A cloud shadow texture works too, but on any card it
  is baked upside down compared with the same picture used as a cookie on a Unity light. With both set, Bakery ignores
  the texture.
- Sky light: a sky of one colour matches Unity's. A sky with a cubemap matches too; it was checked with one small test
  picture without a bright sun in it, and with the sky not turned. In MonoSH lightmaps it came out about 12 % darker
  than Unity's.
- Light meshes, plain or with a texture, match Unity's area lights and emissive panels. With a texture, the light within
  about 2 m of the mesh is noisy at the default 16 near samples. With "Samples Near" at 0 that noise was gone in the
  test. Light meshes were checked without a directional mode, in dominant direction and in MonoSH; with a texture,
  without a directional mode only.
- Emissive surfaces match Unity's.

## Light probes and Volumes

- L1, Bakery's default, shows direct light about twice as bright as Unity's probes; bounced light agrees with Unity.
  This is Bakery's formula on any card. In the whole-level test, most of the 64 probes were within 15 % of a bake from
  an NVIDIA card; six differed more, and we do not know why.
- L2 comes closest to Unity: in the test within about 5 %, when Unity's "Remove Ringing" is off. That option is on by
  default and flattens Unity's own probes.
- Legacy is close to Unity's default. A full Render does not bake Legacy probes; press "Render Light Probes" for them.
- Do a full Render before you use "Render Light Probes" with L1 or L2. Without one the probes hold direct light only.
- Bakery Volumes give the same light as Bakery's L1 probes, doubled direct light included. Keep the Volume's box a few
  centimetres off the walls: with the box exactly on them a few voxels stayed dark. We do not know whether an NVIDIA
  card does the same. The 8-bit encodings cut off light brighter than 1. Compressed, rotated and shadowmask Volumes
  were not tried.

## Directional modes, render modes and effects

- All of Bakery's directional modes were checked: none, baked normal maps, dominant direction, RNM, SH and MonoSH.
  Dominant direction is close to Unity's own directional mode.
- RNM was checked with a point light. On any card, RNM needs a normal map on every material that shows it; a material
  without one looks wrong.
- A lightmap group may have a directional mode of its own. In a MonoSH scene, a group left at Auto looks dark on a
  Standard material, on any card: give it a material that reads MonoSH, or set the group's mode to None.
- Full lighting, Indirect, Shadowmask, Subtractive and Ambient Occlusion Only work as the scene's render mode. Ambient
  Occlusion Only refuses RNM and SH with a message, on any card.
- Ambient occlusion darkens direct light as well as bounced light; Unity's default darkens bounced light only.
- Subsurface scattering works. In SH and MonoSH it is weaker than without direction, and the light it adds has no
  direction, on any card.

## Render Selected Groups

It works since v1.0.1. In the test scene the selected group came out practically the same as in a full Render (median
difference 0.05 %), and the lightmaps of the other groups were left unchanged. On any card, a selected bake gets no
bounced light from a neighbouring group that has no finished colour lightmap, which is always so for a MonoSH group.
Use the full Render when you need that bounce.

Do one normal Render with the group set up before you use Render Selected Groups on it. On any card, a group that was
never part of a normal Render is baked correctly, but Bakery does not add its lightmap to the scene's list, so the
group's objects show another lightmap.

## Groups, atlas, prefabs and sectors

- Lightmap groups work with original UVs, as a packed atlas and as vertex colours. For vertex colours the material must
  be Bakery's shader with vertex lightmaps switched on, or the light does not show. They were checked without a
  directional mode.
- Light and group bitmasks work; checked with a spot light. The xatlas packer and unwrapper work.
- Fix UV seams makes a seam much weaker but does not remove it wholly: in the test a step of 15 % became 2.5 %.
- Adjust sample positions stops light leaking in at one-sided walls; beside them the edge on the lit side can go dark,
  up to about a texel. Leaks through a wall thinner than a texel stay: make the wall thicker or use more texels per
  unit.
- Lightmapped prefabs work; checked by putting one baked prefab into an empty second scene.
- Sectors work. On any card, Bakery takes the colour of what lies outside the sector from its texture alone and ignores
  the material's colour. A grey wall whose grey comes from the material's colour counts as white, and its bounce comes
  out too bright. Give such surfaces their colour by a texture.

## Uninstall

Close any program still using a file in it, then delete these three, and nothing else:

- `<project>\BakeryAMD\`
- `<project>\Assets\BakeryAMD\`
- `<project>\Assets\BakeryAMD.meta`

The ZLUDA compile cache outside the project (see above) may be deleted too.

## What was checked, feature by feature

The 44 Bakery features on our list, each with its result on the test machine and what that result rests on. "Unity" means a
bake of the same scene by Unity's own lightmapper. "Exact values" means a formula or a known right answer. "The level's
NVIDIA-made lightmaps" are those of the whole game level, baked earlier on an NVIDIA card. "Bakery's own results" means one
Bakery bake compared with another on the same card: that shows consistency, not correctness. Of the 44, 40 work, 3 cannot
work on a Radeon, and baking time has no verdict.

| Feature | Result | What it rests on |
|---|---|---|
| Sun (direct light) | works | Unity; the level's NVIDIA-made lightmaps |
| Sun with a cloud shadow texture or supersampling | works; the cloud texture is upside down compared with a Unity cookie | Unity and exact values |
| Point light, default falloff | works; fades earlier than Unity's | Unity; the level's NVIDIA-made lightmaps |
| Point light, physical falloff; new sampling method | works | Unity and exact values |
| Point light, Cone type | works; does not look like a Unity spot | Bakery's own cone formula (exact values) and Unity |
| Point light with a round cookie picture (what Match makes of a Unity spot) | works; placed differently from Unity's | the place Bakery's own program gives the picture (exact values) and Unity |
| Point light with a cubemap | works, from v1.1 | Unity with the same cubemap, and exact values |
| Point light with an IES profile | works, from v1.1 | exact values only: the lamp's own table. Unity cannot read IES files here, so the light bouncing from such a lamp was not compared with anything |
| Light mesh (area light) | works; without a directional mode from v1.1 | Unity's area light, exact values, and the level's NVIDIA-made lightmaps |
| Light mesh with a texture | works, from v1.1; tried without a directional mode only | Unity's emissive panel with the same picture, and exact values |
| Emissive surfaces | works | Unity; the level's NVIDIA-made lightmaps |
| Sky light of one colour | works | Unity and exact values |
| Sky light with a cubemap (HDRI) | works, from v1.1 | Unity and exact values |
| Bounced light | works | Unity; the level's NVIDIA-made lightmaps |
| Ambient occlusion | works | Unity |
| Render modes Indirect, Shadowmask, Subtractive, Ambient Occlusion Only | works | Unity, exact values and Bakery's own results |
| Subsurface scattering | works | exact values and Bakery's own results |
| Directional mode: none | works | Unity |
| Directional mode: baked normal maps | works | exact values (a known normal map) and Bakery's own results |
| Directional mode: dominant direction | works | Unity's directional mode and Bakery's own results |
| Directional mode: RNM | works, from v1.1; tried with a point light | exact values and Bakery's own results |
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
| Render Selected Groups | works, from v1.0.1 | Bakery's own full Render, and Unity |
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
| Baking time | timed, no verdict | one test room against Unity's GPU lightmapper on the same card; the times are on the project's front page |

## Proven, and not proven

Proven on the test machine: all of Bakery's light types, directional modes, render modes, light probe modes and lightmap
group types, bounced light and the OpenImageDenoise denoiser, in small test scenes, as described above. Most were
compared with Unity's own lightmapper, the others with exact values; MonoSH only with pictures of the level beside
those made on an NVIDIA card. Two could only be compared with Bakery's own results: Bakery Volumes and the "Render
Light Probes" button. A whole project of a full game level's size was baked too, in about 18 minutes. That level is
where this project began: a VRChat world originally baked with Bakery, so the aim was to make comparable bakes on a
Radeon.

Known not to work: RTX mode, the OptiX denoisers and OpenImageDenoise2. They need NVIDIA's own libraries or contain code
that only runs on NVIDIA cards.

Not tried: cubemap lights and cubemap skies that are turned, or combined with light probes, RNM or dominant direction;
cubemap and IES lights with the new sampling method; IES profiles combined with any directional mode or light probes; a
sky picture with a bright sun in it; RNM with other lights than a point light; compressed, rotated and shadowmask
Volumes.

Choosing the graphics card: proven only on the one-card test machine, where index 0 bakes and a missing index 1 stops
the bake at once with its message. How ZLUDA orders and picks devices on a machine with two AMD GPUs is taken from
the README of a ZLUDA fork and has not been tried.

## Logs, and when a bake fails

- By default a bake writes almost no logs: only `<project>\BakeryAMD\logs\launcher.log`, which lists every Bakery
  program started, its exit code and its time. Nothing goes to `%TEMP%`.
- One setting controls the logs: the line `keep_logs=failed` in `<project>\BakeryAMD\launch\launch.ini`.
- If a bake fails, change that line to `keep_logs=all` and bake again. Every program then writes full trace logs under
  `<project>\BakeryAMD\logs\launch\<name>-<number>\` (about 456 MB for a small scene). No reinstall needed; set it back
  to `failed` when done.
- The next bake deletes `logs\`, so copy it out first.
- Unity's console (and `%LOCALAPPDATA%\Unity\Editor\Editor.log`) shows Bakery's own messages.

`MANIFEST.txt` lists the versions and a checksum for every file. `licences\` holds this package's own licence (MIT,
`BakeryAMD-LICENSE.txt`) and the licences of ZLUDA, of LLVM's runtime and of mingw-w64's runtime (the last two are
built into our programs by the llvm-mingw compiler). Bakery is not included and no NVIDIA file is
included; the files with CUDA library names are ZLUDA's own.
