/* tracer_launcher.c -- exe copied under a Bakery program's name (ftrace.exe, ftraceRTX.exe, ...) into a folder that
 * the drop-in puts first on the editor's PATH.
 * Starts <bakery>\<own name>.exe with the same argument tail and working folder, under `<zluda> --zluda-trace --`
 * when <own name> is listed in `zluda_names`, waits, returns the child's exit code (Bakery's fallback reads exit 1).
 * launch.ini beside the exe (written by build.sh), one `key=value` per line, '#' comments. Each line is trimmed of
 * spaces and tabs, split at its first '=', key and value trimmed (env=/env_run=: NAME and VALUE too); BakeryAmdRoute.cs
 * reads it by the same rule. An unknown key gets one launcher.log line and is ignored. Keys:
 *   bakery=<folder of the real programs>     zluda=<zluda.exe>     zluda_names=<name>[,<name>...]
 *   keep_logs=all|failed  all (default): keep <STI_RUN_DIR>\launch\<name>-<pid>\; failed: delete it after the child
 *                         exits 0, so only failed or killed programs keep their env_run logs (quiet drop-in);
 *                         the prune line counts files=, bytes=, failed= deletions and skipped= reparse points: a reparse
 *                         point (junction, symlink) is never removed or entered; it stays, and so do its parent folders
 *                         (not counted as failed)
 *   env=NAME=VALUE        set for the child
 *   env_run=NAME=REL      set to <STI_RUN_DIR>\launch\<name>-<pid>\REL (NAME ending _DIR: REL created as a folder,
 *                         else its parent); skipped when STI_RUN_DIR is unset
 *   all:<key>=... / failed:<key>=...   the line applies only when keep_logs is that mode (absent keep_logs = all);
 *                         keep_logs is read in a first pass, so line order does not matter (quiet bakes set
 *                         failed:env=ZLUDA_LOG_DIR=NUL and log nothing); unprefixed lines apply in both modes
 * Appends one line per start and exit to <STI_RUN_DIR>\launcher.log (before the start line, an `env` line listing the
 * NAME=VALUE pairs it set); the start line ends with
 * args=<the argument tail, first 300 chars>. The child gets NoDefaultCurrentDirectoryInExePath removed (as in a bake without the launcher) and runs in a kill-on-close job, so stopping the launcher stops it.
 * Traced, a tail with quotes is re-quoted twice per arg: zluda.exe drops quotes and re-joins its argv with spaces
 * (`"D:\a b\BakeryTemp"` reached ftrace as two args); a tail without quotes passes verbatim as before.
 * No silent truncation: paths and values up to 32767 chars; anything longer (an ini line, a value, a path
 * built from them, the command line) -> a launcher.log and stderr line naming it, exit 3. */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shellapi.h>
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#define WMAX 32768   /* Windows' limit for a path (\\?\ form) or an environment value, in wchar incl. the terminator */
static wchar_t g_log[WMAX];

