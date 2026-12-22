using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

// Logic thuần, không đụng UI. Luồng: đọc manifest -> so phiên bản -> tải -> kiểm SHA-256 -> sao lưu -> ghi đè pak.
public sealed class Manifest
{
    public string Ver;
    public string Url;
    public string Sha256;
    public long Size;
    public string Notes;
}

public static class Updater
{
    // API GitHub thay cho raw.githubusercontent: raw có bộ đệm, API trả nội dung mới ngay sau khi push.
    public const string ManifestUrl = "https://api.github.com/repos/CongTuDanhNguoi/WS-VIETHOA/contents/launcher/manifest.txt?ref=main";
    public const string GameExe = "JH-Win64-Shipping.exe";
    public const string PakName = "Wandering_Sword-WindowsNoEditor_P.pak";
    public const string BasePakName = "Wandering_Sword-WindowsNoEditor.pak";
    public const string PaksRel = @"Wandering_Sword\Content\Paks";

    public static Manifest ParseManifest(string text)
    {
        var m = new Manifest();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line.Substring(0, eq).Trim();
            var val = line.Substring(eq + 1).Trim();
            switch (key)
            {
                case "version": m.Ver = val; break;
                case "url": m.Url = val; break;
                case "sha256": m.Sha256 = val.ToLowerInvariant(); break;
                case "size": long.TryParse(val, out m.Size); break;
                case "notes": m.Notes = val.Replace("\\n", "\r\n"); break;
            }
        }
        if (string.IsNullOrEmpty(m.Ver) || string.IsNullOrEmpty(m.Url) || string.IsNullOrEmpty(m.Sha256))
            throw new InvalidDataException("Manifest thiếu version, url hoặc sha256.");
        if (!m.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Chỉ chấp nhận đường dẫn https.");
        return m;
    }

    public static bool IsNewer(string remote, string local)
    {
        Version r, l;
        if (!Version.TryParse(remote, out r)) return false;
        if (!Version.TryParse(local, out l)) l = new Version(0, 0);
        return r > l;
    }

    public static string Sha256File(string path)
    {
        using (var sha = SHA256.Create())
        using (var fs = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
    }

    // Tải vào file tạm, kiểm hash trước khi trả đường dẫn. Hash sai thì xóa file và báo lỗi.
    public static string Download(Manifest m, string workDir, Action<int> progress)
    {
        Directory.CreateDirectory(workDir);
        var part = Path.Combine(workDir, "download.part");
        var req = (HttpWebRequest)WebRequest.Create(m.Url);
        req.UserAgent = "WSLauncher";
        using (var resp = (HttpWebResponse)req.GetResponse())
        using (var src = resp.GetResponseStream())
        using (var dst = File.Create(part))
        {
            var buf = new byte[81920];
            long total = m.Size > 0 ? m.Size : resp.ContentLength;
            long done = 0;
            int n;
            while ((n = src.Read(buf, 0, buf.Length)) > 0)
            {
                dst.Write(buf, 0, n);
                done += n;
                if (total > 0) progress((int)Math.Min(100, done * 100 / total));
            }
        }
        var hash = Sha256File(part);
        if (!string.Equals(hash, m.Sha256, StringComparison.Ordinal))
        {
            File.Delete(part);
            throw new InvalidDataException("SHA-256 không khớp, đã hủy cài đặt để giữ game an toàn.");
        }
        var ready = Path.Combine(workDir, PakName);
        File.Copy(part, ready, true);
        File.Delete(part);
        return ready;
    }

    // Lấy bản vá nhúng sẵn trong exe (xem build.ps1), ghi ra thư mục làm việc để cài.
    public static string ExtractEmbedded(string workDir)
    {
        Directory.CreateDirectory(workDir);
        var outPath = Path.Combine(workDir, PakName);
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WSLauncher.patch.pak"))
        {
            if (s == null) throw new InvalidDataException("Exe này không có bản vá nhúng sẵn.");
            using (var f = File.Create(outPath)) s.CopyTo(f);
        }
        return outPath;
    }

    public static bool IsGameRunning()
    {
        return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(GameExe)).Length > 0;
    }

    // File vá là file riêng (_P), không ghi đè file gốc của game nên không cần sao lưu.
    // Ghi ra file tạm trước, rồi thay thế: lỗi giữa chừng thì file cũ vẫn còn nguyên.
    public static void Install(string readyPak, string gameDir)
    {
        var target = TargetPath(gameDir);
        var tmp = target + ".tmp";
        File.Copy(readyPak, tmp, true);
        if (File.Exists(target)) File.Replace(tmp, target, null);
        else File.Move(tmp, target);
    }

    // Gỡ Việt hóa: xóa file vá. File gốc của game không bị chạm vào.
    public static bool Uninstall(string gameDir)
    {
        var target = TargetPath(gameDir);
        if (!File.Exists(target)) return false;
        File.Delete(target);
        return true;
    }

    static string TargetPath(string gameDir)
    {
        return Path.Combine(gameDir, PaksRel, PakName);
    }

    // Kích thước file pak gốc của bản đã thử (v1.24.32). Bản khác thì bản vá có thể thiếu dòng.
    public const long KnownBaseSize = 5954390549;

    public static bool IsKnownBuild(string gameDir)
    {
        var f = new FileInfo(Path.Combine(gameDir, PaksRel, BasePakName));
        return f.Exists && f.Length == KnownBaseSize;
    }

    // Đúng thư mục game khi có JH.exe và file pak gốc của game.
    public static bool LooksLikeGameDir(string dir)
    {
        return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "JH.exe"))
            && File.Exists(Path.Combine(dir, PaksRel, BasePakName));
    }

    // Cấu hình lưu trong %APPDATA%\WSLauncher\config.txt (key=value).
    public static string ConfigDir
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WSLauncher"); }
    }

    public static string ReadConfig(string key)
    {
        var file = Path.Combine(ConfigDir, "config.txt");
        if (!File.Exists(file)) return null;
        foreach (var line in File.ReadAllLines(file, Encoding.UTF8))
        {
            int eq = line.IndexOf('=');
            if (eq > 0 && line.Substring(0, eq).Trim() == key) return line.Substring(eq + 1).Trim();
        }
        return null;
    }

    public static void WriteConfig(string key, string value)
    {
        Directory.CreateDirectory(ConfigDir);
        var file = Path.Combine(ConfigDir, "config.txt");
        var lines = File.Exists(file) ? new System.Collections.Generic.List<string>(File.ReadAllLines(file, Encoding.UTF8)) : new System.Collections.Generic.List<string>();
        lines.RemoveAll(l => l.StartsWith(key + "=", StringComparison.Ordinal));
        lines.Add(key + "=" + value);
        File.WriteAllLines(file, lines, Encoding.UTF8);
    }
}
