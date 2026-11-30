// =====================================================================
//  ChaomiLauncher — GTA6 Xbox 版 · VIctory 转译层 图形启动器
//  单文件 WinForms，.NET Framework 4.x 自带运行库，免安装免额外环境。
//  编译: 见同目录 build.ps1 (系统自带 csc.exe)
//
//  链路: 直调 victory.exe play ... (本机 05 release 已验证链路)
//  降级: 显卡非 RTX 40/50/60 系及更新 -> DLSS 关闭, 插帧强制 FSR3
//  插帧倍数上限 3x; 纹理显存占比 70% / 80% 两档
// =====================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Net;
using System.Reflection;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ChaomiLauncher
{
    // ---------------------------- 配置(纯文本 key=value) ----------------------------
    public class LauncherConfig
    {
        public string GameDir = @"E:\迅雷下载\GTA6.Xbox.v1.0.2.1-CYBERLEEK";
        public string VictoryDir = @"E:\gta6-line-upstream";
        public string VictoryExe = "victory.exe";
        public string DataDir = "";
        public string CacheDir = "";
        public bool SeriesS = true;
        public string Res = "1080to1440";
        public string Dlss = "performance";
        public bool FrameGen = true;
        public string FgType = "auto";
        public int FgX = 2;
        public int TextureRoom = 70;
        public bool Preload = false;
        public int Fps = 30;

        public static LauncherConfig Load(string path)
        {
            LauncherConfig c = new LauncherConfig();
            if (!File.Exists(path)) return c;
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "GameDir": c.GameDir = v; break;
                    case "VictoryDir": c.VictoryDir = v; break;
                    case "VictoryExe": c.VictoryExe = v; break;
                    case "DataDir": c.DataDir = v; break;
                    case "CacheDir": c.CacheDir = v; break;
                    case "SeriesS": c.SeriesS = (v == "1"); break;
                    case "Res": c.Res = v; break;
                    case "Dlss": c.Dlss = v; break;
                    case "FrameGen": c.FrameGen = (v == "1"); break;
                    case "FgType": c.FgType = v; break;
                    case "FgX": c.FgX = int.Parse(v); break;
                    case "TextureRoom": c.TextureRoom = int.Parse(v); break;
                    case "Preload": c.Preload = (v == "1"); break;
                    case "Fps": c.Fps = int.Parse(v); break;
                }
            }
            return c;
        }

        public void Save(string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# ChaomiLauncher 配置(自动生成, 可手改)");
            sb.AppendLine("GameDir=" + GameDir);
            sb.AppendLine("VictoryDir=" + VictoryDir);
            sb.AppendLine("VictoryExe=" + VictoryExe);
            sb.AppendLine("DataDir=" + DataDir);
            sb.AppendLine("CacheDir=" + CacheDir);
            sb.AppendLine("SeriesS=" + (SeriesS ? "1" : "0"));
            sb.AppendLine("Res=" + Res);
            sb.AppendLine("Dlss=" + Dlss);
            sb.AppendLine("FrameGen=" + (FrameGen ? "1" : "0"));
            sb.AppendLine("FgType=" + FgType);
            sb.AppendLine("FgX=" + FgX);
            sb.AppendLine("TextureRoom=" + TextureRoom);
            sb.AppendLine("Preload=" + (Preload ? "1" : "0"));
            sb.AppendLine("Fps=" + Fps);
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
    }

    // ---------------------------- 主窗口 ----------------------------
    public class MainForm : Form
    {
        // 本地版本标签(与 GitHub Release tag 一致); 版本检查直连 GitHub 公开 API, 无自建服务器
        public const string LauncherTag = "launcher-v1.1.0";
        private const string RepoLatestApi = "https://api.github.com/repos/bailu12300/chaomi/releases/latest";
        private const string RepoReleasePage = "https://github.com/bailu12300/chaomi/releases";
        // 本地日志总量上限 50MB, 超出按最旧清理; 不做任何自动上传
        private const long LogLimitBytes = 50L * 1024 * 1024;

        private LauncherConfig cfg;
        private bool dlssCapable;
        private string gpuName = "(未检测到显卡)";
        private bool hagsOn;

        private Button btnCheck, btnPack;
        private Label lblVersion, lblPrivacy;

        // 路径控件
        private TextBox txtGameDir, txtVictoryDir, txtDataDir, txtCacheDir;
        private ComboBox cboExe;
        // 画质控件
        private CheckBox chkSeriesS, chkFrameGen, chkPreload;
        private ComboBox cboRes, cboDlss, cboFgType, cboFgX, cboTexture, cboFps;
        private Label lblGpu, lblHags, lblFgNote;
        private TextBox txtLog;
        private Button btnLaunch, btnPreload, btnOpenLogs;

        private static string ConfigPath()
        {
            return Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "config.ini");
        }

        public MainForm()
        {
            cfg = LauncherConfig.Load(ConfigPath());
            DetectHardware();
            BuildUi();
            LoadToUi();
            ApplyLock();
            // 版本检查只在手动点击“检查更新”按钮时触发, 不在启动时自动联网。
        }

        // ---------------------------- 硬件检测 ----------------------------
        private void DetectHardware()
        {
            // 显卡名: 优先 NVIDIA, 其次 AMD/Intel
            string nvidia = "", other = "";
            try
            {
                ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
                foreach (ManagementObject o in searcher.Get())
                {
                    string n = o["Name"] as string;
                    if (string.IsNullOrEmpty(n)) continue;
                    if (n.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0) { nvidia = n; break; }
                    if (other.Length == 0) other = n;
                }
            }
            catch { }
            gpuName = nvidia.Length > 0 ? nvidia : (other.Length > 0 ? other : gpuName);

            dlssCapable = IsDlssCard(gpuName);

            try
            {
                RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
                if (k != null)
                {
                    object v = k.GetValue("HwSchMode");
                    hagsOn = (v != null && Convert.ToInt32(v) == 2);
                    k.Close();
                }
            }
            catch { hagsOn = false; }
        }

        // 复刻上游 streamline.rs: RTX 系列号 >=40 才开放 DLSS(超分+帧生成)
        private static bool IsDlssCard(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            Match m = Regex.Match(name, @"RTX\s?(20|30|40|50|60)\d{2}", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            int series = int.Parse(m.Groups[1].Value);
            return series >= 40;
        }

        // ---------------------------- UI 搭建 ----------------------------
        private void BuildUi()
        {
            this.Text = "ChaomiLauncher · GTA6 Xbox VIctory 启动器";
            this.Width = 760;
            this.Height = 800;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = new Font("Microsoft YaHei", 9F);

            int y = 12;
            Label lblPath = GroupLabel("路径", y); y += 26;

            txtGameDir = NewTextBox(150, y, 380);
            Label l1 = SmallLabel("游戏目录(含 game_scarlett_master.exe)", 12, y - 16);
            Button b1 = BrowseButton(540, y);
            b1.Click += delegate { BrowseGame(); };
            y += 30;

            txtVictoryDir = NewTextBox(150, y, 380);
            Label l2 = SmallLabel("移植层目录(含 victory.exe)", 12, y - 16);
            Button b2 = BrowseButton(540, y);
            b2.Click += delegate { BrowseVictory(); };
            y += 30;

            cboExe = new ComboBox();
            cboExe.DropDownStyle = ComboBoxStyle.DropDownList;
            cboExe.Location = new Point(150, y);
            cboExe.Width = 200;
            this.Controls.Add(cboExe);
            SmallLabel("移植层程序", 12, y - 16);
            y += 34;

            txtDataDir = NewTextBox(150, y, 180);
            SmallLabel("数据目录(留空=移植层\\data)", 12, y - 16);
            txtCacheDir = NewTextBox(360, y, 180);
            SmallLabel("预热缓存(留空=游戏同盘\\gta6-victory-cache)", 350, y - 16);
            y += 30;

            Label lblHw = GroupLabel("硬件检测", y); y += 26;
            lblGpu = SmallLabel("", 12, y); lblGpu.Width = 700; y += 22;
            lblHags = SmallLabel("", 12, y); lblHags.Width = 700; y += 26;

            Label lblQ = GroupLabel("画质 / 链路", y); y += 26;

            chkSeriesS = new CheckBox();
            chkSeriesS.Text = "Series S 档(内部 1280×720, 8GB 推荐)";
            chkSeriesS.Location = new Point(150, y);
            chkSeriesS.Width = 320;
            this.Controls.Add(chkSeriesS);
            y += 28;

            cboRes = AddCombo("输出分辨率", 150, y, new string[] { "1440", "1080to1440", "4k" },
                new string[] { "1440 · 2560×1440", "1080to1440 · 1080p 上采样", "4k · 3840×2160" });
            y += 30;

            cboDlss = AddCombo("DLSS 超分", 150, y, new string[] { "off", "performance", "balanced", "quality", "ultraperformance", "dlaa" },
                new string[] { "off · 关闭", "performance · 性能 0.5×", "balanced · 平衡 0.58×", "quality · 质量 0.667×", "ultraperformance · 超级性能 0.333×", "dlaa · DLAA 原生" });
            y += 30;

            chkFrameGen = new CheckBox();
            chkFrameGen.Text = "开启帧生成(插帧)";
            chkFrameGen.Location = new Point(150, y);
            chkFrameGen.Width = 160;
            chkFrameGen.CheckedChanged += delegate { ApplyLock(); };
            this.Controls.Add(chkFrameGen);
            cboFgType = new ComboBox();
            cboFgType.DropDownStyle = ComboBoxStyle.DropDownList;
            cboFgType.Location = new Point(320, y);
            cboFgType.Width = 180;
            cboFgType.Items.AddRange(new object[] {
                new ComboItem("auto", "auto · DLSS 优先,回落 FSR3"),
                new ComboItem("dlss", "dlss · DLSS FG"),
                new ComboItem("fsr", "fsr · FSR3")
            });
            this.Controls.Add(cboFgType);
            cboFgX = new ComboBox();
            cboFgX.DropDownStyle = ComboBoxStyle.DropDownList;
            cboFgX.Location = new Point(510, y);
            cboFgX.Width = 90;
            cboFgX.Items.AddRange(new object[] { "2×", "3×" });
            this.Controls.Add(cboFgX);
            SmallLabel("后端 / 倍数", 12, y - 16);
            y += 30;

            cboTexture = AddCombo("纹理显存占比", 150, y, new string[] { "70", "80" },
                new string[] { "70% · 稳妥(留显存给插帧)", "80% · 纹理更多" });
            y += 30;

            cboFps = AddCombo("渲染帧上限", 150, y, new string[] { "30", "60", "1000" },
                new string[] { "30 fps", "60 fps", "1000 · 不限" });
            y += 28;

            chkPreload = new CheckBox();
            chkPreload.Text = "启动前预热着色器(--preload, 首次/更新驱动后建议勾)";
            chkPreload.Location = new Point(150, y);
            chkPreload.Width = 500;
            this.Controls.Add(chkPreload);
            y += 30;

            lblFgNote = SmallLabel("", 12, y); lblFgNote.Width = 700; lblFgNote.ForeColor = Color.DarkRed;
            y += 26;

            // 按钮行
            lblVersion = SmallLabel("版本 " + LauncherTag, 12, y + 8);
            lblVersion.Width = 130;

            btnPreload = new Button();
            btnPreload.Text = "预热着色器(独立)";
            btnPreload.Location = new Point(150, y);
            btnPreload.Width = 120;
            btnPreload.Click += delegate { RunPreload(); };
            this.Controls.Add(btnPreload);

            btnCheck = new Button();
            btnCheck.Text = "检查更新";
            btnCheck.Location = new Point(280, y);
            btnCheck.Width = 95;
            btnCheck.Click += delegate { CheckUpdate(true); };
            this.Controls.Add(btnCheck);

            btnPack = new Button();
            btnPack.Text = "打包日志";
            btnPack.Location = new Point(385, y);
            btnPack.Width = 95;
            btnPack.Click += delegate { PackLogs(); };
            this.Controls.Add(btnPack);

            btnOpenLogs = new Button();
            btnOpenLogs.Text = "打开日志目录";
            btnOpenLogs.Location = new Point(490, y);
            btnOpenLogs.Width = 110;
            btnOpenLogs.Click += delegate { OpenLogs(); };
            this.Controls.Add(btnOpenLogs);

            btnLaunch = new Button();
            btnLaunch.Text = "开始游戏";
            btnLaunch.Location = new Point(610, y);
            btnLaunch.Width = 110;
            btnLaunch.Height = 34;
            btnLaunch.Font = new Font("Microsoft YaHei", 10F, FontStyle.Bold);
            btnLaunch.Click += delegate { LaunchGame(); };
            this.Controls.Add(btnLaunch);
            y += 30;

            lblPrivacy = SmallLabel("隐私: 本启动器不自动上传日志或本机数据; 检查更新仅取 GitHub 公开版本号。反馈问题请用「打包日志」手动导出后自行提交。", 12, y);
            lblPrivacy.Width = 724;
            lblPrivacy.ForeColor = Color.DimGray;
            y += 24;

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.Location = new Point(12, y);
            txtLog.Width = 724;
            txtLog.Height = 150;
            txtLog.Font = new Font("Consolas", 8.5F);
            this.Controls.Add(txtLog);

            this.FormClosing += delegate { SaveConfig(); };
        }

        private Label GroupLabel(string text, int y)
        {
            Label l = new Label();
            l.Text = "— " + text + " —";
            l.Location = new Point(12, y);
            l.Font = new Font("Microsoft YaHei", 9.5F, FontStyle.Bold);
            this.Controls.Add(l);
            return l;
        }

        private Label SmallLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Width = 180;
            this.Controls.Add(l);
            return l;
        }

        private TextBox NewTextBox(int x, int y, int w)
        {
            TextBox t = new TextBox();
            t.Location = new Point(x, y);
            t.Width = w;
            this.Controls.Add(t);
            return t;
        }

        private ComboBox AddCombo(string label, int x, int y, string[] values, string[] disp)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Location = new Point(x, y);
            c.Width = 220;
            for (int i = 0; i < values.Length; i++)
            {
                c.Items.Add(new ComboItem(values[i], disp[i]));
            }
            this.Controls.Add(c);
            SmallLabel(label, 12, y - 16);
            return c;
        }

        private Button BrowseButton(int x, int y)
        {
            Button b = new Button();
            b.Text = "浏览…";
            b.Location = new Point(x, y);
            b.Width = 90;
            this.Controls.Add(b);
            return b;
        }

        private class ComboItem
        {
            public string Value;
            public string Text;
            public ComboItem(string v, string t) { Value = v; Text = t; }
            public override string ToString() { return Text; }
        }

        // ---------------------------- 绑定/回写 ----------------------------
        private void SelectCombo(ComboBox c, string value)
        {
            for (int i = 0; i < c.Items.Count; i++)
            {
                ComboItem it = (ComboItem)c.Items[i];
                if (it.Value == value) { c.SelectedIndex = i; return; }
            }
            if (c.Items.Count > 0) c.SelectedIndex = 0;
        }

        private string ComboValue(ComboBox c)
        {
            if (c.SelectedItem is ComboItem) return ((ComboItem)c.SelectedItem).Value;
            return "";
        }

        private void LoadToUi()
        {
            txtGameDir.Text = cfg.GameDir;
            txtVictoryDir.Text = cfg.VictoryDir;
            txtDataDir.Text = cfg.DataDir;
            txtCacheDir.Text = cfg.CacheDir;
            RefreshExeList();
            cboExe.Text = cfg.VictoryExe;
            chkSeriesS.Checked = cfg.SeriesS;
            SelectCombo(cboRes, cfg.Res);
            SelectCombo(cboDlss, cfg.Dlss);
            chkFrameGen.Checked = cfg.FrameGen;
            SelectCombo(cboFgType, cfg.FgType);
            cboFgX.SelectedIndex = cfg.FgX == 3 ? 1 : 0;
            SelectCombo(cboTexture, cfg.TextureRoom.ToString());
            SelectCombo(cboFps, cfg.Fps.ToString());
            chkPreload.Checked = cfg.Preload;

            lblGpu.Text = "显卡: " + gpuName + "    DLSS: " + (dlssCapable ? "支持(RTX 40 系及更新)" : "不支持(将自动降级 FSR3)");
            lblHags.Text = "硬件加速 GPU 计划(HAGS): " + (hagsOn ? "已开启 ✓(帧生成要求)" : "未开启 ✗ 帧生成会失败, 请到 显示设置→显卡 默认图形设置 打开后重启");
        }

        private void ApplyLock()
        {
            bool fg = chkFrameGen.Checked;
            cboFgType.Enabled = dlssCapable && fg;
            cboFgX.Enabled = fg;

            if (!dlssCapable)
            {
                SelectCombo(cboDlss, "off");
                SelectCombo(cboFgType, "fsr");
                cboDlss.Enabled = false;
                lblFgNote.Text = "当前显卡不在 DLSS 名单(RTX 40/50/60 系及更新): 超分关闭, 插帧走 FSR3。";
            }
            else
            {
                cboDlss.Enabled = true;
                lblFgNote.Text = fg ? "" : "已关闭帧生成: 仅超分, 显存更宽裕。";
            }
        }

        private void RefreshExeList()
        {
            cboExe.Items.Clear();
            string dir = txtVictoryDir.Text.Trim();
            if (Directory.Exists(dir))
            {
                foreach (string f in Directory.GetFiles(dir, "*.exe"))
                {
                    cboExe.Items.Add(Path.GetFileName(f));
                }
            }
        }

        private void BrowseGame()
        {
            FolderBrowserDialog dlg = new FolderBrowserDialog();
            if (Directory.Exists(txtGameDir.Text)) dlg.SelectedPath = txtGameDir.Text;
            if (dlg.ShowDialog() == DialogResult.OK) txtGameDir.Text = dlg.SelectedPath;
        }

        private void BrowseVictory()
        {
            FolderBrowserDialog dlg = new FolderBrowserDialog();
            if (Directory.Exists(txtVictoryDir.Text)) dlg.SelectedPath = txtVictoryDir.Text;
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                txtVictoryDir.Text = dlg.SelectedPath;
                RefreshExeList();
            }
        }

        private void SaveConfig()
        {
            cfg.GameDir = txtGameDir.Text.Trim();
            cfg.VictoryDir = txtVictoryDir.Text.Trim();
            cfg.VictoryExe = cboExe.Text;
            cfg.DataDir = txtDataDir.Text.Trim();
            cfg.CacheDir = txtCacheDir.Text.Trim();
            cfg.SeriesS = chkSeriesS.Checked;
            cfg.Res = ComboValue(cboRes);
            cfg.Dlss = ComboValue(cboDlss);
            cfg.FrameGen = chkFrameGen.Checked;
            cfg.FgType = ComboValue(cboFgType);
            cfg.FgX = cboFgX.SelectedIndex == 1 ? 3 : 2;
            int tr; int.TryParse(ComboValue(cboTexture), out tr); cfg.TextureRoom = tr == 80 ? 80 : 70;
            int fps; int.TryParse(ComboValue(cboFps), out fps); cfg.Fps = fps == 60 || fps == 1000 ? fps : 30;
            cfg.Preload = chkPreload.Checked;
            try { cfg.Save(ConfigPath()); } catch { }
        }

        // ---------------------------- 命令拼装 ----------------------------
        private string VictoryExePath()
        {
            return Path.Combine(cfg.VictoryDir, cfg.VictoryExe);
        }

        // 8GB 低配准入 + CPU 侧合并开关(来自本机实测 lowspec 链路)
        private Dictionary<string, string> LowSpecSets(bool frameGen)
        {
            Dictionary<string, string> s = new Dictionary<string, string>();
            s["VICTORY_TEXTURE_ROOM_PERCENT"] = cfg.TextureRoom.ToString();
            s["VICTORY_MEMORY_CARD_MB"] = "1536";
            s["VICTORY_CARD_BUFFERS_MB"] = "1536";
            s["VICTORY_LEVELS_ON_DEMAND"] = "0";
            s["VICTORY_CARD_ROOM_FOR_TARGETS_MB"] = "1536";
            s["VICTORY_CARD_ROOM_FOR_TARGETS_SETTLE_MS"] = "8000";
            s["VICTORY_THIN"] = frameGen ? "1" : "0";
            s["VICTORY_JOIN_PARTS"] = "1";
            s["VICTORY_TEXTURE_SOFT_MB"] = "3000";
            s["VICTORY_COMPILE_MEMORY"] = "0";
            s["VICTORY_SLOT_EVICT"] = "1";
            s["VICTORY_SAMPLED_MARKS"] = "1";
            s["VICTORY_BUDGET_PACK"] = "1";
            s["VICTORY_SAMPLED_EVICT"] = "0";
            s["VICTORY_GPU_DETILE"] = "1";
            s["VICTORY_INDIRECT_MERGE"] = "1";
            s["VICTORY_EFFICIENCY_MODE"] = "1";
            s["VICTORY_WIDE_MERGE"] = "1";
            s["VICTORY_LAZY_VIEWS"] = "1";
            s["VICTORY_PIPELINE_WORKERS"] = "2";
            s["VICTORY_MEMORY_FLOOR_MB"] = "2048";
            s["VICTORY_ALLOCATOR_TRIM"] = "1";
            return s;
        }

        private void ApplyEnv(ProcessStartInfo psi)
        {
            string dataDir = cfg.DataDir.Length > 0 ? cfg.DataDir : Path.Combine(cfg.VictoryDir, "data");
            // 预热缓存默认与游戏目录同盘, 避免占用系统盘; 可在界面手动改
            string cacheDir = cfg.CacheDir.Length > 0 ? cfg.CacheDir : DefaultCacheDir();
            psi.EnvironmentVariables["VICTORY_HOME"] = cfg.VictoryDir;
            psi.EnvironmentVariables["VICTORY_DATA_DIR"] = dataDir;
            psi.EnvironmentVariables["VICTORY_CACHE_DIR"] = cacheDir;
            psi.EnvironmentVariables["VICTORY_STREAMLINE_DIR"] = Path.Combine(cfg.VictoryDir, "Streamline", "bin", "x64");
            psi.EnvironmentVariables["VICTORY_FIDELITYFX_DIR"] = Path.Combine(cfg.VictoryDir, "fidelityfx");
            psi.EnvironmentVariables["VICTORY_LOG"] = "warn";
            psi.EnvironmentVariables["VICTORY_LOG_FILE"] = Path.Combine(cfg.VictoryDir, "logs", "victory-launcher.log");
            psi.EnvironmentVariables["VICTORY_DISPLAY_MODE"] = "1920x1080";
            psi.EnvironmentVariables["VICTORY_DISPLAY_REFRESH"] = "60";
        }

        private string BuildPlayArgs()
        {
            bool fg = cfg.FrameGen;
            string dlss = cfg.Dlss;
            string fgType = cfg.FgType;

            // 非 DLSS 卡: 强制降级
            if (!dlssCapable) { dlss = "off"; fgType = "fsr"; }
            // 插帧关闭时不带 fg 后端
            if (!fg) fgType = "";

            List<string> args = new List<string>();
            args.Add("play");
            if (cfg.SeriesS) args.Add("--series-s");
            args.Add("--res"); args.Add(cfg.Res);
            args.Add("--dlss"); args.Add(dlss);

            if (fg)
            {
                args.Add("--framegen"); args.Add(cfg.FgX.ToString());
                args.Add("--fg-type"); args.Add(fgType);
            }
            else
            {
                args.Add("--no-framegen-ready");
            }

            args.Add("--fps"); args.Add(cfg.Fps.ToString());
            if (cfg.Preload) args.Add("--preload");

            Dictionary<string, string> sets = LowSpecSets(fg);
            foreach (KeyValuePair<string, string> kv in sets)
            {
                args.Add("--set");
                args.Add(kv.Key + "=" + kv.Value);
            }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < args.Count; i++)
            {
                string a = args[i];
                if (a.IndexOf(' ') >= 0) a = "\"" + a + "\"";
                sb.Append(a);
                if (i < args.Count - 1) sb.Append(" ");
            }
            return sb.ToString();
        }

        // 预热缓存默认与游戏目录同盘(取游戏目录所在盘根), 避免占系统盘
        private string DefaultCacheDir()
        {
            string root = Path.GetPathRoot(cfg.GameDir);
            if (string.IsNullOrEmpty(root)) root = Path.GetPathRoot(cfg.VictoryDir);
            return Path.Combine(root, "gta6-victory-cache");
        }

        private string LogsDir()
        {
            return Path.Combine(cfg.VictoryDir, "logs");
        }

        private string LauncherLogPath()
        {
            return Path.Combine(LogsDir(), "launcher.log");
        }

        // 本地日志回收: 日志类文件(.log/.txt)总量超 50MB 时, 按最旧开始删除
        private void RetainLogs()
        {
            try
            {
                string dir = LogsDir();
                if (!Directory.Exists(dir)) return;
                List<FileInfo> list = Directory.GetFiles(dir)
                    .Where(delegate(string f) { string e = Path.GetExtension(f).ToLower(); return e == ".log" || e == ".txt"; })
                    .Select(delegate(string f) { return new FileInfo(f); })
                    .OrderBy(delegate(FileInfo f) { return f.LastWriteTime; })
                    .ToList();
                long total = 0;
                foreach (FileInfo f in list) total += f.Length;
                foreach (FileInfo f in list)
                {
                    if (total <= LogLimitBytes) break;
                    try { total -= f.Length; f.Delete(); } catch { }
                }
            }
            catch { }
        }

        private void WriteLogFile(string line)
        {
            try
            {
                string dir = LogsDir();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string lp = LauncherLogPath();
                if (File.Exists(lp) && new FileInfo(lp).Length > LogLimitBytes)
                {
                    string archive = Path.Combine(dir, "launcher.1.log");
                    if (File.Exists(archive)) File.Delete(archive);
                    File.Move(lp, archive);
                }
                File.AppendAllText(lp, line + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        private void Log(string line)
        {
            txtLog.AppendText(line + Environment.NewLine);
            WriteLogFile(line);
        }

        // 手动打包诊断日志到桌面 zip; 仅本地导出, 不做任何自动上传
        private void PackLogs()
        {
            try
            {
                string dir = LogsDir();
                if (!Directory.Exists(dir)) { Log("[打包] 日志目录不存在: " + dir); return; }
                List<string> files = Directory.GetFiles(dir)
                    .Where(delegate(string f) { string e = Path.GetExtension(f).ToLower(); return e == ".log" || e == ".txt" || e == ".png"; })
                    .ToList();
                if (files.Count == 0) { Log("[打包] 没有可打包的日志文件。"); return; }

                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmm");
                string zip = Path.Combine(desktop, "chaomi-logs-" + stamp + ".zip");
                if (File.Exists(zip)) File.Delete(zip);

                using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create))
                {
                    foreach (string f in files)
                    {
                        archive.CreateEntryFromFile(f, Path.GetFileName(f));
                    }
                }
                long kb = new FileInfo(zip).Length / 1024;
                Log("[打包] 已导出(未上传): " + zip + "  (" + kb + " KB, " + files.Count + " 个文件)");
                MessageBox.Show("日志已打包到桌面:\n" + zip + "\n\n该文件仅保存在本机, 不会自动上传; 如需反馈, 请自行把 zip 附到 Issue。",
                    "打包日志", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Log("[打包失败] " + ex.Message);
            }
        }

        private bool ValidatePaths()
        {
            if (!Directory.Exists(cfg.GameDir))
            {
                Log("[错误] 游戏目录不存在: " + cfg.GameDir);
                return false;
            }
            string gameExe = Path.Combine(cfg.GameDir, "game_scarlett_master.exe");
            if (!File.Exists(gameExe))
            {
                Log("[错误] 目录下找不到 game_scarlett_master.exe: " + cfg.GameDir);
                return false;
            }
            if (!File.Exists(VictoryExePath()))
            {
                Log("[错误] 找不到移植层程序: " + VictoryExePath());
                return false;
            }
            return true;
        }

        private void LaunchGame()
        {
            SaveConfig();
            RetainLogs();
            if (!ValidatePaths()) return;

            // 清残留实例, 避免重复实例 3 秒内崩
            try
            {
                foreach (Process p in Process.GetProcessesByName("victory"))
                {
                    try { p.Kill(); } catch { }
                }
            }
            catch { }

            string args = BuildPlayArgs();
            Log("=== 启动游戏 ===");
            Log(VictoryExePath() + " " + args);

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = VictoryExePath();
                psi.Arguments = args;
                psi.WorkingDirectory = cfg.GameDir;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                ApplyEnv(psi);

                Process p = new Process();
                p.StartInfo = psi;
                p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                Log("[已启动] PID " + p.Id);
            }
            catch (Exception ex)
            {
                Log("[启动失败] " + ex.Message);
            }
        }

        private void RunPreload()
        {
            SaveConfig();
            RetainLogs();
            if (!ValidatePaths()) return;

            Log("=== 独立预热着色器(victory preload) ===");
            string args = "preload \"" + cfg.GameDir + "\"";
            Log(VictoryExePath() + " " + args);

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = VictoryExePath();
                psi.Arguments = args;
                psi.WorkingDirectory = cfg.GameDir;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                ApplyEnv(psi);
                psi.EnvironmentVariables.Remove("VICTORY_LOG_FILE");

                Process p = new Process();
                p.StartInfo = psi;
                p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                Log("[预热中] PID " + p.Id + ", 完成后可点开始游戏。");
            }
            catch (Exception ex)
            {
                Log("[预热失败] " + ex.Message);
            }
        }

        private void OpenLogs()
        {
            string logs = Path.Combine(cfg.VictoryDir, "logs");
            try
            {
                if (!Directory.Exists(logs)) Directory.CreateDirectory(logs);
                Process.Start("explorer.exe", logs);
            }
            catch (Exception ex) { Log("[打开日志目录失败] " + ex.Message); }
        }

        // 版本检查: 直连 GitHub 公开 Release API, 不依赖自建服务器; 网络失败静默跳过。
        // 只认 launcher-v 前缀的 tag, 避免把仓库里其他旧 Release 误判为启动器更新。
        private void CheckUpdate(bool manual)
        {
            lblVersion.Text = "检查更新中…";
            Thread t = new Thread(delegate()
            {
                string latest = null;
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(RepoLatestApi);
                    req.UserAgent = "ChaomiLauncher";
                    req.Timeout = 5000;
                    req.AllowAutoRedirect = true;
                    HttpWebResponse resp = (HttpWebResponse)req.GetResponse();
                    StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8);
                    string body = sr.ReadToEnd();
                    sr.Close();
                    resp.Close();
                    Match m = Regex.Match(body, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                    if (m.Success) latest = m.Groups[1].Value;
                }
                catch
                {
                    latest = null;
                }

                this.Invoke((MethodInvoker)delegate()
                {
                    bool isLauncherTag = latest != null && latest.StartsWith("launcher-v", StringComparison.Ordinal);
                    if (!isLauncherTag)
                    {
                        lblVersion.Text = "版本 " + LauncherTag;
                        if (manual) Log("[检查更新] 暂未查到启动器发布, 或网络不可达, 已跳过。");
                        return;
                    }
                    if (latest == LauncherTag)
                    {
                        lblVersion.Text = "版本 " + LauncherTag + " · 已是最新";
                        if (manual) Log("[检查更新] 当前已是最新。");
                    }
                    else
                    {
                        lblVersion.Text = "有新版: " + latest;
                        Log("[检查更新] 发现最新发布 " + latest + ", 下载: " + RepoReleasePage);
                        MessageBox.Show("发现启动器新版本: " + latest + Environment.NewLine +
                            "请到 Release 页面下载更新:" + Environment.NewLine + RepoReleasePage,
                            "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // GitHub API 走 HTTPS/TLS1.2
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
