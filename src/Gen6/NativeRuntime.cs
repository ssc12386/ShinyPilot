using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

#if STANDALONE
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32 | DllImportSearchPath.UserDirectories)]
#endif

static class NativeRuntime {
    public static string DirectoryPath = AppDomain.CurrentDomain.BaseDirectory;
    internal static string AzaharPath = "";
    internal static string LoadedCoreDigest { get; private set; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    static extern IntPtr AddDllDirectory(string path);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    static extern IntPtr LoadLibraryExW(string path, IntPtr reserved, uint flags);

    static readonly Lazy<bool> initialized = new Lazy<bool>(() => { LoadCore(); return true; });
    public static void Initialize() { var loaded = initialized.Value; }
    public static void Warm() {
        System.Threading.ThreadPool.QueueUserWorkItem(ignored => {
            try { Initialize(); } catch (Exception) { }
        });
    }

    static string Digest(string path) {
        using (var file = File.OpenRead(path))
        using (var sha = new SHA256Cng())
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
    }

    static void LoadCore() {
        string exe = NativeLink3DS.FindAzaharExe(null);
        string azaharDir = (!string.IsNullOrEmpty(exe) && File.Exists(exe)) ? Path.GetDirectoryName(exe) : null;
        string zstd = azaharDir != null ? Path.Combine(azaharDir, "libzstd.dll") : null;

        if (!string.IsNullOrEmpty(zstd) && File.Exists(zstd)) {
            DirectoryPath = azaharDir;
            AzaharPath = exe;
            AddDllDirectory(DirectoryPath);
            const uint dllLoadDir = 0x100, system32 = 0x800;
            if (LoadLibraryExW(zstd, IntPtr.Zero, dllLoadDir | system32) == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error());
            LoadedCoreDigest = Digest(exe);
            return;
        }

        // Fallback: extract embedded libzstd.dll if present (offline/unit test scenarios)
        var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("native.libzstd.dll");
        if (res != null) {
            using (res) {
                string dir = Path.Combine(DB.Store, "Runtime", "zstd");
                Directory.CreateDirectory(dir);
                string dst = Path.Combine(dir, "libzstd.dll");
                if (!File.Exists(dst)) {
                    string tmp = dst + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try {
                        using (var f = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) res.CopyTo(f);
                        try { File.Move(tmp, dst); } catch (IOException) { if (!File.Exists(dst)) throw; }
                    } finally { if (File.Exists(tmp)) File.Delete(tmp); }
                }
                DirectoryPath = dir;
                AddDllDirectory(dir);
                const uint dllLoadDir = 0x100, system32 = 0x800;
                if (LoadLibraryExW(dst, IntPtr.Zero, dllLoadDir | system32) == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                LoadedCoreDigest = "";
                return;
            }
        }
        throw new FileNotFoundException("未找到原生 Azahar 组件目录（组件\\Azahar\\azahar.exe 与 libzstd.dll）。请确认已完整解压。");
    }
}
