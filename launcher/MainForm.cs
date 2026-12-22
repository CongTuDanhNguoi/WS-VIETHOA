using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try { Application.Run(new MainForm()); }
        catch (Exception ex) { MessageBox.Show(ex.ToString(), "WS Launcher - lỗi khởi động"); }
    }
}

// Nút dạng viên thuốc, vẽ tay. Nhận phím Tab, Enter, Space.
public sealed class PillButton : Control
{
    public bool Primary;
    bool hover;

    public PillButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = new Font("Segoe UI Semibold", 10f);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Enabled && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Rounded(r, Height / 2))
        {
            if (!Enabled)
            {
                using (var b = new SolidBrush(Color.FromArgb(150, 20, 26, 40))) g.FillPath(b, path);
                using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), 1f)) g.DrawPath(pen, path);
            }
            else if (Primary)
            {
                var top = hover ? Color.FromArgb(250, 216, 128) : Color.FromArgb(236, 188, 92);
                var bot = hover ? Color.FromArgb(218, 156, 66) : Color.FromArgb(192, 130, 48);
                using (var b = new LinearGradientBrush(r, top, bot, 90f)) g.FillPath(b, path);
            }
            else
            {
                using (var b = new SolidBrush(hover ? Color.FromArgb(170, 40, 50, 74) : Color.FromArgb(140, 16, 22, 36))) g.FillPath(b, path);
                using (var pen = new Pen(hover ? Color.FromArgb(236, 188, 92) : Color.FromArgb(110, 150, 170, 200), 1f)) g.DrawPath(pen, path);
            }
            if (Focused)
            {
                var fr = new Rectangle(3, 3, Width - 7, Height - 7);
                using (var p2 = Rounded(fr, (Height - 7) / 2))
                using (var pen = new Pen(Color.FromArgb(200, 250, 230, 170), 1f)) g.DrawPath(pen, p2);
            }
        }
        Color fg = !Enabled ? Color.FromArgb(120, 136, 160) : Primary ? Color.FromArgb(24, 16, 8) : Color.FromArgb(236, 240, 248);
        TextRenderer.DrawText(g, Text, Font, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    internal static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        int d = Math.Max(2, radius * 2);
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

// Thanh tiến trình: vàng sang đỏ thẫm, có viền sáng.
public sealed class GlowBar : Control
{
    int value;
    public int Value
    {
        get { return value; }
        set { this.value = Math.Max(0, Math.Min(100, value)); Invalidate(); }
    }

    public GlowBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = PillButton.Rounded(track, Height / 2))
        using (var b = new SolidBrush(Color.FromArgb(170, 12, 16, 26))) g.FillPath(b, path);
        int w = (int)Math.Round((Width - 1) * value / 100.0);
        if (w > 4)
        {
            var fill = new Rectangle(0, 0, w, Height - 1);
            using (var path = PillButton.Rounded(fill, Height / 2))
            using (var b = new LinearGradientBrush(fill, Color.FromArgb(236, 188, 92), Color.FromArgb(200, 50, 62), 0f))
                g.FillPath(b, path);
            using (var glow = new Pen(Color.FromArgb(80, 255, 230, 170), 3f)) g.DrawLine(glow, 3, 2, w - 3, 2);
        }
    }
}

public sealed class MainForm : Form
{
    const string GameTitle = "WANDERING SWORD";
    const string Subtitle = "Bản Việt hóa · Trình cập nhật tự động";

    Label subLabel, closeLabel, installedCaption, installedValue, latestCaption, latestValue, statusLabel, notesCaption, titleLabel;
    TextBox notesBox;
    GlowBar bar;
    PillButton btnUpdate, btnFolder, btnRestore;
    BackgroundWorker worker;
    Image background;
    Manifest latest;
    string gameDir;

