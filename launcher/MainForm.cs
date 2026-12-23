using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Program
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main()
    {
        // Không khai báo DPI thì Windows phóng to bitmap ở màn hình 125%+, gây mờ.
        try { SetProcessDPIAware(); } catch (Exception) { }
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) Ui.K = g.DpiX / 96f;
        try { Application.Run(new MainForm()); }
        catch (Exception ex) { MessageBox.Show(ex.ToString(), "WS Launcher - lỗi khởi động"); }
    }
}

// Hệ thiết kế (xem THIET_KE.md). Khung và chữ nhân cùng hệ số K, nên chữ không bao giờ to hơn khung.
static class Ui
{
    public static float K = 1f;

    public static readonly Color Ink = Color.FromArgb(8, 11, 18);
    public static readonly Color Text = Color.FromArgb(243, 246, 251);
    public static readonly Color Muted = Color.FromArgb(180, 193, 211);
    public static readonly Color Blade = Color.FromArgb(191, 227, 250);
    public static readonly Color Gold = Color.FromArgb(236, 188, 92);
    public static readonly Color Error = Color.FromArgb(255, 138, 138);

    public static int Px(float v) { return (int)Math.Round(v * K); }
    public static Rectangle Box(float x, float y, float w, float h) { return new Rectangle(Px(x), Px(y), Px(w), Px(h)); }
    public static Font Font(string family, float px, FontStyle style = FontStyle.Regular) { return new Font(family, px * K, style, GraphicsUnit.Pixel); }

    public static readonly TextFormatFlags Line = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
    public static readonly TextFormatFlags Wrap = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Image Resource(string name)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var img = Image.FromStream(s)) return new Bitmap(img);
    }
}

public enum BtnKind { Blade, Gold, Link, Close, Minimize }

// Nút vẽ tay: chuột, Tab, Enter, Space, có viền focus.
public sealed class Btn : Control, IButtonControl
{
    readonly BtnKind kind;
    bool hover, down;

    public Btn(BtnKind kind, string text, EventHandler click)
    {
        this.kind = kind;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        Font = kind == BtnKind.Blade ? Ui.Font("Segoe UI", 17, FontStyle.Bold) : Ui.Font("Segoe UI Semibold", 14);
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
        Text = text;
        Click += click;
    }

    public DialogResult DialogResult { get; set; }
    public void NotifyDefault(bool value) { }
    public void PerformClick() { if (Enabled && Visible) OnClick(EventArgs.Empty); }

    public int TextWidth { get { return TextRenderer.MeasureText(Text, Font, Size.Empty, Ui.Line).Width; } }

    protected override void OnTextChanged(EventArgs e) { AccessibleName = Text; Invalidate(); base.OnTextChanged(e); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Focus(); Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space) { PerformClick(); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var form = (MainForm)Parent;
        g.DrawImageUnscaled(form.Backdrop, -Left, -Top);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1.5f, 1.5f, Width - 3, Height - 3);
        float radius = Ui.Px(6);

        if (kind == BtnKind.Blade || kind == BtnKind.Gold)
        {
            var c = kind == BtnKind.Blade ? Ui.Blade : Ui.Gold;
            if (down) c = ControlPaint.Dark(c, 0.02f);
            else if (hover) c = ControlPaint.Light(c, 0.6f);
            using (var path = Ui.Round(r, radius))
            using (var b = new SolidBrush(c)) g.FillPath(b, path);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Ui.Ink, Ui.Line | TextFormatFlags.HorizontalCenter);
        }
        else if (kind == BtnKind.Link)
        {
            if (hover) using (var path = Ui.Round(r, radius)) using (var b = new SolidBrush(Color.FromArgb(down ? 50 : 30, 255, 255, 255))) g.FillPath(b, path);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, hover ? Ui.Text : Ui.Blade, Ui.Line | TextFormatFlags.HorizontalCenter);
        }
        else
        {
            if (hover) using (var path = Ui.Round(r, radius)) using (var b = new SolidBrush(kind == BtnKind.Close ? Color.FromArgb(200, 50, 60) : Color.FromArgb(40, 255, 255, 255))) g.FillPath(b, path);
            float cx = Width / 2f, cy = Height / 2f, a = Ui.Px(5);
            using (var pen = new Pen(Ui.Text, Math.Max(1.4f, 1.4f * Ui.K)))
            {
                if (kind == BtnKind.Minimize) g.DrawLine(pen, cx - a, cy, cx + a, cy);
                else { g.DrawLine(pen, cx - a, cy - a, cx + a, cy + a); g.DrawLine(pen, cx - a, cy + a, cx + a, cy - a); }
            }
        }

        if (Focused && ShowFocusCues)
            using (var path = Ui.Round(r, radius)) using (var pen = new Pen(Ui.Text, 2f)) g.DrawPath(pen, path);
    }
}

