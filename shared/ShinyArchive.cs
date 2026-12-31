using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;

// Unified 50-per-game official hit backup ring + persistent Shiny Record archive.
// Only manages tool-generated official hit backups under ShinyArchive\Backups\<gameKey>\.
// Never touches player manual saves, exports, original saves, other games, or active snapshots.
internal static class ShinyArchive {
    internal const int MaxBackupsPerGame = 50;
    static readonly object gate = new object();

    internal sealed class ShinyEntry {
        public string Id = "";
        public string Timestamp = "";
        public string Date = "";
        public int Generation;
        public string GameKey = "";
        public string GameName = "";
        public int SpeciesId;
        public string SpeciesName = "";
        public string Nature = "";
        public string IVs = "";
        public string PID = "";
        public string EC = "";
        public string ShinyType = "闪光";
        public string ShotPath = "";
        public string BackupPath = "";
        public bool BackupExpired;

        public string DedupKey {
            get { return GameKey + "|" + SpeciesId + "|" + PID + "|" + EC + "|" + IVs + "|" + Date; }
        }
    }

    internal static string RootDir() {
        string qa = Environment.GetEnvironmentVariable("SHINYPILOT_QA_ROOT");
        string baseDir = !string.IsNullOrEmpty(qa)
            ? qa
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(baseDir, "ShinyPilotCombined", "ShinyArchive");
    }

    static string RecordsFile() { return Path.Combine(RootDir(), "shiny-records.tsv"); }
    static string ShotsDir() { return Path.Combine(RootDir(), "shots"); }
    static string BackupsDir(string gameKey) { return Path.Combine(RootDir(), "Backups", Sanitize(gameKey)); }
    static string BackupIndexFile(string gameKey) { return Path.Combine(BackupsDir(gameKey), "ring-index.txt"); }

    static string Sanitize(string s) {
        if (string.IsNullOrWhiteSpace(s)) return "UNK";
        var sb = new StringBuilder();
        foreach (char c in s)
            if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                sb.Append(c);
        return sb.Length > 0 ? sb.ToString() : "UNK";
    }

    static string Esc(string s) {
        return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
    }

