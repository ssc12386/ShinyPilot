// Only the integrated desktop bundle embeds Pilot.inventory. The host still
// verifies the full assembly before invoking Launcher.Ready or Prepare.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

internal static class DesktopAssets {
    const string IndexName = ".pilot-assets-v1";
    const int Magic = 0x31413350;
    const int Header = 12, Trailer = 32, RecordSize = 72;

    sealed class Entry {
        internal string Name;
        internal byte[] Sha;
        internal bool Reused;
    }

    // No filenames, user paths, preferences, saves or RAM state are stored.
    // The index is only an accelerator. The name and expected content always
    // come from the embedded catalog whose digest is the existing build id.
    sealed class Known {
        internal long Id, Created, Written, Changed, Size;
        internal byte[] Sha;
        internal bool Same(long created, long written, long changed, long size) {
            return Id != 0 && Changed != 0 && Created == created && Written == written &&
                Changed == changed && Size == size;
        }
    }

    static bool Equal(byte[] a, byte[] b) {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    static int Digit(char c) {
        if (c >= '0' && c <= '9') return c - '0';
        if (c >= 'a' && c <= 'f') return c - 'a' + 10;
        throw new InvalidDataException("Pilot.inventory");
    }

    static Entry[] Catalog(string build) {
        byte[] bytes;
        using (Stream s = typeof(DesktopAssets).Assembly.GetManifestResourceStream("Pilot.inventory"))
        using (var reader = new BinaryReader(s)) {
            if (s.Length <= 0 || s.Length > 4194304) throw new InvalidDataException("Pilot.inventory");
            bytes = reader.ReadBytes((int)s.Length);
        }
        using (var sha = new SHA256Cng()) {
            string actual = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            if (!String.Equals(actual, build, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Pilot.inventory");
        }
        var items = new List<Entry>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var reader = new StringReader(new UTF8Encoding(false, true).GetString(bytes))) {
            string line;
            while ((line = reader.ReadLine()) != null) {
                if (line.Length < 67 || line[64] != ' ' || line[65] != ' ') throw new InvalidDataException("Pilot.inventory");
                string name = line.Substring(66);
                if (name.IndexOfAny(new[] { ':', '\\', '\0' }) >= 0 || !paths.Add(name))
                    throw new InvalidDataException(name);
                foreach (string part in name.Split('/'))
                    if (part.Length == 0 || part == ".." || part == "." || part.EndsWith(" ") || part.EndsWith("."))
                        throw new InvalidDataException(name);
                var hash = new byte[32];
                for (int i = 0; i < hash.Length; i++)
                    hash[i] = (byte)(16 * Digit(line[i*2]) + Digit(line[i*2+1]));
                items.Add(new Entry { Name = name, Sha = hash });
            }
        }
        if (items.Count == 0) throw new InvalidDataException("Pilot.inventory");
        return items.ToArray();
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFileW(string path, int access, int share, IntPtr sa, int mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetVolumeInformationByHandleW(SafeFileHandle h, IntPtr label, int n, out uint serial,
        out uint max, out uint flags, StringBuilder fs, int size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandleEx(SafeFileHandle h, int kind, byte[] buffer, int size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle h, byte[] buffer);

    static SafeFileHandle Folder(string path) {
        // FILE_LIST_DIRECTORY, FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT
        return CreateFileW(path, 1, 7, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero);
    }

    static uint Volume(string root) {
        if (root.StartsWith(@"\\", StringComparison.Ordinal)) return 0;
        using (var h = Folder(root)) {
            var fs = new StringBuilder(32);
            uint serial, max, flags;
            if (h.IsInvalid || !GetVolumeInformationByHandleW(h, IntPtr.Zero, 0, out serial, out max, out flags, fs, fs.Capacity)
                || fs.ToString() != "NTFS") return 0;
            return serial;
        }
    }

    static Known Capture(SafeFileHandle h, byte[] sha, uint volume) {
        // BY_HANDLE_FILE_INFORMATION, FILE_BASIC_INFO. No sharing with writers
        // between hashing the open handle and recording its NTFS identity.
        var info = new byte[52];
        var basic = new byte[40];
        if (!GetFileInformationByHandle(h, info) || !GetFileInformationByHandleEx(h, 0, basic, basic.Length) ||
            (BitConverter.ToUInt32(info, 0) & 0x410) != 0 || BitConverter.ToUInt32(info, 28) != volume ||
            BitConverter.ToUInt32(info, 40) != 1) return null;
        return new Known {
            Id = ((long)BitConverter.ToUInt32(info, 44) << 32) | BitConverter.ToUInt32(info, 48),
            Size = ((long)BitConverter.ToUInt32(info, 32) << 32) | BitConverter.ToUInt32(info, 36),
            Created = BitConverter.ToInt64(basic, 0), Written = BitConverter.ToInt64(basic, 16),
            Changed = BitConverter.ToInt64(basic, 24), Sha = sha
        };
    }

    static Dictionary<long,Known> ReadIndex(string root, uint volume) {
        var result = new Dictionary<long,Known>();
        if (volume == 0) return result;
        string path = Path.Combine(root, IndexName);
        try {
            var file = new FileInfo(path);
            if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 ||
                file.Length < Header + Trailer || file.Length > 4194304) return result;
            byte[] bytes;
            using (var s = file.OpenRead())
            using (var input = new BinaryReader(s)) {
                if (s.Length != file.Length) return result;
                bytes = input.ReadBytes((int)s.Length);
            }
            using (var r = new BinaryReader(new MemoryStream(bytes, false))) {
                if (r.ReadInt32() != Magic || r.ReadUInt32() != volume) return result;
                int count = r.ReadInt32();
                if (count <= 0 || Header + (long)count * RecordSize + Trailer != bytes.Length) return result;
                using (var sha = new SHA256Cng()) {
                    var hash = sha.ComputeHash(bytes, 0, bytes.Length - Trailer);
                    for (int i = 0; i < Trailer; ++i)
                        if (hash[i] != bytes[bytes.Length - Trailer + i]) return result;
                }
                for (int i = 0; i < count; i++) {
                    var k = new Known { Id = r.ReadInt64(), Created = r.ReadInt64(), Written = r.ReadInt64(),
                        Changed = r.ReadInt64(), Size = r.ReadInt64(), Sha = r.ReadBytes(32) };
                    result[k.Id] = k;
                }
            }
        } catch (IOException) { result.Clear(); }
        return result;
    }

    static void WriteIndex(string root, uint serial, List<Known> records) {
        if (serial == 0 || records.Count == 0) return;
        using (var bytes = new MemoryStream(Header + RecordSize * records.Count + Trailer))
        using (var w = new BinaryWriter(bytes)) {
            w.Write(Magic);
            w.Write(serial);
            w.Write(records.Count);
            foreach (var k in records) {
                w.Write(k.Id); w.Write(k.Created); w.Write(k.Written); w.Write(k.Changed); w.Write(k.Size);
                w.Write(k.Sha);
            }
            using (var sha = new SHA256Cng()) w.Write(sha.ComputeHash(bytes.GetBuffer(), 0, (int)bytes.Length));
            AtomicBytes(root, IndexName, bytes.ToArray());
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool MoveFileExW(string from, string to, int flags);

    static void Replace(string temp, string path) {
        // Same volume only. ReplaceFile creates ~RF*.TMP files which can be
        // left behind if the process exits mid-commit. A single rename keeps
        // either the previous complete record or the new complete record.
        if (!MoveFileExW(temp, path, 1))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }

    // A single private, deterministic staging name per purpose. Even if the
    // process exits between CreateNew and Replace, the next pass can recover.
    static void AtomicBytes(string root, string name, byte[] contents) {
        string target = Path.Combine(root, name), temp = Path.Combine(root, ".pilot-swap.p3new");
        File.Delete(temp);
        using (var f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            f.Write(contents, 0, contents.Length);
        Replace(temp, target);
    }

    static void CheckFolder(string folder, HashSet<string> checkedPaths, string root) {
        if (!checkedPaths.Add(folder)) return;
        if (folder != root) CheckFolder(Path.GetDirectoryName(folder), checkedPaths, root);
        if (Directory.Exists(folder) && (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Cannot install static files through a redirected folder: " + folder);
    }

    // Enumerate *only* directories containing members of the signed-off
    // catalog. Unlisted names never enter the index. A change of file id,
    // size, creation, last-write or NTFS change time forces a content hash.
    // Unsupported filesystems take the ordinary full verification path.
    static void Observe(string path, Dictionary<string,Entry> files, Dictionary<long,Known> known,
                        List<Known> verified, byte[] buffer) {
        using (var folder = Folder(path)) {
            if (folder.IsInvalid) return;
            // FileIdBothDirectoryInfo. Layout is the Win32 ABI (not IntPtr).
            while (GetFileInformationByHandleEx(folder, 10, buffer, buffer.Length)) {
                int pos = 0;
                while (true) {
                    int next = BitConverter.ToInt32(buffer, pos);
                    int chars = BitConverter.ToInt32(buffer, pos + 60);
                    if (chars < 0 || (chars & 1) != 0 || chars > buffer.Length - pos - 104) return;
                    long id = BitConverter.ToInt64(buffer, pos + 96);
                    Known k;
                    if ((BitConverter.ToInt32(buffer, pos + 56) & 0x410) == 0 &&
                        known.TryGetValue(id, out k) &&
                        k.Same(BitConverter.ToInt64(buffer, pos+8), BitConverter.ToInt64(buffer, pos+24),
                               BitConverter.ToInt64(buffer, pos+32), BitConverter.ToInt64(buffer, pos+40))) {
                        Entry item;
                        if (files.TryGetValue(Encoding.Unicode.GetString(buffer, pos+104, chars), out item) &&
                            !item.Reused && Equal(k.Sha, item.Sha)) {
                            item.Reused = true;
                            verified.Add(k);
                        }
                    }
                    if (next < 104 + chars || next > buffer.Length - pos - 104) break;
                    pos += next;
                }
            }
        }
    }

    sealed class Plan {
        internal readonly Entry[] Items;
        internal readonly List<Known> Verified = new List<Known>();
        internal readonly uint Serial;

        internal Plan(string root, string build) {
            Items = Catalog(build);
            var dirs = new Dictionary<string,Dictionary<string,Entry>>(StringComparer.OrdinalIgnoreCase);
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in Items) {
                int cut = item.Name.LastIndexOf('/');
                string folder = cut < 0 ? root : Path.Combine(root, item.Name.Substring(0,cut).Replace('/', '\\'));
                Dictionary<string,Entry> bucket;
                if (!dirs.TryGetValue(folder, out bucket)) {
                    CheckFolder(folder, visited, root);
                    dirs[folder] = bucket = new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
                }
                bucket.Add(item.Name.Substring(cut+1), item);
            }
            Serial = Volume(root);
            var known = ReadIndex(root, Serial);
            if (known.Count == 0) return;
            byte[] buffer = new byte[32768];
            foreach (var pair in dirs) Observe(pair.Key, pair.Value, known, Verified, buffer);
        }
    }

    static bool CheckFile(string path, Entry item, Plan plan, HashAlgorithm sha) {
        if (!File.Exists(path)) return false;
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException(item.Name);
        using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, FileOptions.SequentialScan)) {
            if (!Equal(sha.ComputeHash(input), item.Sha)) return false;
            if (plan.Serial != 0) {
                var k = Capture(input.SafeFileHandle, item.Sha, plan.Serial);
                if (k != null) plan.Verified.Add(k);
            }
        }
        return true;
    }

    static bool RecordNew(string path, Known written, Plan plan) {
        if (written == null) return false;
        // Last-write and change times are finalized when the writer closes.
        // Recheck the already-hashed file's identity and attributes on a
        // non-following handle. If anything is inconsistent, rehash its data.
        using (var file = CreateFileW(path, 0x80, 1, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero)) {
            if (file.IsInvalid) return false;
            var k = Capture(file, written.Sha, plan.Serial);
            if (k == null || k.Id != written.Id || k.Created != written.Created ||
                k.Size != written.Size || k.Changed == 0) return false;
            plan.Verified.Add(k);
            return true;
        }
    }

    internal static bool Ready(string root, string build, string previous) {
        string stamp = Path.Combine(root, ".build");
        if (!File.Exists(stamp) || new FileInfo(stamp).Length != 64) return false;
        string id = File.ReadAllText(stamp);
        if (id != build && (previous.Length != 64 || previous != id)) return false;
        var plan = new Plan(root, build);
        if (plan.Serial != 0) return plan.Verified.Count == plan.Items.Length;
        using (var sha = new SHA256Cng()) {
            foreach (var item in plan.Items)
                if (!CheckFile(Path.Combine(root, item.Name), item, plan, sha)) return false;
        }
        return true;
    }

    internal static void Prepare(string root, string build, Action<int> progress) {
        Directory.CreateDirectory(root);
        var plan = new Plan(root, build);
        File.Delete(Path.Combine(root, ".build"));
        string temp = Path.Combine(root, ".pilot-tmp.p3new");
        File.Delete(temp);
        int done = plan.Verified.Count, recent = done;
        var timer = System.Diagnostics.Stopwatch.StartNew();
        using (var sha = new SHA256Cng())
        using (var stream = typeof(DesktopAssets).Assembly.GetManifestResourceStream("Pilot.files"))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read)) {
            if (zip.Entries.Count != plan.Items.Length) throw new InvalidDataException("Pilot.files");
            // Keep one copy buffer for all entries. Per-file 128 KiB buffers
            // cost hundreds of MiB of transient allocations on a new desktop.
            byte[] buffer = new byte[65536];
            string lastFolder = null;
            foreach (var item in plan.Items) {
                if (item.Reused) continue;
                progress(100 * done / plan.Items.Length);
                string dest = Path.Combine(root, item.Name);
                var entry = zip.GetEntry(item.Name);
                if (entry == null) throw new InvalidDataException(item.Name);
                bool replace = File.Exists(dest);
                if (!replace || !CheckFile(dest, item, plan, sha)) {
                    string directory = Path.GetDirectoryName(dest);
                    if (lastFolder != directory) {
                        Directory.CreateDirectory(directory);
                        lastFolder = directory;
                    }
                    // New assets have no prior version to protect. They are
                    // created exclusively and never committed to the index
                    // until read back in full. A truncated file after exit
                    // will fail verification. Existing files always keep the
                    // atomic verified-swap path.
                    Known written = null;
                    using (var output = new FileStream(replace ? temp : dest, FileMode.CreateNew,
                             FileAccess.ReadWrite, FileShare.None, 8192)) {
                        using (var src = entry.Open()) {
                            int read;
                            while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                                output.Write(buffer, 0, read);
                        }
                        if (entry.Length != output.Length) throw new InvalidDataException(item.Name);
                        output.Position = 0;
                        if (!Equal(sha.ComputeHash(output), item.Sha)) throw new InvalidDataException(item.Name);
                        if (!replace && plan.Serial != 0) written = Capture(output.SafeFileHandle, item.Sha, plan.Serial);
                    }
                    if (replace) Replace(temp, dest);
                    if (!RecordNew(dest, written, plan) && !CheckFile(dest, item, plan, sha))
                        throw new InvalidDataException(item.Name);
                }
                done++;
                if (done - recent >= 128 || timer.ElapsedMilliseconds >= 150) {
                    WriteIndex(root, plan.Serial, plan.Verified);
                    recent = done;
                    timer.Restart();
                }
            }
        }
        if (recent != done) WriteIndex(root, plan.Serial, plan.Verified);
        AtomicBytes(root, ".build", Encoding.ASCII.GetBytes(build));
        progress(100);
    }
}