public sealed class MainForm : Form
{
    enum State { Searching, NoGame, Ready, Update, Installed, Working, Error, Donate }

    const int W = 880, H = 520, X = 40;
    const string BankName = "VietinBank", AccountName = "NGUYEN VO THANH BAO", AccountNo = "109874900994";

    readonly Image art = Ui.Resource("WSLauncher.bg.png"), qr = Ui.Resource("WSLauncher.donate_qr.png");
    readonly Font brandFont = Ui.Font("Palatino Linotype", 24, FontStyle.Bold), headFont = Ui.Font("Palatino Linotype", 36, FontStyle.Bold);
    readonly Font bodyFont = Ui.Font("Segoe UI", 16), smallFont = Ui.Font("Segoe UI", 13), valueFont = Ui.Font("Segoe UI Semibold", 19);

    readonly Btn primary, secondary, donate, back, copy, folder, reinstall, remove, close, minimize;
    readonly Timer sweep = new Timer { Interval = 30 };
    readonly Manifest embedded = Updater.Embedded();

    State state = State.Searching, beforeDonate;
    Manifest online;
    string gameDir, installed, body = "", notice = "";
    int percent = -1; // -1: chưa biết tiến độ, thanh chạy qua lại.
    float phase;

    // Toàn bộ phần tĩnh vẽ sẵn vào đây. Nút lấy lại đúng mảng nền phía dưới nó.
    internal Bitmap Backdrop;

    Manifest Newest { get { return online != null && Updater.IsNewer(online.Ver, embedded.Ver) ? online : embedded; } }

    public MainForm()
    {
        Text = "WS Launcher";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(Ui.Px(W), Ui.Px(H));
        BackColor = Ui.Ink;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

        primary = Add(BtnKind.Blade, "", delegate { OnPrimary(); });
        secondary = Add(BtnKind.Link, "", delegate { if (state == State.Update) Play(); else ChooseGame(); });
        folder = Add(BtnKind.Link, "Đổi thư mục", delegate { ChooseGame(); });
        reinstall = Add(BtnKind.Link, "Cài lại", delegate { Install(); });
        remove = Add(BtnKind.Link, "Gỡ Việt hóa", delegate { RemovePatch(); });
        copy = Add(BtnKind.Gold, "Sao chép số tài khoản", delegate { CopyAccount(); });
        back = Add(BtnKind.Link, "Quay lại", delegate { Show(beforeDonate); });
        donate = Add(BtnKind.Gold, "Ủng hộ tác giả", delegate { beforeDonate = state; Show(State.Donate); });
        minimize = Add(BtnKind.Minimize, "Thu nhỏ", delegate { WindowState = FormWindowState.Minimized; });
        close = Add(BtnKind.Close, "Đóng", delegate { Close(); });

        donate.Bounds = Ui.Box(616, 14, 152, 40);
        minimize.Bounds = Ui.Box(780, 14, 40, 40);
        close.Bounds = Ui.Box(824, 14, 40, 40);
        copy.Bounds = Ui.Box(372, 396, 232, 48);
        back.Bounds = Ui.Box(616, 396, 100, 48);

        sweep.Tick += delegate { phase = (phase + 0.018f) % 1f; Invalidate(BarArea()); };
        Show(State.Searching);
    }