static void logline(const wchar_t *fmt, ...)
{
    if (!g_log[0]) return;
    enum { LW = 16384, LCAP = LW - 16 };   /* LCAP leaves room for " [truncated]\n" */
    static wchar_t w[LW]; static char u[LW * 3];
    SYSTEMTIME t; GetSystemTime(&t);
    int n = swprintf(w, 64, L"%04d-%02d-%02dT%02d:%02d:%02d.%03dZ ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, t.wMilliseconds);
    va_list a; va_start(a, fmt); int m = _vsnwprintf(w + n, LCAP - n, fmt, a); va_end(a);
    if (m < 0) { n = LCAP; wcscpy(w + n, L" [truncated]"); n += 12; }   /* _vsnwprintf: -1 when cut (LCAP - n chars kept) */
    else n += m;
    w[n++] = L'\n'; w[n] = 0;
    int k = WideCharToMultiByte(CP_UTF8, 0, w, n, u, sizeof u, NULL, NULL);
    FILE *f = _wfopen(g_log, L"ab");   /* UTF-8, no BOM */
    if (!f) return;
    fwrite(u, 1, k, f);
    fclose(f);
}

/* the launcher's own failure: one launcher.log line and one stderr line, exit code 3 */
static int fail(const wchar_t *fmt, ...)
{
    static wchar_t b[1024];
    va_list a; va_start(a, fmt); int m = _vsnwprintf(b, 1000, fmt, a); va_end(a);
    if (m < 0) wcscpy(b + 1000, L" [truncated]"); else b[m] = 0;
    logline(L"%ls", b);
    fwprintf(stderr, L"launcher: %ls\n", b);
    return 3;
}

static void mkdirs(const wchar_t *p)
{
    static wchar_t b[WMAX]; wcsncpy(b, p, WMAX - 1); b[WMAX - 1] = 0;   /* callers pass paths < WMAX */
    for (wchar_t *s = b + 3; *s; s++)
        if (*s == L'\\' || *s == L'/') { wchar_t c = *s; *s = 0; CreateDirectoryW(b, NULL); *s = c; }
    CreateDirectoryW(b, NULL);
}

/* deletes p and everything under it; counts files and bytes deleted and failed deletions (files or folders).
 * A reparse point (junction, symlink) is never removed or entered: it stays, counted in *skipped, and the folders
 * holding it stay too (not counted as failed). Returns 1 when p was kept for that reason. Buffers on the heap, sized
 * from p (cFileName is at most MAX_PATH chars), so deep trees do not exhaust the stack. */
static int rmtree(const wchar_t *p, unsigned long *files, unsigned long long *bytes, unsigned long *failed,
                  unsigned long *skipped)
{
    size_t L = wcslen(p) + MAX_PATH + 4; int kept = 0; WIN32_FIND_DATAW fd;
    wchar_t *pat = (wchar_t *)malloc(2 * L * sizeof(wchar_t));
    if (!pat) { (*failed)++; return 1; }
    wchar_t *q = pat + L;
    swprintf(pat, L, L"%ls\\*", p);
    HANDLE h = FindFirstFileW(pat, &fd);
    if (h != INVALID_HANDLE_VALUE) {
        do {
            if (!wcscmp(fd.cFileName, L".") || !wcscmp(fd.cFileName, L"..")) continue;
            swprintf(q, L, L"%ls\\%ls", p, fd.cFileName);
            DWORD at = fd.dwFileAttributes;
            if (at & FILE_ATTRIBUTE_REPARSE_POINT) { (*skipped)++; kept = 1; }
            else if (at & FILE_ATTRIBUTE_DIRECTORY) kept |= rmtree(q, files, bytes, failed, skipped);
            else if (DeleteFileW(q)) { (*files)++; *bytes += ((unsigned long long)fd.nFileSizeHigh << 32) | fd.nFileSizeLow; }
            else (*failed)++;
        } while (FindNextFileW(h, &fd));
        FindClose(h);
    }
    free(pat);
    if (kept) return 1;
    if (!RemoveDirectoryW(p)) (*failed)++;
    return 0;
}

/* the argument tail of the command line, verbatim (argv[0] skipped as CreateProcess parses it) */
static const wchar_t *argtail(const wchar_t *c)
{
    if (*c == L'"') { c++; while (*c && *c != L'"') c++; if (*c) c++; }
    else while (*c && *c != L' ' && *c != L'\t') c++;
    while (*c == L' ' || *c == L'\t') c++;
    return c;
}

/* standard Windows quoting of a onto o (CommandLineToArgvW parses it back); returns chars written */
static size_t wquote(wchar_t *o, const wchar_t *a)
{
    wchar_t *p = o;
    if (*a && !wcspbrk(a, L" \t\"")) { wcscpy(o, a); return wcslen(a); }
    *p++ = L'"';
    for (const wchar_t *s = a;; s++) {
        size_t bs = 0; while (*s == L'\\') { bs++; s++; }
        if (!*s) { for (size_t i = 0; i < 2 * bs; i++) *p++ = L'\\'; break; }
        if (*s == L'"') { for (size_t i = 0; i < 2 * bs + 1; i++) *p++ = L'\\'; }
        else for (size_t i = 0; i < bs; i++) *p++ = L'\\';
        *p++ = *s;
    }
    *p++ = L'"'; *p = 0;
    return (size_t)(p - o);
}

static int inlist(const wchar_t *list, const wchar_t *name)
{
    size_t n = wcslen(name);
    for (const wchar_t *p = list; *p;) {
        const wchar_t *e = wcschr(p, L','); size_t k = e ? (size_t)(e - p) : wcslen(p);
        if (k == n && _wcsnicmp(p, name, n) == 0) return 1;
        if (!e) break; p = e + 1;
    }
    return 0;
}

/* s with leading spaces/tabs skipped and trailing spaces, tabs, CR and LF cut off in place */
static wchar_t *trim(wchar_t *s)
{
    while (*s == L' ' || *s == L'\t') s++;
    size_t n = wcslen(s);
    while (n && (s[n - 1] == L' ' || s[n - 1] == L'\t' || s[n - 1] == L'\r' || s[n - 1] == L'\n')) s[--n] = 0;
    return s;
}

/* appends " NAME=VALUE" to the env list for launcher.log (WMAX chars; a pair that does not fit ends it with " ...") */
static void envlist(wchar_t *list, size_t *len, const wchar_t *k, const wchar_t *v)
{
    if (*len + 4 >= WMAX) return;
    int w = swprintf(list + *len, WMAX - *len, L" %ls=%ls", k, v);
    if (w >= 0) *len += (size_t)w;
    else { wcscpy(list + *len, L" ..."); *len = WMAX; }
}

int wmain(void)
{
    /* static: WMAX buffers are 64 KB each (sized to Windows' limit, no silent truncation) */
    static wchar_t self[WMAX], dir[WMAX], name[WMAX], ini[WMAX], run[WMAX], sub[WMAX];
    DWORD rn = GetEnvironmentVariableW(L"STI_RUN_DIR", run, WMAX);   /* 0: unset; >= WMAX: needed size, run untouched */
    if (rn >= WMAX) { run[0] = 0; return fail(L"STI_RUN_DIR too long (%lu chars)", rn - 1); }
    if (rn && run[0] && swprintf(g_log, WMAX, L"%ls\\launcher.log", run) < 0) {
        g_log[0] = 0; return fail(L"STI_RUN_DIR too long (%lu chars)", rn);
    }
    DWORD sn = GetModuleFileNameW(NULL, self, WMAX);
    if (!sn || sn >= WMAX) return fail(L"own path unreadable (GetModuleFileNameW returned %lu, err %lu)", sn, GetLastError());
    wcscpy(dir, self); wchar_t *sl = wcsrchr(dir, L'\\');
    if (!sl) return fail(L"own path has no folder: %ls", self);
    *sl = 0;
    wcscpy(name, sl + 1); wchar_t *dot = wcsrchr(name, L'.'); if (dot) *dot = 0;
    if (swprintf(ini, WMAX, L"%ls\\launch.ini", dir) < 0) return fail(L"own folder too long (%zu chars)", wcslen(dir));
    if (rn && run[0] && swprintf(sub, WMAX, L"%ls\\launch\\%ls-%lu", run, name, GetCurrentProcessId()) < 0) {
        sub[0] = 0; return fail(L"STI_RUN_DIR too long (%lu chars)", rn);
    }

    static wchar_t bakery[WMAX], zluda[WMAX], znames[WMAX], line[65536], full[WMAX], par[WMAX], envs[WMAX];
    int keepall = 1; size_t el = 0;
    FILE *f = _wfopen(ini, L"r, ccs=UTF-8");
    if (!f) { logline(L"%ls: cannot open %ls", name, ini); fwprintf(stderr, L"launcher: cannot open %ls\n", ini); return 3; }
    for (int pass = 0; pass < 2; pass++) {   /* pass 0: keep_logs only; pass 1: the rest, prefixed lines by mode */
    if (pass) rewind(f);
    while (fgetws(line, 65536, f)) {
        size_t n = wcslen(line);
        if (n && line[n - 1] != L'\n' && !feof(f)) {   /* no newline and not the last line: cut by the buffer */
            fclose(f); return fail(L"%ls line too long (> %zu chars): %.60ls...", ini, n, line);
        }
        wchar_t *k = trim(line);
        if (!*k || *k == L'#') continue;
        wchar_t *eq = wcschr(k, L'='); if (!eq) continue;
        *eq = 0; k = trim(k); wchar_t *v = trim(eq + 1);
        if (!pass) { if (!wcscmp(k, L"keep_logs")) keepall = wcscmp(v, L"failed") != 0; continue; }
        if (!wcsncmp(k, L"all:", 4)) { if (!keepall) continue; k += 4; }
        else if (!wcsncmp(k, L"failed:", 7)) { if (keepall) continue; k += 7; }
        wchar_t *dst = !wcscmp(k, L"bakery") ? bakery : !wcscmp(k, L"zluda") ? zluda : !wcscmp(k, L"zluda_names") ? znames : NULL;
        if (dst) {
            if (wcslen(v) >= WMAX) { fclose(f); return fail(L"%ls too long (%zu chars)", k, wcslen(v)); }
            wcscpy(dst, v);
        }
        else if (!wcscmp(k, L"env") || !wcscmp(k, L"env_run")) {
            wchar_t *e2 = wcschr(v, L'='); if (!e2) continue;
            *e2 = 0; v = trim(v); wchar_t *val = trim(e2 + 1);
            if (!wcscmp(k, L"env")) {
                if (!SetEnvironmentVariableW(v, val)) { fclose(f); return fail(L"env %ls not set (%zu chars, err %lu)", v, wcslen(val), GetLastError()); }
                envlist(envs, &el, v, val);
                continue;
            }
            if (!sub[0]) continue;
            if (swprintf(full, WMAX, L"%ls\\%ls", sub, val) < 0) { fclose(f); return fail(L"env_run %ls too long (%zu chars)", v, wcslen(sub) + 1 + wcslen(val)); }
            size_t kl = wcslen(v);
            if (kl > 4 && !wcscmp(v + kl - 4, L"_DIR")) mkdirs(full);
            else { wcscpy(par, full); wchar_t *s2 = wcsrchr(par, L'\\'); if (s2) { *s2 = 0; mkdirs(par); } }
            if (!SetEnvironmentVariableW(v, full)) { fclose(f); return fail(L"env_run %ls not set (%zu chars, err %lu)", v, wcslen(full), GetLastError()); }
            envlist(envs, &el, v, full);
        }
        else if (wcscmp(k, L"keep_logs")) logline(L"ini %ls launcher_pid=%lu: unknown key \"%ls\" in %ls ignored", name, GetCurrentProcessId(), k, ini);
    }
    }
    fclose(f);
    logline(L"env %ls launcher_pid=%lu set:%ls", name, GetCurrentProcessId(), el ? envs : L" (none)");
    if (!bakery[0]) { logline(L"%ls: no bakery= in %ls", name, ini); return 3; }

    int traced = znames[0] && inlist(znames, name);
    /* zluda.exe dies with 0xC0000135 and an empty zlog when its folder has ANY non-ASCII char, ANSI-code-page letters
     * included (seen in tests). Fail loudly here instead: a traced program's zluda
     * path must be ASCII only. Skipped when the ACP is UTF-8 (65001): that case is untested. */
    if (traced && GetACP() != CP_UTF8) {
        for (const wchar_t *p = zluda; *p; ++p)
            if (*p >= 0x80)
                return fail(L"zluda path has non-ASCII characters; ZLUDA's zluda.exe cannot start from it; use a project "
                            L"path with only ASCII characters (or open the project through an ASCII junction): %ls", zluda);
    }
    static wchar_t target[WMAX];
    if (swprintf(target, WMAX, L"%ls\\%ls.exe", bakery, name) < 0) return fail(L"bakery too long for %ls.exe (%zu chars)", name, wcslen(bakery));
    const wchar_t *tail = argtail(GetCommandLineW());
    /* Upper bound of cmd in chars, C = wcslen(command line): wquote writes at most 2k + 2 chars for k input chars (each
     * input char yields itself and at most one backslash; + 2 quotes), so the double quoting writes at most
     * 2(2k + 2) + 2 = 4k + 6, plus 1 space: 4k + 7 per arg. CommandLineToArgvW takes at least one command-line char per
     * argv char, so sum(k) <= C, hence sum(4k + 7) <= 4C + 7(ac - 1) <= 4C + 8ac. The prefix `"zluda" --zluda-trace --
     * "target"` is zluda + target + 22 chars, + 1 terminator <= 64. The unquoted forms are prefix + 1 + wcslen(tail)
     * <= the same. */
    size_t cl = 4 * wcslen(GetCommandLineW()) + wcslen(target) + wcslen(zluda) + 64;
    int ac = 0; wchar_t **av = NULL;
    if (traced && wcschr(tail, L'"')) av = CommandLineToArgvW(GetCommandLineW(), &ac);
    if (av) cl += 8 * (size_t)ac;
    wchar_t *cmd = (wchar_t *)malloc(cl * sizeof(wchar_t));
    if (!cmd) return fail(L"out of memory for the command line (%zu chars)", cl);
    int w = 0;
    if (traced && av) {   /* quoted args: each quoted twice, ZLUDA strips one layer (see header) */
        w = swprintf(cmd, cl, L"\"%ls\" --zluda-trace -- \"%ls\"", zluda, target);
        size_t n = w < 0 ? 0 : (size_t)w, s1n = 2 * wcslen(GetCommandLineW()) + 4;   /* wquote(av[i]) <= 2k + 2 + 1 */
        wchar_t *s1 = (wchar_t *)malloc(s1n * sizeof(wchar_t));
        if (!s1) return fail(L"out of memory for an argument (%zu chars)", s1n);
        for (int i = 1; w >= 0 && i < ac; i++) {
            if (2 * wcslen(av[i]) + 3 > s1n) { w = -1; break; }   /* bound broken: refuse rather than overrun */
            size_t k = wquote(s1, av[i]);
            if (n + 1 + 2 * k + 2 >= cl) { w = -1; break; }
            cmd[n++] = L' '; n += wquote(cmd + n, s1);
        }
        free(s1); LocalFree(av);
        if (w < 0) return fail(L"command line bound broken (cl=%zu): not started", cl);
    }
    else if (traced) w = swprintf(cmd, cl, L"\"%ls\" --zluda-trace -- \"%ls\" %ls", zluda, target, tail);
    else w = swprintf(cmd, cl, L"\"%ls\" %ls", target, tail);
    if (w < 0) return fail(L"command line bound broken (cl=%zu): not started", cl);
    size_t cn = wcslen(cmd);
    if (cn > 32766) return fail(L"command line too long (%zu chars; CreateProcessW takes 32767 incl. the terminator): %.200ls...", cn, cmd);
    SetEnvironmentVariableW(L"NoDefaultCurrentDirectoryInExePath", NULL);

    static wchar_t cwd[WMAX]; DWORD cwn = GetCurrentDirectoryW(WMAX, cwd);
    if (!cwn || cwn >= WMAX) swprintf(cwd, WMAX, L"? (GetCurrentDirectoryW returned %lu, err %lu)", cwn, GetLastError());
    HANDLE job = CreateJobObjectW(NULL, NULL);
    JOBOBJECT_EXTENDED_LIMIT_INFORMATION jl; memset(&jl, 0, sizeof jl);
    jl.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
    if (job) SetInformationJobObject(job, JobObjectExtendedLimitInformation, &jl, sizeof jl);
    STARTUPINFOW si; memset(&si, 0, sizeof si); si.cb = sizeof si;
    PROCESS_INFORMATION pi;
    DWORD t0 = GetTickCount();
    if (!CreateProcessW(traced ? zluda : target, cmd, NULL, NULL, FALSE, CREATE_SUSPENDED, NULL, NULL, &si, &pi)) {
        DWORD e = GetLastError();
        logline(L"start-failed %ls launcher_pid=%lu err=%lu cmd=%ls", name, GetCurrentProcessId(), e, cmd);
        return 3;
    }
    if (job) AssignProcessToJobObject(job, pi.hProcess);
    logline(L"start %ls launcher_pid=%lu child_pid=%lu zluda=%d cwd=%ls logs=%ls cmd=%ls args=%.300ls", name, GetCurrentProcessId(),
            pi.dwProcessId, traced, cwd, sub[0] ? sub : L"-", cmd, tail);
    ResumeThread(pi.hThread);
    WaitForSingleObject(pi.hProcess, INFINITE);
    DWORD code = 0; GetExitCodeProcess(pi.hProcess, &code);
    logline(L"exit %ls launcher_pid=%lu child_pid=%lu code=%lu (0x%08lx) secs=%.1f", name, GetCurrentProcessId(), pi.dwProcessId,
            code, code, (GetTickCount() - t0) / 1000.0);
    CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
    DWORD sa = sub[0] ? GetFileAttributesW(sub) : INVALID_FILE_ATTRIBUTES;
    if (!keepall && code == 0 && sa != INVALID_FILE_ATTRIBUTES) {
        unsigned long nf = 0, nk = 0, ns = 0; unsigned long long nb = 0;
        if (sa & FILE_ATTRIBUTE_REPARSE_POINT) ns = 1;   /* the run folder itself is a link: left in place */
        else rmtree(sub, &nf, &nb, &nk, &ns);
        logline(L"pruned %ls launcher_pid=%lu logs=%ls files=%lu bytes=%llu failed=%lu skipped=%lu (keep_logs=failed, exit 0)", name,
                GetCurrentProcessId(), sub, nf, nb, nk, ns);
    }
    free(cmd);
    return (int)code;
}
