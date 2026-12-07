/* gpu_check.c -- lists the GPUs ZLUDA sees. Shipped in the drop-in's zluda/ folder.
 *
 * usage: gpu_check.exe          (run from anywhere; loads nvcuda.dll from its OWN folder by full path: the stand-in,
 *                                which forwards to nvcuda_z.dll = ZLUDA)
 *   Prints the HIP_VISIBLE_DEVICES value it saw, then cuInit(0), cuDeviceGetCount and per device: index, name, total
 *   memory MB, PCI bus id. stdout only; no dialogs of its own (ZLUDA's own `ZLUDA error` boxes are the caller's to close).
 *   Exit 0 with >= 1 device; 2 on load failure, a cuInit/count error (names the call and the CUresult) or 0 devices.
 */
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <wchar.h>

typedef int CUresult;
typedef int CUdevice;

static HMODULE H;
static CUresult (*GetErrorName)(CUresult, const char **);
static const char *ename(CUresult r) {
    const char *s = NULL;
    if (GetErrorName && GetErrorName(r, &s) == 0 && s) return s;
    switch (r) {   /* ZLUDA's cuGetErrorName names none of these */
    case 1: return "CUDA_ERROR_INVALID_VALUE"; case 2: return "CUDA_ERROR_OUT_OF_MEMORY";
    case 3: return "CUDA_ERROR_NOT_INITIALIZED"; case 34: return "CUDA_ERROR_STUB_LIBRARY";
    case 100: return "CUDA_ERROR_NO_DEVICE"; case 101: return "CUDA_ERROR_INVALID_DEVICE";
    case 999: return "CUDA_ERROR_UNKNOWN";
    }
    return "?";
}
static void *sym(const char *n) { return (void *)GetProcAddress(H, n); }

int main(void) {
    const char *hip = getenv("HIP_VISIBLE_DEVICES");
    printf("HIP_VISIBLE_DEVICES=%s\n", hip ? hip : "<unset>");
    wchar_t path[MAX_PATH];
    DWORD n = GetModuleFileNameW(NULL, path, MAX_PATH);
    if (!n || n >= MAX_PATH) { printf("ERROR: GetModuleFileName failed (%lu)\n", GetLastError()); return 2; }
    wchar_t *slash = wcsrchr(path, L'\\');
    if (!slash || (size_t)(slash - path) + 12 >= MAX_PATH) { printf("ERROR: bad exe path\n"); return 2; }
    wcscpy(slash + 1, L"nvcuda.dll");
    printf("nvcuda: %ls\n", path);
    H = LoadLibraryExW(path, NULL, LOAD_WITH_ALTERED_SEARCH_PATH);
    if (!H) { printf("ERROR: LoadLibrary nvcuda.dll failed (Win32 error %lu)\n", GetLastError()); return 2; }
    CUresult (*Init)(unsigned) = sym("cuInit");
    CUresult (*GetCount)(int *) = sym("cuDeviceGetCount");
    CUresult (*Get)(CUdevice *, int) = sym("cuDeviceGet");
    CUresult (*GetName)(char *, int, CUdevice) = sym("cuDeviceGetName");
    CUresult (*TotalMem)(size_t *, CUdevice) = sym("cuDeviceTotalMem_v2");
    CUresult (*BusId)(char *, int, CUdevice) = sym("cuDeviceGetPCIBusId");
    GetErrorName = sym("cuGetErrorName");
    if (!Init || !GetCount || !Get || !GetName) { printf("ERROR: nvcuda.dll lacks cuInit/cuDeviceGetCount/cuDeviceGet/cuDeviceGetName\n"); return 2; }
    CUresult r = Init(0);
    if (r) { printf("ERROR: cuInit -> %d %s\n", r, ename(r)); return 2; }
    int count = 0;
    r = GetCount(&count);
    if (r) { printf("ERROR: cuDeviceGetCount -> %d %s\n", r, ename(r)); return 2; }
    printf("devices: %d\n", count);
    for (int i = 0; i < count; i++) {
        CUdevice d; char name[256] = "?", bus[64] = "?"; size_t mem = 0;
        r = Get(&d, i);
        if (r) { printf("device %d: cuDeviceGet -> %d %s\n", i, r, ename(r)); continue; }
        if ((r = GetName(name, sizeof name, d))) snprintf(name, sizeof name, "cuDeviceGetName -> %d %s", r, ename(r));
        if (TotalMem && (r = TotalMem(&mem, d))) mem = 0;
        if (BusId && (r = BusId(bus, sizeof bus, d))) snprintf(bus, sizeof bus, "cuDeviceGetPCIBusId -> %d %s", r, ename(r));
        printf("device %d: %s | %llu MB | PCI %s\n", i, name, (unsigned long long)(mem >> 20), bus);
    }
    if (count < 1) { printf("ERROR: no device\n"); return 2; }
    return 0;
}