    Btn Add(BtnKind kind, string text, EventHandler click)
    {
        var b = new Btn(kind, text, click);
        Controls.Add(b);
        return b;
    }

    // ---- Luồng ----

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // Dò game và hỏi mạng chạy song song. Có game là hiện ngay, không chờ mạng.
        var net = Task.Run(() => Updater.FetchManifest());
        gameDir = await Task.Run(() =>
        {
            var dir = Updater.FindGame();
            try { if (dir != null) Updater.InstalledVersion(dir); } catch (IOException) { } // Băm sẵn ở nền cho cửa sổ khỏi khựng.
            return dir;
        });
        if (gameDir != null) Remember(gameDir);
        if (state == State.Searching || state == State.Donate) Evaluate();
        online = await net;
        if (state == State.Ready || state == State.Installed || state == State.Update || state == State.Donate) Evaluate();
    }

    // Quay lại cửa sổ thì đọc lại trạng thái thật, vì file có thể đã đổi ở ngoài.
    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (state == State.Ready || state == State.Installed || state == State.Update) Evaluate();
    }

    void Remember(string dir)
    {
        gameDir = dir;
        try { Updater.WriteConfig("gamedir", dir); } catch (Exception) { } // Không lưu được thì lần sau dò lại.
    }

    // Suy ra trạng thái từ chính thư mục game.
    void Evaluate()
    {
        State s;
        if (!Updater.LooksLikeGameDir(gameDir)) s = State.NoGame;
        else
        {
            try { installed = Updater.InstalledVersion(gameDir, embedded, online); }
            catch (IOException) { installed = ""; } // Game đang giữ file.
            if (installed == null) s = State.Ready;
            else s = Updater.IsNewer(Newest.Ver, installed) ? State.Update : State.Installed;
        }
        if (state == State.Donate) beforeDonate = s;
        else if (s != state || s != State.NoGame) Show(s);
    }

    void OnPrimary()
    {
        if (state == State.NoGame) ChooseGame();
        else if (state == State.Installed) Play();
        else Install();
    }

    void ChooseGame()
    {
        using (var dlg = new OpenFileDialog())
        {
            dlg.Title = "Chọn file JH.exe trong thư mục Wandering Sword";
            dlg.Filter = "Wandering Sword (JH.exe)|JH*.exe";
            if (gameDir != null) dlg.InitialDirectory = gameDir;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var dir = Updater.ResolveGameDir(Path.GetDirectoryName(dlg.FileName));
            if (dir == null) { Notice("File này không nằm trong thư mục Wandering Sword. Hãy chọn lại."); return; }
            Remember(dir);
        }
        notice = "";
        Evaluate();
    }

    void Play()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Path.Combine(gameDir, "JH.exe")) { WorkingDirectory = gameDir });
            WindowState = FormWindowState.Minimized;
        }
        catch (Exception ex) { Notice("Không mở được game: " + ex.Message); }
    }

    async void Install()
    {
        if (!Updater.LooksLikeGameDir(gameDir)) { Show(State.NoGame); return; }
        if (Updater.IsGameRunning()) { Notice("Game đang mở. Hãy tắt game rồi bấm lại."); return; }

        var target = Newest;
        var progress = new Progress<int>(p => { if (state == State.Working && p != percent) { percent = p; Invalidate(); } });
        percent = -1;
        Show(State.Working);
        try
        {
            var ver = await Task.Run(() =>
            {
                string work = Path.Combine(Updater.ConfigDir, "work"), ready = null;
                var used = target;
                if (target != embedded)
                {
                    try { ready = Updater.Download(target, work, p => ((IProgress<int>)progress).Report(p)); }
                    // Tải lỗi thì dùng bản trong exe, trừ khi máy đã có bản bằng hoặc mới hơn.
                    catch (Exception) { if (!string.IsNullOrEmpty(installed) && !Updater.IsNewer(embedded.Ver, installed)) throw; }
                }
                if (ready == null) { ready = Updater.ExtractEmbedded(work); used = embedded; }
                Updater.Install(ready, gameDir);
                Updater.InstalledVersion(gameDir);
                File.Delete(ready);
                Updater.WriteConfig("installed", used.Ver);
                Updater.WriteConfig("sha", used.Sha256);
                return used.Ver;
            });
            notice = "";
            state = State.Ready;
            Evaluate();
        }
        catch (Exception ex)
        {
            body = Explain(ex);
            Show(State.Error);
        }
    }

    void RemovePatch()
    {
        if (Updater.IsGameRunning()) { Notice("Game đang mở. Hãy tắt game rồi bấm lại."); return; }
        try { Updater.Uninstall(gameDir); notice = "Đã gỡ Việt hóa, game trở về bản gốc."; }
        catch (Exception ex) { notice = Explain(ex); }
        Evaluate();
    }

    static string Explain(Exception ex)
    {
        if (ex is UnauthorizedAccessException) return "Windows không cho ghi vào thư mục game. Hãy đóng trình này, bấm chuột phải vào nó và chọn Run as administrator.";
        if (ex is WebException) return "Mạng bị ngắt khi đang tải. Hãy kiểm tra mạng rồi thử lại.";
        return ex.Message;
    }

    async void CopyAccount()
    {
        try { Clipboard.SetText(AccountNo); copy.Text = "Đã sao chép"; }
        catch (ExternalException) { copy.Text = "Chưa sao chép được"; } // Ứng dụng khác đang giữ clipboard.
        await Task.Delay(2000);
        copy.Text = "Sao chép số tài khoản";
    }

    void Notice(string text) { notice = text; Rebuild(); }

    // ---- Trình bày ----

    void Show(State s)
    {
        if (s == State.Working || s == State.Donate || s == State.Error) notice = "";
        state = s;
        bool hasGame = gameDir != null;
        bool on = s == State.Installed || s == State.Update;

        primary.Text = s == State.NoGame ? "Chọn file JH.exe" : s == State.Ready ? "Cài Việt hóa" : s == State.Update ? "Cập nhật" : s == State.Installed ? "Vào game" : "Thử lại";
        secondary.Text = s == State.Update ? "Vào game" : "Đổi thư mục";
        primary.Visible = s != State.Searching && s != State.Working && s != State.Donate;
        secondary.Visible = s == State.Update || s == State.Error;
        reinstall.Visible = s == State.Installed;
        remove.Visible = on;
        folder.Visible = s == State.Ready || on;
        donate.Visible = s != State.Donate;
        copy.Visible = back.Visible = s == State.Donate;

        primary.Bounds = Ui.Box(X, 372, 220, 52);
        secondary.Bounds = new Rectangle(Ui.Px(X + 232), Ui.Px(372), secondary.TextWidth + Ui.Px(28), Ui.Px(52));
        int right = Ui.Px(W - 28);
        foreach (var b in new[] { remove, reinstall, folder })
        {
            if (b == remove ? !on : b == reinstall ? s != State.Installed : false) continue;
            int w = b.TextWidth + Ui.Px(24);
            right -= w;
            b.Bounds = new Rectangle(right, Ui.Px(H - 50), w, Ui.Px(40));
        }

        AcceptButton = s == State.Donate ? copy : primary;
        sweep.Enabled = s == State.Searching || s == State.Working;
        Rebuild();
        if (s == State.Donate) copy.Focus(); else if (primary.Visible) primary.Focus();
    }

    string Headline()
    {
        switch (state)
        {
            case State.Searching: return "Đang tìm game";
            case State.NoGame: return "Chưa tìm thấy game";
            case State.Ready: return "Sẵn sàng cài Việt hóa";
            case State.Update: return "Có bản Việt hóa mới";
            case State.Installed: return "Đã cài Việt hóa";
            case State.Working: return "Đang cài Việt hóa";
            case State.Error: return "Chưa cài được";
            default: return "Ủng hộ tác giả";
        }
    }

    string Body()
    {
        switch (state)
        {
            case State.Searching: return "Đang tìm Wandering Sword trên máy của bạn.";
            case State.NoGame: return "Hãy chọn file JH.exe trong thư mục cài Wandering Sword.";
            case State.Ready:
                return Updater.IsKnownBuild(gameDir)
                    ? "Đã tìm thấy game. Gỡ lúc nào cũng được, game trở về như cũ."
                    : "Bản game này khác bản đã thử (1.24.32), nên có thể còn vài dòng chưa dịch.";
            case State.Update: return "Bản " + Newest.Ver + ". " + Newest.Notes;
            case State.Installed: return "Phiên bản " + installed + ". Trong game, vào Settings, mục Language và chọn Tiếng Việt.";
            case State.Working: return "Đừng mở game cho đến khi cài xong.";
            case State.Error: return body;
            default: return "Bản Việt hóa này miễn phí. Nếu bạn thấy hữu ích, một lần ủng hộ nhỏ sẽ giúp mình làm tiếp.";
        }
    }

    void Rebuild()
    {
        // Không dùng ClientSize: khi cửa sổ thu nhỏ nó bằng 0.
        var bmp = new Bitmap(Ui.Px(W), Ui.Px(H), PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            PaintArt(g, bmp.Size);
            if (state == State.Donate) PaintDonate(g); else PaintStatus(g);
        }
        var old = Backdrop;
        Backdrop = bmp;
        if (old != null) old.Dispose();
        AccessibleDescription = Headline() + ". " + Body() + " " + notice;
        Invalidate(true);
    }

    void PaintArt(Graphics g, Size size)
    {
        float k = Math.Max((float)size.Width / art.Width, (float)size.Height / art.Height);
        float w = art.Width * k, h = art.Height * k;
        g.DrawImage(art, (size.Width - w) / 2f, (size.Height - h) / 2f, w, h);
        var all = new Rectangle(Point.Empty, size);
        if (state == State.Donate)
        {
            using (var b = new SolidBrush(Color.FromArgb(226, Ui.Ink))) g.FillRectangle(b, all);
            return;
        }
        Shade(g, all, 0f, new[] { 0f, 0.42f, 0.72f, 1f }, new[] { 215, 175, 0, 0 });
        Shade(g, all, 90f, new[] { 0f, 0.2f, 0.62f, 0.9f, 1f }, new[] { 120, 0, 0, 225, 235 });
    }

    // Gradient phủ cả khung, không có mép cứng nên không sinh vạch ngang.
    static void Shade(Graphics g, Rectangle r, float angle, float[] pos, int[] alpha)
    {
        using (var b = new LinearGradientBrush(r, Color.Black, Color.Black, angle))
        {
            b.InterpolationColors = new ColorBlend { Positions = pos, Colors = Array.ConvertAll(alpha, a => Color.FromArgb(a, Ui.Ink)) };
            g.FillRectangle(b, r);
        }
    }

    void PaintStatus(Graphics g)
    {
        TextRenderer.DrawText(g, "Wandering Sword", brandFont, Ui.Box(X, 24, 360, 34), Ui.Text, Ui.Line);
        TextRenderer.DrawText(g, "Bản Việt hóa", smallFont, Ui.Box(X, 58, 360, 20), Ui.Muted, Ui.Line);

        TextRenderer.DrawText(g, Headline(), headFont, Ui.Box(X, 232, 470, 50), state == State.Error ? Ui.Error : Ui.Text, Ui.Line);
        TextRenderer.DrawText(g, Body(), bodyFont, Ui.Box(X, 288, 420, 72), Ui.Muted, Ui.Wrap | TextFormatFlags.EndEllipsis);
        if (notice != "")
            TextRenderer.DrawText(g, notice, smallFont, Ui.Box(X, 430, 470, 24), Ui.Gold, Ui.Line | TextFormatFlags.EndEllipsis);

        if (gameDir != null && state != State.NoGame)
        {
            int stop = folder.Left;
            var r = new Rectangle(Ui.Px(X), Ui.Px(H - 50), stop - Ui.Px(X + 16), Ui.Px(40));
            TextRenderer.DrawText(g, gameDir, smallFont, r, Ui.Muted, Ui.Line | TextFormatFlags.PathEllipsis);
        }
    }

    void PaintDonate(Graphics g)
    {
        TextRenderer.DrawText(g, Headline(), headFont, Ui.Box(X, 40, 560, 50), Ui.Gold, Ui.Line);
        TextRenderer.DrawText(g, Body(), bodyFont, Ui.Box(X, 98, 780, 52), Ui.Muted, Ui.Wrap);

        var card = Ui.Box(X, 164, 296, 296);
        using (var path = Ui.Round(card, Ui.Px(10))) using (var b = new SolidBrush(Color.White)) g.FillPath(b, path);
        card.Inflate(-Ui.Px(12), -Ui.Px(12));
        float k = Math.Min((float)card.Width / qr.Width, (float)card.Height / qr.Height);
        g.DrawImage(qr, card.X + (card.Width - qr.Width * k) / 2, card.Y + (card.Height - qr.Height * k) / 2, qr.Width * k, qr.Height * k);

        float y = 168;
        foreach (var f in new[] { new[] { "Ngân hàng", BankName }, new[] { "Chủ tài khoản", AccountName }, new[] { "Số tài khoản", AccountNo } })
        {
            TextRenderer.DrawText(g, f[0], smallFont, Ui.Box(372, y, 440, 20), Ui.Muted, Ui.Line);
            TextRenderer.DrawText(g, f[1], valueFont, Ui.Box(372, y + 21, 440, 30), Ui.Text, Ui.Line);
            y += 70;
        }
        TextRenderer.DrawText(g, "Mở app ngân hàng và quét mã QR, hoặc sao chép số tài khoản.", smallFont, Ui.Box(X, 474, 640, 22), Ui.Muted, Ui.Line);
    }

    static Rectangle BarArea() { return Ui.Box(X, 386, 420, 40); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImageUnscaled(Backdrop, 0, 0);
        if (state != State.Searching && state != State.Working) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = (RectangleF)Ui.Box(X, 388, 420, 6);
        using (var path = Ui.Round(track, track.Height / 2)) using (var b = new SolidBrush(Color.FromArgb(60, 255, 255, 255))) g.FillPath(b, path);
        RectangleF fill = track;
        if (percent < 0 || state == State.Searching)
        {
            fill.Width = track.Width * 0.3f;
            fill.X += (track.Width - fill.Width) * (0.5f - 0.5f * (float)Math.Cos(phase * 2 * Math.PI));
        }
        else
        {
            fill.Width = Math.Max(track.Height, track.Width * percent / 100f);
            TextRenderer.DrawText(g, "Đang tải " + percent + "%", smallFont, Ui.Box(X, 402, 420, 22), Ui.Muted, Ui.Line);
        }
        using (var path = Ui.Round(fill, fill.Height / 2)) using (var b = new SolidBrush(Ui.Blade)) g.FillPath(b, path);
    }

    // ---- Cửa sổ ----

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape && state == State.Donate) { Show(beforeDonate); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Đang ghi file mà đóng thì phải làm lại từ đầu, nên giữ cửa sổ đến khi xong.
        if (state == State.Working && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        base.OnFormClosing(e);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.Style |= 0x20000;       // WS_MINIMIZEBOX: bấm icon ở thanh tác vụ để thu nhỏ.
            p.ClassStyle |= 0x20000;  // CS_DROPSHADOW
            return p;
        }
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2;
        try { DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch (Exception) { } // Bo góc, chỉ Windows 11.
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x84 && (int)m.Result == 1) m.Result = (IntPtr)2; // Kéo cửa sổ ở mọi chỗ trống.
    }
}