    public MainForm()
    {
        Text = "WS Launcher";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(720, 460);
        BackColor = Color.FromArgb(10, 14, 24);
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

        background = LoadBackground();

        titleLabel = MakeLabel(GameTitle, 42, 44, 600, 50, new Font("Segoe UI Semibold", 28f), Color.FromArgb(250, 244, 232));
        subLabel = MakeLabel(Subtitle, 44, 96, 600, 24, new Font("Segoe UI", 10.5f), Color.FromArgb(176, 194, 216));
        closeLabel = MakeLabel("×", 672, 8, 36, 36, new Font("Segoe UI", 16f), Color.FromArgb(176, 194, 216));
        closeLabel.TextAlign = ContentAlignment.MiddleCenter;
        closeLabel.Cursor = Cursors.Hand;
        closeLabel.Click += delegate { Close(); };
        closeLabel.MouseEnter += delegate { closeLabel.ForeColor = Color.FromArgb(226, 84, 96); };
        closeLabel.MouseLeave += delegate { closeLabel.ForeColor = Color.FromArgb(176, 194, 216); };

        installedCaption = MakeLabel("PHIÊN BẢN ĐÃ CÀI", 42, 166, 300, 18, new Font("Segoe UI", 8.5f, FontStyle.Bold), Color.FromArgb(236, 188, 92));
        installedValue = MakeLabel("Đang đọc...", 42, 186, 300, 30, new Font("Segoe UI Semibold", 14f), Color.FromArgb(240, 244, 250));
        latestCaption = MakeLabel("MỚI NHẤT TRÊN MÁY CHỦ", 372, 166, 300, 18, new Font("Segoe UI", 8.5f, FontStyle.Bold), Color.FromArgb(236, 188, 92));
        latestValue = MakeLabel("Đang kiểm tra...", 372, 186, 300, 30, new Font("Segoe UI Semibold", 14f), Color.FromArgb(240, 244, 250));

        bar = new GlowBar();
        bar.SetBounds(42, 270, 636, 10);

        statusLabel = MakeLabel("Sẵn sàng.", 42, 288, 636, 22, new Font("Segoe UI", 10f), Color.FromArgb(206, 218, 232));

        notesCaption = MakeLabel("CÓ GÌ MỚI", 42, 318, 300, 18, new Font("Segoe UI", 8.5f, FontStyle.Bold), Color.FromArgb(236, 188, 92));
        notesBox = new TextBox();
        notesBox.Multiline = true;
        notesBox.ReadOnly = true;
        notesBox.BorderStyle = BorderStyle.None;
        notesBox.BackColor = Color.FromArgb(14, 18, 30);
        notesBox.ForeColor = Color.FromArgb(222, 230, 242);
        notesBox.Font = new Font("Segoe UI", 10f);
        notesBox.SetBounds(42, 340, 636, 50);
        notesBox.TabStop = false;

        btnUpdate = new PillButton { Text = "Đang kiểm tra...", Primary = true, Enabled = false };
        btnUpdate.SetBounds(42, 404, 300, 42);
        btnUpdate.Click += delegate { OnUpdateClicked(); };

        btnFolder = new PillButton { Text = "Đổi thư mục game" };
        btnFolder.SetBounds(356, 404, 180, 42);
        btnFolder.Click += delegate { PickGameFolder(true); };

        btnRestore = new PillButton { Text = "Khôi phục bản gốc" };
        btnRestore.SetBounds(548, 404, 130, 42);
        btnRestore.Click += delegate { OnRestoreClicked(); };

        Controls.Add(titleLabel);
        Controls.Add(subLabel);
        Controls.Add(closeLabel);
        Controls.Add(installedCaption);
        Controls.Add(installedValue);
        Controls.Add(latestCaption);
        Controls.Add(latestValue);
        Controls.Add(bar);
        Controls.Add(statusLabel);
        Controls.Add(notesCaption);
        Controls.Add(notesBox);
        Controls.Add(btnUpdate);
        Controls.Add(btnFolder);
        Controls.Add(btnRestore);

        MouseDown += OnDragStart;
        titleLabel.MouseDown += OnDragStart;
        subLabel.MouseDown += OnDragStart;

        worker = new BackgroundWorker();
        worker.WorkerReportsProgress = true;
        worker.DoWork += OnWorkerDoWork;
        worker.ProgressChanged += delegate(object s, ProgressChangedEventArgs e) { bar.Value = e.ProgressPercentage; };
        worker.RunWorkerCompleted += OnWorkerCompleted;

        Load += delegate { OnLoaded(); };
    }

