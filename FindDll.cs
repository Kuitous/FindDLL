// Hallmark · pre-emit critique: P4 H5 E4 S5 R5 V4
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Detector
{
    delegate bool Visitor(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visitor callback, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, Visitor callback, IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern int GetWindowText(IntPtr window, StringBuilder text, int size);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern int GetClassName(IntPtr window, StringBuilder text, int size);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr size,
        StringBuilder text, uint flags, uint timeout, out IntPtr result);

    const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    static readonly Regex Title = new Regex(@"(?:系统错误|系統錯誤|system error)\s*$", Options);
    static readonly Regex Missing = new Regex(
        @"(?:找不到|未找到|無法找到|无法找到|was not found|is missing|could not be found|cannot find)", Options);
    static readonly Regex FileName = new Regex(@"[\w+.-]+\.dll(?![\w])", Options);

    public static string Parse(string text)
    {
        return Missing.IsMatch(text) ? FileName.Match(text).Value : "";
    }

    public static string Runtime(string name)
    {
        if (Regex.IsMatch(name, @"\A(?:vcruntime140(?:_1)?|msvcp140(?:_1|_2|_atomic_wait|_codecvt_ids)?|concrt140|vcomp140|mfc140u?|mfcm140u?)\.dll\z", Options))
            return "2015+";
        var legacy = Regex.Match(name, @"\A(?:(?:msvcp|msvcr|vcomp)(100|110|120)|mfcm?(100|110|120)u?)\.dll\z", Options);
        switch (legacy.Groups[1].Value + legacy.Groups[2].Value) {
            case "100": return "2010";
            case "110": return "2012";
            case "120": return "2013";
        }
        return "";
    }

    public static Dictionary<string,string> Scan()
    {
        var found = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        EnumWindows(delegate(IntPtr window, IntPtr unused) {
            if (!IsWindowVisible(window)) return true;
            var caption = new StringBuilder(512);
            GetWindowText(window, caption, caption.Capacity);
            string title = caption.ToString();
            if (!Title.IsMatch(title)) return true;
            string app = Title.Replace(title, "").TrimEnd(' ', '-', '–', '—');
            if (app.Length == 0) app = "未知程序";
            EnumChildWindows(window, delegate(IntPtr child, IntPtr arg) {
                var cls = new StringBuilder(64);
                GetClassName(child, cls, cls.Capacity);
                string kind = cls.ToString();
                if (!IsWindowVisible(child) || (kind != "Static" &&
                    !kind.StartsWith("WindowsForms10.STATIC.", StringComparison.OrdinalIgnoreCase))) return true;
                var text = new StringBuilder(2048);
                IntPtr length;
                // WM_GETTEXT with a timeout: a hung application must not block monitoring.
                if (SendMessageTimeout(child, 13, (IntPtr)text.Capacity, text, 2, 150, out length) != IntPtr.Zero)
                {
                    string dll = Parse(text.ToString());
                    if (dll.Length > 0) found[app + "\n" + dll] = dll;
                }
                return true;
            }, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
        return found;
    }
}

class MonitorWindow : Form
{
    static readonly Color Paper = Color.White, Ink = Color.FromArgb(26,42,53),
        Accent = Color.FromArgb(0,105,94), Muted = Color.FromArgb(75,94,108),
        Wash = Color.FromArgb(242,246,247);
    const string Typeface = "Microsoft YaHei UI";
    readonly ListView list = new ListView();
    readonly Label status = new Label(), hint = new Label(), empty = new Label();
    readonly Button pause = new Button(), install = new Button();
    readonly ComboBox arch = new ComboBox();
    readonly Timer timer = new Timer { Interval = 650 };
    readonly Dictionary<string,ListViewItem> entries =
        new Dictionary<string,ListViewItem>(StringComparer.OrdinalIgnoreCase);
    HashSet<string> previous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    bool scanning, busy;

    void Place(Control control, string text, int x, int y, int w, int h, AnchorStyles anchor)
    {
        control.SetBounds(x,y,w,h);
        control.Anchor = anchor;
        control.Text = text;
        var label = control as Label;
        if (label != null) { label.TextAlign = ContentAlignment.MiddleLeft; label.UseMnemonic = false; }
        var button = control as Button;
        if (button != null) {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Wash;
            button.Cursor = Cursors.Hand;
        }
        Controls.Add(control);
    }

    public MonitorWindow()
    {
        Text = "FindDLL  ·  缺失运行库助手";
        Font = new Font(Typeface, 10);
        BackColor = Paper;
        ForeColor = Ink;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(900,510);
        MinimumSize = Size;
        var tl = AnchorStyles.Top | AnchorStyles.Left;
        var tr = AnchorStyles.Top | AnchorStyles.Right;
        var bl = AnchorStyles.Bottom | AnchorStyles.Left;
        var br = AnchorStyles.Bottom | AnchorStyles.Right;
        Place(new Label { Font = new Font(Typeface,16,FontStyle.Bold) }, "缺失的 DLL",24,14,210,45,tl);
        Place(status,"",235,18,390,40,tl);
        Place(pause,"暂停监测",648,20,108,36,tr);
        var clear = new Button();
        Place(clear,"清空记录",768,20,108,36,tr);
        list.View = View.Details;
        list.FullRowSelect = true;
        list.HideSelection = false;
        list.MultiSelect = false;
        list.BorderStyle = BorderStyle.None;
        list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        list.Columns.Add("文件名",225);
        list.Columns.Add("出错程序",180);
        list.Columns.Add("运行库",150);
        list.Columns.Add("最近出现",105);
        list.Columns.Add("处理状态",165);
        Place(list,"",24,78,852,307,tl|br);
        Place(empty,"等待系统错误弹窗\r\n请启动出错的程序，并将弹窗保留一秒。",24,117,852,235,tl|br);
        empty.TextAlign = ContentAlignment.MiddleCenter;
        empty.ForeColor = Muted;
        empty.BringToFront();
        Place(new Label { BackColor=Wash },"",24,398,852,2,bl|br);
        Place(hint,"",24,410,485,86,bl|br);
        hint.ForeColor = Muted;
        Place(new Label(),"程序位数",518,433,75,36,br);
        arch.DropDownStyle = ComboBoxStyle.DropDownList;
        Place(arch,"",595,437,110,34,br);
        arch.Items.Add("x86");
        if (Environment.Is64BitOperatingSystem) arch.Items.Add("x64");
        if (!Environment.Is64BitOperatingSystem) arch.SelectedIndex = 0;
        Place(install,"下载并安装",720,430,156,42,br);
        install.Click += async delegate { await Install(); };
        pause.Click += delegate { timer.Enabled = !timer.Enabled; UpdateView(); };
        clear.Click += delegate { list.Items.Clear(); entries.Clear(); UpdateView(); };
        list.SelectedIndexChanged += delegate {
            if (Environment.Is64BitOperatingSystem) arch.SelectedIndex = -1;
            UpdateView();
        };
        arch.SelectedIndexChanged += delegate { UpdateView(); };
        timer.Tick += async delegate { await Poll(); };
        Shown += async delegate { timer.Start(); UpdateView(); await Poll(); };
        FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (busy && e.CloseReason == CloseReason.UserClosing) {
                e.Cancel = true;
                MessageBox.Show(this,"请先完成或取消 WinGet 窗口中的安装。");
            }
        };
    }

    ListViewItem Selected { get { return list.SelectedItems.Count == 0 ? null : list.SelectedItems[0]; } }

    void UpdateView()
    {
        status.Text = (timer.Enabled ? "●  正在监测" : "监测已暂停") + "    /    " + entries.Count + " 条记录";
        status.ForeColor = timer.Enabled ? Accent : Muted;
        pause.Text = timer.Enabled ? "暂停监测" : "继续监测";
        empty.Visible = entries.Count == 0;
        empty.Text = timer.Enabled ? "等待系统错误弹窗\r\n请启动出错的程序，并将弹窗保留一秒。" : "监测已暂停";
        var row = Selected;
        bool supported = row != null && Detector.Runtime(row.Text) != "";
        hint.Text = row == null ? "选中一条记录，查看修复方式。" :
            supported ? "通过 WinGet 安装微软 Visual C++ 运行库。\r\n请按出错程序选择：32 位选 x86，64 位选 x64。" :
            "未匹配到受支持的运行库。请从软件官网修复或重装原程序；若为 Windows 组件，请使用系统修复工具。";
        arch.Enabled = supported && !busy;
        install.Enabled = arch.Enabled && arch.SelectedIndex >= 0;
        install.BackColor = install.Enabled ? Accent : Wash;
        install.ForeColor = install.Enabled ? Paper : Muted;
        install.Text = busy ? "正在安装…" : "下载并安装";
    }

    async Task Poll()
    {
        if (scanning) return;
        scanning = true;
        try {
            var found = await Task.Run(() => Detector.Scan());
            if (!timer.Enabled || IsDisposed) return;
            foreach (var pair in found) {
                if (previous.Contains(pair.Key)) continue;
                ListViewItem row;
                if (!entries.TryGetValue(pair.Key, out row)) {
                    string version = Detector.Runtime(pair.Value);
                    row = new ListViewItem(new[] {pair.Value, pair.Key.Split('\n')[0],
                        version == "" ? "未匹配" : "VC++ " + version, "",
                        version == "" ? "需手动处理" : "待安装"});
                    entries.Add(pair.Key,row);
                    list.Items.Insert(0,row);
                    if (list.Items.Count == 1) row.Selected = true;
                } else if (!busy && Detector.Runtime(row.Text) != "") row.SubItems[4].Text = "再次出现";
                row.SubItems[3].Text = DateTime.Now.ToString("HH:mm:ss");
            }
            previous = new HashSet<string>(found.Keys, StringComparer.OrdinalIgnoreCase);
            UpdateView();
        } finally { scanning = false; }
    }

    async Task Install()
    {
        var row = Selected;
        if (busy || row == null) return;
        string version = Detector.Runtime(row.Text);
        if (version == "") return;
        string cpu = arch.SelectedItem.ToString();
        string id = "Microsoft.VCRedist." + version + "." + cpu;
        string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                  @"Microsoft\WindowsApps\winget.exe");
        if (MessageBox.Show(this, "安装 " + id + "？\r\n\r\n请先关闭出错程序，再按安装器提示操作。若已安装，请选择“修复”。",
            "确认运行库和位数",MessageBoxButtons.OKCancel,MessageBoxIcon.Question) != DialogResult.OK) return;
        busy = true;
        row.SubItems[4].Text = "安装中";
        UpdateView();
        try {
            var start = new ProcessStartInfo(exe, "install --exact --source winget --id " + id +
                " --interactive --force") { UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory };
            int code = await Task.Run(delegate {
                using (var proc = Process.Start(start)) { proc.WaitForExit(); return proc.ExitCode; }
            });
            row.SubItems[4].Text = code == 0 ? cpu + " 安装完成" : "未完成 " + code.ToString("X8");
            MessageBox.Show(this, code == 0 ? "安装完成。请重新启动出错程序，确认问题是否解决。" :
                "WinGet 未完成安装（0x" + code.ToString("X8") + "）。请检查网络，也可在 Windows「应用和功能」中选择对应运行库进行修复。");
        } catch (Exception ex) {
            row.SubItems[4].Text = "启动失败";
            MessageBox.Show(this,"请检查是否安装了微软「应用安装程序」并启用 WinGet。\r\n" + ex.Message);
        } finally { busy = false; UpdateView(); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length == 1 && args[0] == "--test") {
            if (Detector.Parse("由于找不到 VCRUNTIME140.dll，无法继续执行代码。") != "VCRUNTIME140.dll"
                || Detector.Parse("The code execution cannot proceed because abc.dll was not found.") != "abc.dll"
                || Detector.Parse("test.dll 已加载") != ""
                || Detector.Runtime("MSVCP140.dll") != "2015+" || Detector.Runtime("msvcr120.dll") != "2013"
                || Detector.Runtime("mfc100u.dll") != "2010" || Detector.Runtime("msvcr110.dll") != "2012"
                || Detector.Runtime("other.dll") != "") return 1;
            using (var dialog = new Form { Text="FindDllTest.exe - 系统错误", ShowInTaskbar=false, Opacity=0 }) {
                dialog.Controls.Add(new Label { AutoSize=true, Text="由于找不到 Demo.dll，无法继续执行代码。" });
                dialog.Show();
                return Detector.Scan().ContainsKey("FindDllTest.exe\nDemo.dll") ? 0 : 2;
            }
        }
        Application.Run(new MonitorWindow());
        return 0;
    }
}
