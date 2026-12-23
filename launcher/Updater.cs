using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

// Logic thuần, không đụng UI. Luồng: dò game -> nhận bản đã cài -> chọn bản mới hơn (trong exe hoặc trên mạng) -> cài.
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

    // Manifest của bản vá nhúng trong exe.
    public static Manifest Embedded()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WSLauncher.manifest.txt"))
        using (var r = new StreamReader(s, Encoding.UTF8)) return ParseManifest(r.ReadToEnd());
    }

    // Trả null khi không có mạng: vẫn cài được bản nhúng.
    public static Manifest FetchManifest()
    {
        try
        {
            var req = (HttpWebRequest)WebRequest.Create(ManifestUrl);
            req.UserAgent = "WSLauncher";
            req.Accept = "application/vnd.github.raw";
            req.Timeout = req.ReadWriteTimeout = 8000;
            using (var resp = req.GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return ParseManifest(r.ReadToEnd());
        }
        catch (Exception) { return null; }
    }

    static string cacheKey, cacheHash;

    // Cửa sổ hỏi trạng thái mỗi lần được bấm vào, nên chỉ băm lại khi file đổi.
    static string CachedHash(string file)
    {
        var f = new FileInfo(file);
        var key = file + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks;
        if (key != cacheKey) { cacheHash = Sha256File(file); cacheKey = key; }
        return cacheHash;
    }

    // Phiên bản đang nằm trong thư mục game. null: chưa cài. "": có file vá nhưng không rõ bản nào.
    public static string InstalledVersion(string gameDir, params Manifest[] known)
    {
        var file = TargetPath(gameDir);
        if (!File.Exists(file)) return null;
        var hash = CachedHash(file);
        foreach (var m in known) if (m != null && m.Sha256 == hash) return m.Ver;
        return ReadConfig("sha") == hash ? ReadConfig("installed") ?? "" : "";
    }

    // Đi ngược từ một đường dẫn bất kỳ lên thư mục gốc của game.
    public static string ResolveGameDir(string path)
    {
        while (!string.IsNullOrEmpty(path))
        {
            if (LooksLikeGameDir(path)) return path;
            path = Path.GetDirectoryName(path);
        }
        return null;
    }

    // Thư mục đã lưu, thư viện Steam, rồi quét các ổ đĩa.
    public static string FindGame()
    {
        var saved = ReadConfig("gamedir");
        if (LooksLikeGameDir(saved)) return saved;
        foreach (var lib in SteamLibraries())
        {
            var hit = Scan(Path.Combine(lib, @"steamapps\common"), 1, DateTime.MaxValue);
            if (hit != null) return hit;
        }
        var deadline = DateTime.UtcNow.AddSeconds(20);
        foreach (var d in DriveInfo.GetDrives())
        {
            if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
            var hit = Scan(d.RootDirectory.FullName, 4, deadline);
            if (hit != null) return hit;
        }
        return null;
    }

    static IEnumerable<string> SteamLibraries()
    {
        var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (string.IsNullOrEmpty(steam)) yield break;
        yield return steam.Replace('/', '\\');
        var vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
        if (!File.Exists(vdf)) yield break;
        foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
            yield return m.Groups[1].Value.Replace(@"\\", @"\");
    }

    // Quét theo tầng: thư mục nông được xem trước. Thư mục không đọc được thì bỏ qua.
    internal static string Scan(string root, int depth, DateTime deadline)
    {
        var level = new List<string> { root };
        for (int i = 0; i <= depth; i++)
        {
            var next = new List<string>();
            foreach (var dir in level)
            {
                if (DateTime.UtcNow > deadline) return null;
                if (LooksLikeGameDir(dir)) return dir;
                if (i == depth) continue;
                try
                {
                    foreach (var sub in new DirectoryInfo(dir).GetDirectories())
                        if ((sub.Attributes & (FileAttributes.System | FileAttributes.ReparsePoint)) == 0
                            && !sub.Name.Equals("Windows", StringComparison.OrdinalIgnoreCase))
                            next.Add(sub.FullName);
                }
                catch (Exception) { }
            }
            level = next;
        }
        return null;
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
        using (var sha = new SHA256Cng())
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
        req.Timeout = req.ReadWriteTimeout = 20000;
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
            throw new InvalidDataException("File tải về bị lỗi. Hãy thử lại.");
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
        LanguageName.Set(ShippingExe(gameDir), true);
    }

    // Gỡ Việt hóa: xóa file vá, trả lại tên ngôn ngữ gốc trong file chạy.
    public static bool Uninstall(string gameDir)
    {
        var target = TargetPath(gameDir);
        LanguageName.Set(ShippingExe(gameDir), false);
        if (!File.Exists(target)) return false;
        File.Delete(target);
        return true;
    }

    public static string ShippingExe(string gameDir)
    {
        return Path.Combine(gameDir, @"Wandering_Sword\Binaries\Win64", GameExe);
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
        var lines = File.Exists(file) ? new List<string>(File.ReadAllLines(file, Encoding.UTF8)) : new List<string>();
        lines.RemoveAll(l => l.StartsWith(key + "=", StringComparison.Ordinal));
        lines.Add(key + "=" + value);
        File.WriteAllLines(file, lines, Encoding.UTF8);
    }
}

// Đổi mục "简体中文" trong danh sách ngôn ngữ thành "Tiếng Việt". Tên này nằm cứng trong file chạy của game.
// Chỗ cũ chỉ đủ 7 chữ, nên tên mới đặt vào phần đệm cuối .rdata và lệnh nạp chuỗi được trỏ sang đó.
public static class LanguageName
{
    static readonly byte[] Old = Encoding.Unicode.GetBytes("简体中文\0"), New = Encoding.Unicode.GetBytes("Tiếng Việt\0");

    // Trả false khi bản game này có cấu trúc khác: giữ nguyên file, chỉ là tên ngôn ngữ không đổi.
    public static bool Set(string exe, bool vietnamese)
    {
        if (!File.Exists(exe)) return false;
        var b = File.ReadAllBytes(exe);
        if (!Patch(b, vietnamese)) return false;
        var tmp = exe + ".tmp";
        File.WriteAllBytes(tmp, b);
        File.Replace(tmp, exe, null);
        return true;
    }

    // Sửa trong bộ nhớ. false: không có gì để sửa (đã đúng trạng thái, hoặc không nhận ra cấu trúc).
    internal static bool Patch(byte[] b, bool vietnamese)
    {
        int pe = BitConverter.ToInt32(b, 0x3c), opt = pe + 24, count = BitConverter.ToUInt16(b, pe + 6);
        int first = opt + BitConverter.ToUInt16(b, pe + 20), text = -1, rdata = -1;
        for (int i = 0; i < count; i++)
        {
            var name = Encoding.ASCII.GetString(b, first + 40 * i, 8).TrimEnd('\0');
            if (name == ".text") text = first + 40 * i;
            if (name == ".rdata") rdata = first + 40 * i;
        }
        if (text < 0 || rdata < 0) return false;
        int rVirtual = BitConverter.ToInt32(b, rdata + 8), rRva = BitConverter.ToInt32(b, rdata + 12);
        int rSize = BitConverter.ToInt32(b, rdata + 16), rRaw = BitConverter.ToInt32(b, rdata + 20);

        int oldAt = Find(b, Old, rRaw, rRaw + rSize);
        int newAt = rRaw + ((rVirtual + 15) & ~15); // Phần đệm nằm trong trang cuối nên vẫn được nạp vào bộ nhớ.
        if (oldAt < 0 || newAt + New.Length > rRaw + rSize) return false;
        byte[] from = vietnamese ? Old : New, to = vietnamese ? New : Old;
        int fromRva = (vietnamese ? oldAt : newAt) - rRaw + rRva, toRva = (vietnamese ? newAt : oldAt) - rRaw + rRva;
        for (int i = 0; i < New.Length; i++) if (b[newAt + i] != (vietnamese ? 0 : New[i])) return false;

        // mov edx,<số chữ> ... lea eax,[rdx+<số chữ>] ... mov r8d,<số byte>; lea rdx,[rip+<chuỗi>]
        int tRva = BitConverter.ToInt32(b, text + 12), tRaw = BitConverter.ToInt32(b, text + 20), end = tRaw + BitConverter.ToInt32(b, text + 16);
        int hit = -1;
        for (int i = tRaw + 40; i < end - 13; i++)
        {
            if (b[i] != 0x41 || b[i + 1] != 0xB8 || b[i + 2] != from.Length || b[i + 3] != 0 || b[i + 6] != 0x48 || b[i + 7] != 0x8D || b[i + 8] != 0x15) continue;
            if (i - tRaw + tRva + 13 + BitConverter.ToInt32(b, i + 9) != fromRva) continue;
            if (hit >= 0) return false;
            hit = i;
        }
        if (hit < 0) return false;
        byte n = (byte)(from.Length / 2), m = (byte)(to.Length / 2);
        int mov = Find(b, new byte[] { 0xBA, n, 0, 0, 0 }, hit - 40, hit), lea = Find(b, new byte[] { 0x8D, 0x42, n }, hit - 40, hit);
        if (mov < 0 || lea < mov) return false;

        b[mov + 1] = m;
        b[lea + 2] = m;
        b[hit + 2] = (byte)to.Length;
        BitConverter.GetBytes(toRva - (hit - tRaw + tRva + 13)).CopyTo(b, hit + 9);
        if (vietnamese) New.CopyTo(b, newAt); else Array.Clear(b, newAt, New.Length);
        return true;
    }

    static int Find(byte[] b, byte[] what, int from, int to)
    {
        for (int i = from; i <= to - what.Length; i++)
        {
            int k = 0;
            while (k < what.Length && b[i + k] == what[k]) k++;
            if (k == what.Length) return i;
        }
        return -1;
    }
}