    static Image LoadBackground()
    {
        // Ảnh nền được nhúng vào exe lúc biên dịch (/resource), không cần file kèm theo.
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("WSLauncher.bg.png"))
        {
            if (s == null) return null;
            using (var img = Image.FromStream(s)) return new Bitmap(img);
        }
    }

    static Label MakeLabel(string text, int x, int y, int w, int h, Font font, Color color)
    {
        var l = new Label();
        l.Text = text;
        l.Font = font;
        l.ForeColor = color;
        l.BackColor = Color.Transparent;
        l.SetBounds(x, y, w, h);
        return l;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Không vẽ nền mặc định; OnPaint vẽ toàn bộ.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var rect = new Rectangle(0, 0, Width, Height);

        // Ảnh nền phủ kín theo kiểu cover, cắt đều hai bên.
        if (background != null)
        {
            float scale = Math.Max((float)Width / background.Width, (float)Height / background.Height);
            float w = background.Width * scale, h = background.Height * scale;
            g.DrawImage(background, (Width - w) / 2f, (Height - h) / 2f, w, h);
        }
        else
        {
            using (var bg = new LinearGradientBrush(rect, Color.FromArgb(14, 18, 30), Color.FromArgb(22, 26, 42), 90f)) g.FillRectangle(bg, rect);
        }

        // Lớp tối từ trái sang phải để chữ đọc được, và tối thêm phía dưới cho nút.
        using (var shade = new LinearGradientBrush(rect, Color.FromArgb(235, 8, 11, 18), Color.FromArgb(70, 8, 11, 18), 0f))
            g.FillRectangle(shade, rect);
        var bottom = new Rectangle(0, 240, Width, Height - 240);
        using (var shade2 = new LinearGradientBrush(bottom, Color.FromArgb(0, 8, 11, 18), Color.FromArgb(220, 8, 11, 18), 90f))
            g.FillRectangle(shade2, bottom);

        using (var pen = new Pen(Color.FromArgb(60, 236, 188, 92), 1f))
            g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    const int WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 0x2;

    void OnDragStart(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
    }

    void OnLoaded()
    {
        installedValue.Text = Updater.ReadConfig("installed") ?? "Gốc (chưa vá)";

        gameDir = Updater.ReadConfig("gamedir");
        if (!Updater.LooksLikeGameDir(gameDir))
        {
            gameDir = null;
            notesBox.Text = "Bấm \"Chọn thư mục game\" và chọn thư mục cài đặt Wandering Sword (thư mục có file JH.exe).";
            SetStatus("Chưa chọn thư mục game.", Color.FromArgb(236, 188, 92));
            SetUpdateButton("Chọn thư mục game", true, true);
        }
        else
        {
            notesBox.Text = "Thư mục game: " + gameDir;
        }
        // Luôn kiểm tra máy chủ, kể cả khi chưa chọn thư mục game, để hiện bản mới nhất.
        BeginWork("check");
    }

    // Nút chính đổi theo tình hình: chọn thư mục, thử lại, cập nhật, hoặc đã mới nhất.
    void SetUpdateButton(string text, bool enabled, bool primary)
    {
        btnUpdate.Text = text;
        btnUpdate.Enabled = enabled;
        btnUpdate.Primary = primary;
        btnUpdate.Invalidate();
    }

    void OnUpdateClicked()
    {
        if (!Updater.LooksLikeGameDir(gameDir))
        {
            if (!PickGameFolder(false)) return;
            BeginWork("check");
            return;
        }
        if (Updater.IsGameRunning())
        {
            SetStatus("Hãy tắt game trước khi cài.", Color.FromArgb(226, 84, 96));
            return;
        }
        BeginWork("update");
    }

    bool PickGameFolder(bool announce)
    {
        using (var dlg = new FolderBrowserDialog())
        {
            dlg.Description = "Chọn thư mục game Wandering Sword (có file JH.exe)";
            dlg.ShowNewFolderButton = false;
            if (dlg.ShowDialog(this) != DialogResult.OK) return false;
            if (!Updater.LooksLikeGameDir(dlg.SelectedPath))
            {
                SetStatus("Thư mục này không có JH.exe hoặc Content\\Paks.", Color.FromArgb(226, 84, 96));
                return false;
            }
            gameDir = dlg.SelectedPath;
            Updater.WriteConfig("gamedir", gameDir);
            notesBox.Text = "Thư mục game: " + gameDir;
            if (announce) SetStatus("Đã lưu thư mục game.", Color.FromArgb(206, 218, 232));
            return true;
        }
    }

    void OnRestoreClicked()
    {
        if (!Updater.LooksLikeGameDir(gameDir)) { SetStatus("Chưa có thư mục game hợp lệ.", Color.FromArgb(226, 84, 96)); return; }
        if (Updater.IsGameRunning()) { SetStatus("Hãy tắt game trước khi khôi phục.", Color.FromArgb(226, 84, 96)); return; }
        try
        {
            if (Updater.Restore(gameDir))
            {
                Updater.WriteConfig("installed", "Gốc (chưa vá)");
                installedValue.Text = "Gốc (chưa vá)";
                SetStatus("Đã khôi phục bản gốc từ bản sao lưu.", Color.FromArgb(206, 218, 232));
                RefreshButtonState();
            }
            else SetStatus("Không tìm thấy bản sao lưu để khôi phục.", Color.FromArgb(226, 84, 96));
        }
        catch (Exception ex)
        {
            SetStatus("Lỗi khi khôi phục: " + ex.Message, Color.FromArgb(226, 84, 96));
        }
    }

    void BeginWork(string mode)
    {
        if (worker.IsBusy) return;
        SetBusy(true);
        bar.Value = 0;
        if (mode == "check")
        {
            latestValue.Text = "Đang kiểm tra...";
            SetStatus("Đang kiểm tra máy chủ...", Color.FromArgb(206, 218, 232));
        }
        else
        {
            SetStatus("Đang tải bản vá...", Color.FromArgb(206, 218, 232));
        }
        worker.RunWorkerAsync(mode);
    }

    // Kết quả: [chế độ, manifest hoặc null, đã cài (bool), thông tin (phiên bản đã cài hoặc lỗi)].
    void OnWorkerDoWork(object sender, DoWorkEventArgs e)
    {
        string mode = (string)e.Argument;
        Manifest m = null;
        try
        {
            string text;
            using (var wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers["User-Agent"] = "WSLauncher";
                text = wc.DownloadString(Updater.ManifestUrl);
            }
            m = Updater.ParseManifest(text);
        }
        catch (Exception)
        {
            m = null; // Không có mạng: vẫn cài được bản nhúng sẵn.
        }

        if (mode == "check") { e.Result = new object[] { mode, m, false, null }; return; }

        try
        {
            string work = Path.Combine(Updater.ConfigDir, "work");
            string ready = null;
            string source = null;
            if (m != null)
            {
                try
                {
                    ready = Updater.Download(m, work, delegate(int p) { worker.ReportProgress(p); });
                    source = m.Ver;
                }
                catch (Exception)
                {
                    ready = null; // Tải lỗi thì dùng bản nhúng sẵn.
                }
            }
            if (ready == null)
            {
                ready = Updater.ExtractEmbedded(work);
                source = "nhúng sẵn";
            }
            Updater.Install(ready, gameDir);
            File.Delete(ready);
            e.Result = new object[] { mode, m, true, source };
        }
        catch (Exception ex)
        {
            e.Result = new object[] { mode, m, false, ex.Message };
        }
    }

    void OnWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
    {
        SetBusy(false);
        var r = (object[])e.Result;
        string mode = (string)r[0];
        var m = r[1] as Manifest;
        bool ok = (bool)r[2];
        string info = r[3] as string;

        if (m != null)
        {
            latest = m;
            latestValue.Text = "v" + m.Ver;
            notesBox.Text = m.Notes ?? "";
        }
        else
        {
            latest = null;
            latestValue.Text = "Không có mạng";
        }

        if (mode == "check")
        {
            if (!Updater.LooksLikeGameDir(gameDir)) SetStatus("Chưa chọn thư mục game.", Color.FromArgb(236, 188, 92));
            else if (m == null) SetStatus("Không kết nối được máy chủ. Vẫn có thể cài bản có sẵn.", Color.FromArgb(206, 218, 232));
            else SetStatus("Đã kiểm tra máy chủ.", Color.FromArgb(206, 218, 232));
            RefreshButtonState();
            return;
        }

        if (ok)
        {
            Updater.WriteConfig("installed", info);
            installedValue.Text = info == "nhúng sẵn" ? "Bản có sẵn" : "v" + info;
            bar.Value = 100;
            SetStatus("Cài đặt xong. Khởi động game để chơi.", Color.FromArgb(236, 188, 92));
        }
        else
        {
            bar.Value = 0;
            SetStatus("Lỗi: " + info, Color.FromArgb(226, 84, 96));
        }
        RefreshButtonState();
    }

    // Quyết định nút chính dựa trên phiên bản đã cài và bản mới nhất.
    void RefreshButtonState()
    {
        if (!Updater.LooksLikeGameDir(gameDir)) { SetUpdateButton("Chọn thư mục game", true, true); return; }
        SetUpdateButton("Cài đặt Việt hóa", true, true);
    }

    void SetBusy(bool busy)
    {
        if (busy)
        {
            btnUpdate.Text = "Đang cài đặt...";
            btnUpdate.Enabled = false;
        }
        btnFolder.Enabled = !busy;
        btnRestore.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    void SetStatus(string text, Color color)
    {
        statusLabel.Text = text;
        statusLabel.ForeColor = color;
    }
}
