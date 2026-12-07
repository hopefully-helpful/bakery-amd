// BakeryAmdRoute.cs -- Bakery AMD drop-in editor script (unzipped with the package into Assets/BakeryAMD/Editor/).
// Bakery starts its programs by bare name through frender.dll (ftRenderLightmap.cs LAUNCH_VIA_DLL). For each bake this
// script puts <project>/BakeryAMD/launch first on the editor's PATH, Bakery's folder second, sets
// NoDefaultCurrentDirectoryInExePath=1 (so the cwd = Bakery folder copies are not found first) and STI_RUN_DIR=
// <project>/BakeryAMD/logs (recreated each bake); the launchers there start the real programs, ftrace and denoiserOIDN
// under ZLUDA. Arms on ftRenderLightmap.OnPreFullRender, or from the update poll when bakeInProgress is set without it
// (probe-only bakes); restores the saved values on OnFinishedFullRender, when the poll sees the bake end, and after a
// domain reload. Stands aside (changes nothing) when PATH's first entry is another folder holding launch.ini (a launcher
// folder someone else put there). At each bake writes launch.ini's bakery=/zluda= lines (appended at the first bake,
// rewritten if the project moved). Once per domain load (also without Bakery) warns if the package was unzipped into
// the wrong folder (this script not at Assets/BakeryAMD/Editor/, or Assets/BakeryAMD/launch|zluda present), else, when
// the route gate would route, if <project>/BakeryAMD/launch/launch.ini is missing.
// Names no Bakery type at compile time: ftRenderLightmap (events, bakeInProgress, rtxMode, denoiserType, denoise) and
// ftLightmaps.GetEditorPath (Bakery's folder) are found by reflection; without them nothing is hooked. Routes only when
// Tools/Bakery AMD/Route is Always, or Auto (default) on an AMD GPU (vendor 0x1002); EditorPrefs BakeryAMD.Route.Mode.
// A Render bake with RTX mode on or a denoiser other than OpenImageDenoise is stopped with an error. A project folder
// whose path has non-ASCII characters or is longer than 240 chars is refused with an error naming the workaround (an
// ASCII junction): a Render bake is stopped, a poll-path bake is not armed.
// launch.ini is read by tracer_launcher.c's line rule (IniLine): lines trimmed, split at the first `=`, key and value trimmed.
// GPU choice: launch.ini's `env=HIP_VISIBLE_DEVICES=<n>` (the launcher sets it for every program it starts;
// none = ZLUDA's default). When a choice is set, arming first runs <DropIn>\zluda\gpu_check.exe with it: a Render bake
// whose choice ZLUDA cannot find is stopped with an error naming it, a poll-path bake only warns. Tools/Bakery AMD/
// Check GPUs logs one block: Windows display adapters (registry), the editor's GPU, the project folder check, gpu_check
// with no choice, the choice and gpu_check with it, `cuda_check --nvcuda` with the choice (or none), a verdict (an error
// when the path is refused, launch.ini is missing or a check exits non-zero). Queries run hidden with a timeout; any
// `ZLUDA error` dialog their process opens is closed.
#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace BakeryAMD
{
    [InitializeOnLoad]
    static class BakeryAmdRoute
    {
        const string NoCwdVar = "NoDefaultCurrentDirectoryInExePath";
        const string Key = "BakeryAMD.Route.";
        static readonly string[] Vars = { "PATH", NoCwdVar, "STI_RUN_DIR" };
        const string ModeKey = Key + "Mode";   // EditorPrefs int: 0 Auto, 1 Always, 2 Never
        const string MenuRoot = "Tools/Bakery AMD/Route: ";
        static readonly string[] Modes = { "Auto", "Always", "Never" };
        const int OpenImageDenoise = 100;   // ftGlobalStorage.DenoiserType.OpenImageDenoise
        const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        static bool holdUntilIdle;   // restored, stood aside or not routed during this bake: the poll does not arm until bakeInProgress is false

        // Bakery by reflection, looked up once per domain (null: Bakery's editor scripts are not loaded)
        static readonly Type RenderType = FindType("ftRenderLightmap");
        static readonly FieldInfo BakeInProgressField = RenderType?.GetField("bakeInProgress", Static);
        static readonly FieldInfo RtxModeField = RenderType?.GetField("rtxMode", Static);
        static readonly FieldInfo DenoiserTypeField = RenderType?.GetField("denoiserType", Static);
        static readonly FieldInfo InstanceField = RenderType?.GetField("instance", Static);
        static readonly FieldInfo DenoiseField = RenderType?.GetField("denoise", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        static string bakeryDir;

        static string DropIn => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BakeryAMD")).Replace('/', '\\');
        static string LaunchDir => DropIn + "\\launch";
        static string BakeryDir => bakeryDir ?? (bakeryDir = FindBakeryDir());
        static bool Armed => SessionState.GetBool(Key + "armed", false);
        static int Mode => Mathf.Clamp(EditorPrefs.GetInt(ModeKey, 0), 0, 2);
        static int Vendor => SystemInfo.graphicsDeviceVendorID;
        static string GateText => "vendor=0x" + Vendor.ToString("X4") + " mode=" + Modes[Mode];

        static BakeryAmdRoute()
        {
            if (Armed) Restore("domain reload");
            EditorApplication.delayCall += CheckPlace;
            if (RenderType == null)
            {
                Debug.Log("[BakeryAMD] Bakery's editor scripts not found, route not armed");
                return;
            }
            Hook("OnPreFullRender", new EventHandler(OnPre));
            Hook("OnFinishedFullRender", new EventHandler(OnFinished));
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        const string ScriptPath = "Assets/BakeryAMD/Editor/BakeryAmdRoute.cs";
        static string ProjectDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('/', '\\').TrimEnd('\\');
        static string UnzipHint => "unzip the Bakery AMD package into " + ProjectDir + " (the project folder, the one holding Assets)";

        // one warning per domain load when the package sits in the wrong folder, else (routing only) when launch.ini is missing
        static void CheckPlace()
        {
            string wrong = null;
            foreach (string g in AssetDatabase.FindAssets("BakeryAmdRoute t:MonoScript"))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileName(p) != "BakeryAmdRoute.cs" || p == ScriptPath) continue;
                wrong = p.EndsWith("/" + ScriptPath) ? p.Substring(0, p.Length - ScriptPath.Length - 1) : Path.GetDirectoryName(p).Replace('\\', '/');
                break;
            }
            if (wrong == null && (Directory.Exists(Path.Combine(Application.dataPath, "BakeryAMD", "launch"))
                                  || Directory.Exists(Path.Combine(Application.dataPath, "BakeryAMD", "zluda"))))
                wrong = "Assets";
            if (wrong != null)
            {
                Debug.LogWarning("[BakeryAMD] the package was unzipped into the wrong folder " + ProjectDir + "\\" + wrong.Replace('/', '\\')
                                 + ": delete what the zip put there (its BakeryAMD and Assets folders) and " + UnzipHint);
                return;
            }
            string ini = Path.Combine(LaunchDir, "launch.ini");
            if (Routes && !File.Exists(ini))
                Debug.LogWarning("[BakeryAMD] missing " + ini + ": bakes will not use the AMD route; " + UnzipHint);
        }

        static Type FindType(string name)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = a.GetType(name, false);
                if (t != null) return t;
            }
            return null;
        }

        static void Hook(string name, EventHandler h)
        {
            EventInfo ev = RenderType.GetEvent(name, Static);
            if (ev == null) { Debug.LogWarning("[BakeryAMD] ftRenderLightmap." + name + " not found (Bakery version?)"); return; }
            ev.RemoveEventHandler(null, h);
            ev.AddEventHandler(null, h);
        }

        // Bakery's folder from ftLightmaps.GetEditorPath() when ftrace.exe is there, else the default install path
        static string FindBakeryDir()
        {
            string def = Path.GetFullPath(Path.Combine(Application.dataPath, "Editor", "x64", "Bakery")).Replace('/', '\\');
            if (RenderType == null) return def;   // GetEditorPath LogErrors when Bakery's folder is missing
            try
            {
                MethodInfo m = FindType("ftLightmaps")?.GetMethod("GetEditorPath", Static, null, Type.EmptyTypes, null);
                string rel = m?.Invoke(null, null) as string;
                if (string.IsNullOrEmpty(rel)) return def;
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", rel)).Replace('/', '\\').TrimEnd('\\');
                return File.Exists(Path.Combine(dir, "ftrace.exe")) ? dir : def;
            }
            catch (Exception) { return def; }
        }

        static bool BakeInProgress => BakeInProgressField != null && (bool)BakeInProgressField.GetValue(null);

        // the setting to change when the bake cannot run on the AMD route, or null
        static string Unsupported(object sender)
        {
            if (RtxModeField != null && (bool)RtxModeField.GetValue(null)) return "RTX mode is on: turn it off in Settings > Performance";
            object win = InstanceField?.GetValue(null) ?? sender;
            bool denoise = win != null && DenoiseField != null && DenoiseField.DeclaringType.IsInstanceOfType(win) && (bool)DenoiseField.GetValue(win);
            if (denoise && DenoiserTypeField != null)
            {
                object dt = DenoiserTypeField.GetValue(null);
                if (Convert.ToInt32(dt) != OpenImageDenoise) return "the denoiser is " + dt + ": choose OpenImageDenoise or turn denoising off";
            }
            return null;
        }

        static bool Routes => Mode == 1 || (Mode == 0 && Vendor == 0x1002);

        const int MaxProjectPath = 240;

        // why the route cannot run from this project folder, with the workaround, or null: ZLUDA's zluda.exe cannot start
        // from a folder with non-ASCII characters, and paths under a folder longer than 240 chars near Windows' 260 limit
        static string PathProblem(string dir)
        {
            string why = null;
            foreach (char c in dir)
                if (c >= 0x80) { why = "it has non-ASCII characters (ZLUDA cannot start from such a folder)"; break; }
            if (why == null && dir.Length > MaxProjectPath)
                why = "it is " + dir.Length + " characters long (more than " + MaxProjectPath
                      + "; the files the bake writes under it would pass Windows' 260-character path limit)";
            if (why == null) return null;
            return "the project folder's path " + dir + " cannot be used: " + why + ". Workaround: open the project through an"
                   + " ASCII directory junction, e.g. run  mklink /J C:\\BakeProj \"" + dir + "\"  in a command prompt, then open"
                   + " C:\\BakeProj in Unity (README section \"The project folder's path\")";
        }

        // fromPre: a Render-button bake (OnPreFullRender), which an unsupported setting stops; the poll path only warns
        static void TryArm(string why, object sender, bool fromPre)
        {
            if (!Routes)
            {
                holdUntilIdle = true;
                Debug.Log("[BakeryAMD] not routing (" + why + "): " + GateText);
                return;
            }
            string pathBad = PathProblem(ProjectDir);
            if (pathBad != null)
            {
                holdUntilIdle = true;
                Debug.LogError("[BakeryAMD] " + (fromPre ? "bake stopped: " : "not armed (" + why + "), this bake will fail: ") + pathBad);
                if (fromPre) GUIUtility.ExitGUI();   // aborts RenderButton before bakeInProgress is set
                return;
            }
            string bad = Unsupported(sender);
            if (bad != null)
            {
                if (fromPre)
                {
                    holdUntilIdle = true;
                    Debug.LogError("[BakeryAMD] bake stopped: " + bad + ", then bake again");
                    GUIUtility.ExitGUI();   // aborts RenderButton before bakeInProgress is set
                }
                Debug.LogWarning("[BakeryAMD] " + bad + "; this bake may fail on the AMD route");
            }
            Arm(why, fromPre);
        }

        // launch.ini's GPU choice (if any) must be a device ZLUDA finds: a Render bake (fromPre) is stopped, the poll path warns
        static void CheckChoice(string ini, bool fromPre)
        {
            string choice = ReadChoice(ini);
            if (choice == null) return;
            string outText;
            if (RunQuery("gpu_check.exe", "", choice, out outText) == 0) return;
            string detail = LastLine(outText);
            if (fromPre)
            {
                holdUntilIdle = true;
                Debug.LogError("[BakeryAMD] bake stopped: GPU choice HIP_VISIBLE_DEVICES=" + choice + " in " + ini
                               + ": ZLUDA finds no such device (" + detail + "); run Tools > Bakery AMD > Check GPUs");
                GUIUtility.ExitGUI();   // aborts RenderButton before bakeInProgress is set
            }
            Debug.LogWarning("[BakeryAMD] GPU choice HIP_VISIBLE_DEVICES=" + choice + " in " + ini
                             + ": ZLUDA finds no such device (" + detail + "); this bake will fail; run Tools > Bakery AMD > Check GPUs");
        }

        static readonly char[] Blank = { ' ', '\t', '\r', '\n' };

        // launch.ini's line rule, as in tracer_launcher.c: trim spaces/tabs, skip empty or `#` lines and lines without
        // `=`, split at the first `=`, trim key and value
        static bool IniLine(string raw, out string key, out string value)
        {
            key = value = null;
            string t = raw.Trim(Blank);
            int eq = t.IndexOf('=');
            if (t.Length == 0 || t[0] == '#' || eq < 0) return false;
            key = t.Substring(0, eq).Trim(Blank);
            value = t.Substring(eq + 1).Trim(Blank);
            return true;
        }

        // the HIP_VISIBLE_DEVICES value the launcher sets: the last env=HIP_VISIBLE_DEVICES= line that applies in the
        // file's keep_logs mode (all:/failed: prefixes, last keep_logs wins, absent = all), or null (none = ZLUDA's default)
        static string ReadChoice(string ini)
        {
            string v = null;
            try
            {
                string[] lines = File.ReadAllLines(ini);
                string k, val;
                bool keepAll = true;
                foreach (string l in lines)
                    if (IniLine(l, out k, out val) && k == "keep_logs") keepAll = val != "failed";
                foreach (string l in lines)
                {
                    if (!IniLine(l, out k, out val)) continue;
                    if (k.StartsWith("all:")) { if (!keepAll) continue; k = k.Substring(4); }
                    else if (k.StartsWith("failed:")) { if (keepAll) continue; k = k.Substring(7); }
                    int eq = val.IndexOf('=');
                    if (k == "env" && eq >= 0 && val.Substring(0, eq).Trim(Blank) == "HIP_VISIBLE_DEVICES")
                        v = val.Substring(eq + 1).Trim(Blank);
                }
            }
            catch (Exception) { return null; }
            return v;
        }

        static string LastLine(string s)
        {
            string[] ls = (s ?? "").Replace("\r", "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return ls.Length == 0 ? "no output" : ls[ls.Length - 1].Trim();
        }

        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        const uint WM_CLOSE = 0x0010, BM_CLICK = 0x00F5;

        // closes each #32770 `ZLUDA error` window owned by pid (BM_CLICK on its &Close button, else WM_CLOSE); count of new ones
        static int CloseZludaDialogs(uint pid, System.Collections.Generic.HashSet<IntPtr> seen)
        {
            int n = 0;
            EnumWindows((h, l) =>
            {
                uint p;
                GetWindowThreadProcessId(h, out p);
                if (p != pid) return true;
                var sb = new StringBuilder(64);
                GetClassName(h, sb, 64);
                if (sb.ToString() != "#32770") return true;
                sb.Length = 0;
                GetWindowText(h, sb, 64);
                if (sb.ToString() != "ZLUDA error") return true;
                IntPtr b = FindWindowEx(h, IntPtr.Zero, "Button", "&Close");
                if (b != IntPtr.Zero) PostMessage(b, BM_CLICK, IntPtr.Zero, IntPtr.Zero);
                else PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                if (seen.Add(h)) n++;
                return true;
            }, IntPtr.Zero);
            return n;
        }

        // runs <DropIn>\zluda\<exe> hidden, cwd that folder, stdout captured; hip = HIP_VISIBLE_DEVICES for this run (null:
        // removed); 20 s timeout kills only this process. Returns the exit code (-1 not started, -2 timed out); output
        // gets stdout plus a note on dialogs closed or the timeout.
        static int RunQuery(string exe, string args, string hip, out string output)
        {
            string dir = DropIn + "\\zluda", path = dir + "\\" + exe;
            if (!File.Exists(path)) { output = "missing " + path; return -1; }
            var psi = new ProcessStartInfo(path, args)
            {
                WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            psi.EnvironmentVariables.Remove("HIP_VISIBLE_DEVICES");
            if (hip != null) psi.EnvironmentVariables["HIP_VISIBLE_DEVICES"] = hip;
            var outSb = new StringBuilder();
            var seen = new System.Collections.Generic.HashSet<IntPtr>();
            int closed = 0, code;
            try
            {
                using (var p = new Process { StartInfo = psi })
                {
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (outSb) outSb.AppendLine(e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (outSb) outSb.AppendLine(e.Data); };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    uint pid = (uint)p.Id;
                    var sw = Stopwatch.StartNew();
                    bool timedOut = false;
                    while (!p.WaitForExit(100))
                    {
                        closed += CloseZludaDialogs(pid, seen);
                        if (sw.ElapsedMilliseconds > 20000)
                        {
                            timedOut = true;
                            try { p.Kill(); } catch (Exception) { }
                            p.WaitForExit(2000);
                            break;
                        }
                    }
                    p.WaitForExit();   // flushes the async readers
                    code = timedOut ? -2 : p.ExitCode;
                    lock (outSb)
                    {
                        if (timedOut) outSb.AppendLine("(" + exe + " timed out after 20 s: killed)");
                        if (closed > 0) outSb.AppendLine("(closed " + closed + " ZLUDA error dialog(s) of " + exe + ")");
                    }
                }
            }
            catch (Exception e) { output = "could not run " + path + ": " + e.Message; return -1; }
            lock (outSb) output = outSb.ToString();
            return code;
        }

        const string AdapterKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

        [MenuItem("Tools/Bakery AMD/Check GPUs")]
        static void CheckGpus()
        {
            var sb = new StringBuilder("[BakeryAMD] Check GPUs\n");
            sb.Append("Windows display adapters:\n");
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(AdapterKey))
                {
                    if (k == null) sb.Append("  (class key not readable)\n");
                    else
                        foreach (string sub in k.GetSubKeyNames())
                        {
                            if (sub.Length != 4 || !char.IsDigit(sub[0])) continue;
                            try
                            {
                                using (var a = k.OpenSubKey(sub))
                                    if (a != null) sb.Append("  " + sub + ": " + a.GetValue("DriverDesc") + " (" + a.GetValue("MatchingDeviceId") + ")\n");
                            }
                            catch (Exception e) { sb.Append("  " + sub + ": " + e.Message + "\n"); }
                        }
                }
            }
            catch (Exception e) { sb.Append("  (registry: " + e.Message + ")\n"); }
            sb.Append("Unity editor GPU: " + SystemInfo.graphicsDeviceName + " (vendor 0x" + Vendor.ToString("X4") + ")\n");
            string pathBad = PathProblem(ProjectDir);
            sb.Append("project folder: " + (pathBad == null ? ProjectDir + " (usable)" : pathBad) + "\n");
            string outText;
            int code = RunQuery("gpu_check.exe", "", null, out outText);
            sb.Append("gpu_check, no choice (all devices ZLUDA sees), exit " + code + ":\n" + Indent(outText));
            string error = code == 0 ? null : "gpu_check with no choice exits " + code + ": " + LastLine(outText);
            string ini = Path.Combine(LaunchDir, "launch.ini");
            bool hasIni = File.Exists(ini);
            string choice = hasIni ? ReadChoice(ini) : null;
            string named = choice == null ? "no choice (ZLUDA's default device)" : "HIP_VISIBLE_DEVICES=" + choice;
            if (!hasIni) sb.Append("choice: " + ini + " missing\n");
            else if (choice == null) sb.Append("choice: none in " + ini + " (ZLUDA's default device)\n");
            else
            {
                sb.Append("choice: HIP_VISIBLE_DEVICES=" + choice + " in " + ini + "\n");
                code = RunQuery("gpu_check.exe", "", choice, out outText);
                sb.Append("gpu_check with the choice, exit " + code + ":\n" + Indent(outText));
                if (code != 0 && error == null)
                    error = "no such device: HIP_VISIBLE_DEVICES=" + choice + " gives " + LastLine(outText)
                            + "; change or remove the env=HIP_VISIBLE_DEVICES= line in " + ini;
            }
            string cc;
            int ccCode = RunQuery("cuda_check.exe", "--nvcuda", choice, out cc);
            sb.Append("cuda_check --nvcuda with " + named + ", exit " + ccCode + ":\n" + Indent(cc));
            if (ccCode != 0 && error == null)
                error = "cuda_check --nvcuda with " + named + " exits " + ccCode + ": " + LastLine(cc)
                        + (choice == null ? "" : "; change or remove the env=HIP_VISIBLE_DEVICES= line in " + ini);
            if (pathBad != null) error = pathBad;
            else if (!hasIni) error = "missing " + ini + ": bakes will not use the AMD route; " + UnzipHint;
            sb.Append("verdict: " + (error == null ? "OK: " + named + " is found by ZLUDA and cuda_check passes": "error: " + error));
            if (error == null) Debug.Log(sb.ToString()); else Debug.LogError(sb.ToString());
        }

        static string Indent(string s)
        {
            var sb = new StringBuilder();
            foreach (string l in (s ?? "").Replace("\r", "").Split('\n'))
                if (l.Length > 0) sb.Append("  " + l + "\n");
            return sb.Length == 0 ? "  (no output)\n" : sb.ToString();
        }

        [MenuItem(MenuRoot + "Auto")] static void ModeAuto() { SetMode(0); }
        [MenuItem(MenuRoot + "Always")] static void ModeAlways() { SetMode(1); }
        [MenuItem(MenuRoot + "Never")] static void ModeNever() { SetMode(2); }
        [MenuItem(MenuRoot + "Auto", true)] static bool ModeAutoCheck() { return CheckMode(0); }
        [MenuItem(MenuRoot + "Always", true)] static bool ModeAlwaysCheck() { return CheckMode(1); }
        [MenuItem(MenuRoot + "Never", true)] static bool ModeNeverCheck() { return CheckMode(2); }

        static void SetMode(int m) { EditorPrefs.SetInt(ModeKey, m); Debug.Log("[BakeryAMD] route mode " + Modes[m] + " (" + GateText + ")"); }

        static bool CheckMode(int m) { Menu.SetChecked(MenuRoot + Modes[m], Mode == m); return true; }

        static void OnPre(object s, EventArgs e) { holdUntilIdle = false; if (!Armed) TryArm("OnPreFullRender", s, true); }

        static void OnFinished(object s, EventArgs e) { holdUntilIdle = true; if (Armed) Restore("OnFinishedFullRender"); }

        static void Poll()
        {
            if (BakeInProgress)
            {
                if (!Armed && !holdUntilIdle) TryArm("bakeInProgress poll", null, false);
            }
            else
            {
                holdUntilIdle = false;
                if (Armed) Restore("bakeInProgress false");
            }
        }

        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }

        static void Arm(string why, bool fromPre)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            string first = path.Split(';')[0].Trim().Trim('"');
            if (first.Length > 0 && File.Exists(Path.Combine(first, "launch.ini")) && !SamePath(first, LaunchDir))
            {
                holdUntilIdle = true;
                Debug.Log("[BakeryAMD] not armed (" + why + "): PATH starts with another launcher folder " + first);
                return;
            }
            string ini = Path.Combine(LaunchDir, "launch.ini");
            if (!File.Exists(ini))
            {
                holdUntilIdle = true;
                Debug.LogWarning("[BakeryAMD] not armed (" + why + "): missing " + ini + "; " + UnzipHint);
                return;
            }
            CheckChoice(ini, fromPre);
            foreach (var v in Vars)
            {
                string val = Environment.GetEnvironmentVariable(v);
                SessionState.SetString(Key + v, val == null ? "" : "=" + val);   // "" = unset, "=<value>" = set
            }
            // best effort: a failed ini fix or logs reset warns and arming goes on (the launcher still runs)
            try { FixIni(ini); }
            catch (Exception e) { Debug.LogWarning("[BakeryAMD] could not update " + ini + ": " + e.Message); }
            string logs = DropIn + "\\logs";
            try { if (Directory.Exists(logs)) Directory.Delete(logs, true); }
            catch (Exception)
            {
                try { foreach (var f in Directory.GetFiles(logs, "*", SearchOption.AllDirectories)) { try { File.Delete(f); } catch (Exception) { } } }
                catch (Exception) { }
                Debug.LogWarning("[BakeryAMD] could not clear the old logs folder " + logs + " (a file is in use); kept what is left");
            }
            try { Directory.CreateDirectory(logs); }
            catch (Exception e) { Debug.LogWarning("[BakeryAMD] could not create " + logs + ": " + e.Message); }
            Environment.SetEnvironmentVariable(NoCwdVar, "1");
            Environment.SetEnvironmentVariable("PATH", LaunchDir + ";" + BakeryDir + ";" + path);
            Environment.SetEnvironmentVariable("STI_RUN_DIR", logs);
            SessionState.SetBool(Key + "armed", true);   // only after the env vars are set
            string oldNoCwd = SessionState.GetString(Key + NoCwdVar, "");   // saved above: "" = unset, "=<value>" = set
            Debug.Log("[BakeryAMD] armed (" + why + "): PATH first=" + LaunchDir + ";" + BakeryDir + " " + NoCwdVar + "=1 ("
                + (oldNoCwd == "" ? "was unset" : "was " + oldNoCwd) + ") STI_RUN_DIR=" + logs + " " + GateText);
        }

        // bakery=/zluda= lines follow the project's current location: appended when absent (the package ships without
        // them), rewritten when the project moved
        static void FixIni(string ini)
        {
            string bakery = "bakery=" + BakeryDir, zluda = "zluda=" + DropIn + "\\zluda\\zluda.exe";
            var lines = new System.Collections.Generic.List<string>(File.ReadAllLines(ini));
            bool changed = false, hasBakery = false, hasZluda = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string k, v;
                if (!IniLine(lines[i], out k, out v)) continue;
                if (k == "bakery") { hasBakery = true; if (lines[i] != bakery) { lines[i] = bakery; changed = true; } }
                else if (k == "zluda") { hasZluda = true; if (lines[i] != zluda) { lines[i] = zluda; changed = true; } }
            }
            if (!hasBakery) { lines.Add(bakery); changed = true; }
            if (!hasZluda) { lines.Add(zluda); changed = true; }
            if (!changed) return;
            File.WriteAllText(ini, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            Debug.Log("[BakeryAMD] launch.ini paths updated for this project: " + bakery + " " + zluda);
        }

        static void Restore(string why)
        {
            var sb = new StringBuilder("[BakeryAMD] restored (" + why + "):");
            foreach (var v in Vars)
            {
                string s = SessionState.GetString(Key + v, "");
                Environment.SetEnvironmentVariable(v, s.Length == 0 ? null : s.Substring(1));
                SessionState.EraseString(Key + v);
                if (v != "PATH") sb.Append(" " + v + "=" + (s.Length == 0 ? "<unset>" : s.Substring(1)));
            }
            SessionState.EraseBool(Key + "armed");
            Debug.Log(sb.Append(" PATH").ToString());
        }
    }
}
#endif