    // Write an official hit backup byte-for-byte with verification, then enforce the 50-per-game FIFO ring.
    // Evicts oldest backup (#1 when #51 is verified, #2 when #52 is verified, etc.) and marks linked shiny records expired.
    internal static string SaveOfficialBackup(string gameKey, string extension, byte[] data, string tag, string activeInUsePath = null) {
        if (data == null || data.Length == 0) throw new ArgumentException("备份数据为空。");
        string safeKey = Sanitize(gameKey);
        string ext = string.IsNullOrWhiteSpace(extension) ? ".bin" : (extension.StartsWith(".") ? extension : "." + extension);
        lock (gate) {
            string dir = BackupsDir(safeKey);
            Directory.CreateDirectory(dir);
            string id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + safeKey + "-" + Sanitize(tag) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            string target = Path.Combine(dir, id + ext);
            string part = target + ".part";

            // Write and verify before committing
            using (var fs = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                fs.Write(data, 0, data.Length);
                fs.Flush(true);
            }
            byte[] readBack = File.ReadAllBytes(part);
            if (readBack.Length != data.Length) {
                try { File.Delete(part); } catch { }
                throw new IOException("正式备份回读长度不一致，已取消覆盖。");
            }
            for (int i = 0; i < data.Length; i++) {
                if (readBack[i] != data[i]) {
                    try { File.Delete(part); } catch { }
                    throw new IOException("正式备份内容校验失败，已取消覆盖。");
                }
            }
            File.Move(part, target);

            // Append to per-game ring index and evict oldest entries beyond 50
            string idxFile = BackupIndexFile(safeKey);
            var ring = File.Exists(idxFile)
                ? File.ReadAllLines(idxFile, Encoding.UTF8).Where(l => !string.IsNullOrWhiteSpace(l)).ToList()
                : new List<string>();
            ring.Add(target);

            var evicted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (ring.Count > MaxBackupsPerGame) {
                int removeAt = 0;
                // Never evict a snapshot explicitly marked as active/in-use
                while (removeAt < ring.Count - 1 && !string.IsNullOrEmpty(activeInUsePath) &&
                       string.Equals(ring[removeAt], activeInUsePath, StringComparison.OrdinalIgnoreCase))
                    removeAt++;
                string oldest = ring[removeAt];
                ring.RemoveAt(removeAt);
                // Guard: only delete files strictly inside this game's managed backup directory
                string fullDir = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string fullOld = Path.GetFullPath(oldest);
                if (fullOld.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase)) {
                    try { if (File.Exists(fullOld)) File.Delete(fullOld); } catch { }
                    evicted.Add(fullOld);
                }
            }
            AtomicWriteLines(idxFile, ring);

            if (evicted.Count > 0) MarkBackupsExpired(evicted);
            return target;
        }
    }

    // Register an already-written tool backup path (e.g., from NativeLink3DS.Backup) into the per-game 50-ring by moving/copying it into managed storage.
    internal static string AdoptOfficialBackup(string gameKey, string existingFile, string tag, string activeInUsePath = null) {
        if (string.IsNullOrWhiteSpace(existingFile) || !File.Exists(existingFile)) return "";
        byte[] data = File.ReadAllBytes(existingFile);
        string ext = Path.GetExtension(existingFile);
        string managed = SaveOfficialBackup(gameKey, ext, data, tag, activeInUsePath);
        try { File.Delete(existingFile); } catch { }
        return managed;
    }

    internal static int CountBackups(string gameKey) {
        lock (gate) {
            string idxFile = BackupIndexFile(Sanitize(gameKey));
            if (!File.Exists(idxFile)) return 0;
            return File.ReadAllLines(idxFile, Encoding.UTF8).Count(l => !string.IsNullOrWhiteSpace(l) && File.Exists(l));
        }
    }

    // Record an officially hit, verified target shiny (deduplicates if identical hit already recorded on same date).
    internal static ShinyEntry RecordShinyHit(int generation, string gameKey, string gameName,
        int speciesId, string speciesName, string nature, string ivs, uint pid, uint ec,
        string shinyType, Bitmap screenshot, string backupPath) {
        lock (gate) {
            Directory.CreateDirectory(RootDir());
            Directory.CreateDirectory(ShotsDir());
            var all = LoadRecordsInternal();
            var now = DateTime.Now;
            var entry = new ShinyEntry {
                Id = now.ToString("yyyyMMddHHmmssfff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6),
                Timestamp = now.ToString("yyyy-MM-dd HH:mm:ss"),
                Date = now.ToString("yyyy-MM-dd"),
                Generation = generation,
                GameKey = Sanitize(gameKey),
                GameName = Esc(gameName),
                SpeciesId = speciesId,
                SpeciesName = Esc(speciesName),
                Nature = Esc(nature),
                IVs = Esc(ivs),
                PID = pid.ToString("X8"),
                EC = ec == 0 ? "" : ec.ToString("X8"),
                ShinyType = string.IsNullOrWhiteSpace(shinyType) ? "闪光" : Esc(shinyType),
                BackupPath = backupPath ?? "",
                BackupExpired = string.IsNullOrWhiteSpace(backupPath) || !File.Exists(backupPath)
            };

            // Avoid duplicate count when restoring a snapshot of the same shiny
            var dup = all.FirstOrDefault(x => x.DedupKey == entry.DedupKey);
            if (dup != null) return dup;

            if (screenshot != null) {
                string shot = Path.Combine(ShotsDir(), entry.Id + ".png");
                try { screenshot.Save(shot, ImageFormat.Png); entry.ShotPath = shot; } catch { }
            }
            all.Add(entry);
            SaveRecordsInternal(all);
            return entry;
        }
    }

    internal static List<ShinyEntry> LoadRecords() {
        lock (gate) {
            var list = LoadRecordsInternal();
            foreach (var e in list) {
                if (!e.BackupExpired && (string.IsNullOrEmpty(e.BackupPath) || !File.Exists(e.BackupPath)))
                    e.BackupExpired = true;
            }
            return list;
        }
    }

    static List<ShinyEntry> LoadRecordsInternal() {
        var list = new List<ShinyEntry>();
        string file = RecordsFile();
        if (!File.Exists(file)) return list;
        try {
            foreach (var raw in File.ReadAllLines(file, Encoding.UTF8)) {
                if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("#")) continue;
                var a = raw.Split('\t');
                if (a.Length < 15) continue;
                int gen, sp;
                bool exp;
                int.TryParse(a[3], out gen);
                int.TryParse(a[6], out sp);
                bool.TryParse(a[14], out exp);
                list.Add(new ShinyEntry {
                    Id = a[0], Timestamp = a[1], Date = a[2], Generation = gen,
                    GameKey = a[4], GameName = a[5], SpeciesId = sp, SpeciesName = a[7],
                    Nature = a[8], IVs = a[9], PID = a[10], EC = a[11], ShinyType = a[12],
                    ShotPath = a[13], BackupPath = a.Length > 15 ? a[15] : "", BackupExpired = exp
                });
            }
        } catch { }
        return list;
    }

    static void SaveRecordsInternal(List<ShinyEntry> list) {
        var lines = new List<string>(list.Count + 1) {
            "#Id\tTimestamp\tDate\tGen\tGameKey\tGameName\tSpeciesId\tSpeciesName\tNature\tIVs\tPID\tEC\tShinyType\tShotPath\tBackupExpired\tBackupPath"
        };
        foreach (var e in list) {
            lines.Add(string.Join("\t", new[] {
                Esc(e.Id), Esc(e.Timestamp), Esc(e.Date), e.Generation.ToString(),
                Esc(e.GameKey), Esc(e.GameName), e.SpeciesId.ToString(), Esc(e.SpeciesName),
                Esc(e.Nature), Esc(e.IVs), Esc(e.PID), Esc(e.EC), Esc(e.ShinyType),
                Esc(e.ShotPath), e.BackupExpired.ToString(), Esc(e.BackupPath)
            }));
        }
        AtomicWriteLines(RecordsFile(), lines);
    }

    static void MarkBackupsExpired(HashSet<string> evictedFullPaths) {
        var all = LoadRecordsInternal();
        bool changed = false;
        foreach (var e in all) {
            if (!e.BackupExpired && !string.IsNullOrEmpty(e.BackupPath)) {
                string full = Path.GetFullPath(e.BackupPath);
                if (evictedFullPaths.Contains(full) || !File.Exists(full)) {
                    e.BackupExpired = true;
                    changed = true;
                }
            }
        }
        if (changed) SaveRecordsInternal(all);
    }

    static void AtomicWriteLines(string path, IEnumerable<string> lines) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllLines(tmp, lines, new UTF8Encoding(false));
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }
}
