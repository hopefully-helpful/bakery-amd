# Bakery on an AMD Radeon

Version v1.0.1. Changes since v1.0:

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
ZLUDA's documentation says it then picks the built-in graphics over the graphics card, which bakes slowly or fails.
See "Which graphics card bakes" below for how to check and choose.

## Which graphics card bakes

The menu `Tools > Bakery AMD > Check GPUs` writes one block to the Unity console: the display adapters Windows lists,
the graphics devices ZLUDA sees with their index numbers (0, 1, ...), the current choice, and whether ZLUDA can use
it, plus a check of the project folder's path (below). Its last line is the verdict: a console error when something
is wrong (no `launch.ini`, a device ZLUDA cannot find or use, a path the bake cannot use). Run it once after
installing; it takes a few seconds. On a machine with one Radeon it lists that card as index 0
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
the Radeon and passes every call on to `nvcuda_z.dll`, ZLUDA's own `nvcuda.dll`, unchanged apart from its name; and
`gpu_check.exe`, which lists the graphics devices ZLUDA sees (used by Check GPUs, below). The others are files of
ZLUDA's release as published: `zluda.exe`, `zluda_redirect.dll`, `cuda_check.exe` (also used by Check GPUs) and the
`trace\` folder. The files of ZLUDA's release that a bake does not need were left out; each was tested by baking
without it.

Outside the project there is one file: ZLUDA's compile cache, `%LOCALAPPDATA%\zluda\ComputeCache\zluda2.db` (a few megabytes).
It is safe to delete; ZLUDA rebuilds it at the next bake.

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

Path length: Unity 2022.3 cannot open a project whose paths go past 260 characters, even with Windows' long paths
setting switched on. The drop-in's own programs do not support paths past 260 characters either: the bake stops at
the first tracer, before ZLUDA starts. Keep the project folder's path short, well under 100 characters.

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

Press Bakery's own Render button, as on an NVIDIA card. While the bake runs, the editor script sends each Bakery program
through ZLUDA; when it ends, the editor is back as it was.

Cancel: Bakery's Cancel button stops the bake, but does not stop a tracer that is already running; it usually ends by
itself within seconds. If it does not, open Task Manager, Details, find the `ftrace.exe` whose path is
`<project>\BakeryAMD\launch\ftrace.exe`, and choose "End process tree" (ZLUDA and Bakery's real tracer end with it).

A display driver reset (the screen goes black or flickers for a few seconds, a "device lost" error) is a possible risk
of running translated GPU code; none happened in any test bake. Let Windows recover, restart Unity if it lost its
device, and bake again. Windows records each reset in its System event log (event 4101). Several resets within a minute
can crash Windows, so do not keep retrying a bake that resets the driver.

The test machine blue-screened once (DPC watchdog, 0x133) during a bake of a large project with four other Unity editors
open. The cause was never found and it has not happened again. As a precaution, close other Unity editors before a bake.

## A note on light colours

Bakery's "Match lightmapped to real-time" button converts a light's colour twice only when Unity's linear light intensity
setting (`GraphicsSettings.lightsUseLinearIntensity`) is off. A coloured light then bakes darker than Unity's. With the
setting on, Match copies the colour and strength correctly. This is Bakery's behaviour on any card.

To see which one your project has, select a light with a Bakery Point Light or Bakery Direct Light component. The
component says either "Project is using linear light intensity. This is nice." or "Warning: project is not set up to use
linear light intensity." The button beside that text changes the setting for the whole project, so do not press it only
to bake: it can change how bright every light looks.

## Spot lights

Bakery has two kinds of spot, both set on its Bakery Point Light component: a light with a round cookie picture, which is
what the Match button makes of a Unity spot light, and the Cone type. Both were checked on the test machine in a small
scene. The Cone's light follows Bakery's own formula and the cookie lands where Bakery's own program puts it, but neither
looks the same as a Unity spot:

- In the middle of the spot both are within 3 % of Unity's brightness.
- Towards the edge Bakery's light fades earlier. In the test, half the brightness was reached 1.66 m from the middle with
  Unity, 1.42 m with Match's cookie and 0.87 m with the Cone type at inner angle 0.

Match's cookie is the closer of the two. A patterned cookie comes out the right way round, with its edges bent and pulled
in compared with Unity's. No bake from an NVIDIA card was available to compare with.

## Render Selected Groups

It works since v1.0.1. In the test scene the selected group came out practically the same as in a full Render (median
difference 0.05 %), and the lightmaps of the other groups were left unchanged. On any card, a selected bake gets no
bounced light from a neighbouring group that has no finished colour lightmap, which is always so for a MonoSH group.
Use the full Render when you need that bounce.

Do one normal Render with the group set up before you use Render Selected Groups on it. On any card, a group that was
never part of a normal Render is baked correctly, but Bakery does not add its lightmap to the scene's list, so the
group's objects show another lightmap.

## Uninstall

Close any program still using a file in it, then delete these three, and nothing else:

- `<project>\BakeryAMD\`
- `<project>\Assets\BakeryAMD\`
- `<project>\Assets\BakeryAMD.meta`

The ZLUDA compile cache outside the project (see above) may be deleted too.

## Proven, and not proven

Proven on the test machine: the sun (directional light), legacy-falloff omni point lights, bounced light, MonoSH
directional lightmaps, the OpenImageDenoise denoiser, a test scene, and a whole project of a full game level's size,
which baked in about 18 minutes. In a small test scene: spot lights and Render Selected Groups, as described above.

Known not to work: cubemap cookies and IES profiles on point lights. The stand-in replaces every cubemap lookup in the
tracer with a constant 1.0, so the cookie or profile is ignored and the light's shape is not baked.

Not judged: light probes ran and their file was written, but their light was never compared with a reference. The sky
light, light meshes and emissive surfaces may run, but nobody has checked that their light is correct.

Choosing the graphics card: proven only on the one-card test machine, where index 0 bakes and a missing index 1 stops
the bake at once with its message. How ZLUDA orders and picks devices on a machine with two AMD GPUs is taken from
ZLUDA's documentation and has not been tried.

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
