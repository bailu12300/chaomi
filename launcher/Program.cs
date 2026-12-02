// =====================================================================
//  ChaomiLauncher — GTA6 Xbox 版 · VIctory 转译层 图形启动器
//  单文件 WinForms，.NET Framework 4.x 自带运行库，免安装免额外环境。
//  编译: 见同目录 build.ps1 (系统自带 csc.exe)
//
//  链路: 直调 victory.exe play ... (本机 05 release 已验证链路)
//  降级: 显卡非 RTX 40/50/60 系及更新 -> DLSS 关闭, 插帧强制 FSR3
//  插帧倍数上限 3x; 纹理显存占比 60% / 70% / 80% 三档
// =====================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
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
        // mandy(Leonida Continued) 移植层目录; 留空=启动器 exe 同目录下便携子文件夹 mandy\(绿色整包随包携带)。
        // 仅开发机/手动指定时填绝对路径, 该目录存在才覆盖便携默认。
        public string MandyDir = "";
        // 移植层类型: "mandy"(源码自编译, Leonida runtime) / "victory"(旧 victory.exe 线, 后备)。
        public string PortKind = "mandy";
        public string DataDir = "";
        public string CacheDir = "";
        public bool SeriesS = true;
        public string Res = "720";
        public string Dlss = "performance";
        public bool FrameGen = false;
        public string FgType = "auto";
        public int FgX = 2;
        // 光线追踪: off=关闭 / software=软件结构构建(-RayTracing, LEONIDA_BVH_BUILDER) / hwrt=DXR1.1 硬件光追 trial(-HardwareRT, LEONIDA_HW_RT)。
        // 光追与帧生成互斥: 脚本侧检测到 BVH/HW_RT 且开了插帧时会移除帧生成。
        public string RayTracing = "off";
        // PrecompileAll: 管线预热编全部历史创建过的管线(warm 不带 --used); 不勾则只编此前实际绘制到的 early 清单(warm --used, 快速档)。
        // 默认全量覆盖已知管线(不只用过的那一小部分); 全量首次很慢、占 GB 级磁盘, 从未绘制到的管线不进管线库, 仅落驱动缓存。
        public bool PrecompileAll = true;
        public int TextureRoom = 60;
        public bool Preload = false;
        // 游戏内面板: ShowPanel=启动即显示 F3 统计面板(LEONIDA_PANEL); ShowFpsLine=顶部 FPS 行(LEONIDA_FPS_LINE)。
        public bool ShowPanel = false;
        public bool ShowFpsLine = false;
        public int Fps = 25;
        public string Preset = "auto";
        public string UpstreamTag = "";
        public int UpstreamRank = 0;
        // 上次已提示过的上游最新提交 sha(仅用于避免重复提示, 不触发任何下载/编译)。
        public string UpstreamSeenSha = "";

        // 纹理显存占比白名单: 60/70/80。移植层按百分比接受预算, 读入非法/越界值时回退到基础档 60。
        public static int NormalizeTextureRoom(int v)
        {
            if (v == 60 || v == 70 || v == 80) return v;
            return 60;
        }

        // 光追档位白名单: 非法/越界值回退到关闭。
        public static string NormalizeRayTracing(string v)
        {
            if (v == "software" || v == "hwrt") return v;
            return "off";
        }

        // 渲染帧上限白名单: 20/25/30/60 锁帧, 1000 表示不限速(下发移植层时映射成 0); 非法值回退 30。
        public static int NormalizeFps(int v)
        {
            if (v == 20 || v == 25 || v == 30 || v == 60 || v == 1000) return v;
            return 30;
        }

        // 分辨率四档: 720 / 1080(1k) / 1440(2k) / 2160(4k); 旧配置的 4k、1080to1440 归一化到新档, 非法回退 720。
        public static string NormalizeRes(string v)
        {
            if (v == "1080" || v == "1440" || v == "2160" || v == "720") return v;
            if (v == "4k") return "2160";
            if (v == "1080to1440") return "1080";
            return "720";
        }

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
                    case "MandyDir": c.MandyDir = v; break;
                    case "PortKind": c.PortKind = v; break;
                    case "DataDir": c.DataDir = v; break;
                    case "CacheDir": c.CacheDir = v; break;
                    case "SeriesS": c.SeriesS = (v == "1"); break;
                    case "Res": c.Res = NormalizeRes(v); break;
                    case "Dlss": c.Dlss = v; break;
                    case "FrameGen": c.FrameGen = (v == "1"); break;
                    case "RayTracing": c.RayTracing = NormalizeRayTracing(v); break;
                    case "PrecompileAll": c.PrecompileAll = (v == "1"); break;
                    case "FgType": c.FgType = v; break;
                    case "FgX": c.FgX = int.Parse(v); break;
                    case "TextureRoom": { int tr; int.TryParse(v, out tr); c.TextureRoom = NormalizeTextureRoom(tr); break; }
                    case "Preload": c.Preload = (v == "1"); break;
                    case "ShowPanel": c.ShowPanel = (v == "1"); break;
                    case "ShowFpsLine": c.ShowFpsLine = (v == "1"); break;
                    case "Fps": c.Fps = int.Parse(v); break;
                    case "Preset": c.Preset = v; break;
                    case "UpstreamTag": c.UpstreamTag = v; break;
                    case "UpstreamRank": int.TryParse(v, out c.UpstreamRank); break;
                    case "UpstreamSeenSha": c.UpstreamSeenSha = v; break;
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
            sb.AppendLine("MandyDir=" + MandyDir);
            sb.AppendLine("PortKind=" + PortKind);
            sb.AppendLine("DataDir=" + DataDir);
            sb.AppendLine("CacheDir=" + CacheDir);
            sb.AppendLine("SeriesS=" + (SeriesS ? "1" : "0"));
            sb.AppendLine("Res=" + Res);
            sb.AppendLine("Dlss=" + Dlss);
            sb.AppendLine("FrameGen=" + (FrameGen ? "1" : "0"));
            sb.AppendLine("RayTracing=" + RayTracing);
            sb.AppendLine("PrecompileAll=" + (PrecompileAll ? "1" : "0"));
            sb.AppendLine("FgType=" + FgType);
            sb.AppendLine("FgX=" + FgX);
            sb.AppendLine("TextureRoom=" + TextureRoom);
            sb.AppendLine("Preload=" + (Preload ? "1" : "0"));
            sb.AppendLine("ShowPanel=" + (ShowPanel ? "1" : "0"));
            sb.AppendLine("ShowFpsLine=" + (ShowFpsLine ? "1" : "0"));
            sb.AppendLine("Fps=" + Fps);
            sb.AppendLine("UpstreamTag=" + UpstreamTag);
            sb.AppendLine("UpstreamRank=" + UpstreamRank);
            sb.AppendLine("UpstreamSeenSha=" + UpstreamSeenSha);
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
    }

    // ---------------------------- 主窗口 ----------------------------
    public class MainForm : Form
    {
        // 本地版本标签(与 GitHub Release tag 一致); 版本检查直连 GitHub 公开 API, 无自建服务器
        public const string LauncherTag = "launcher-v26.1202.012";
        private const string RepoLatestApi = "https://api.github.com/repos/bailu12300/chaomi/releases/latest";
        private const string RepoReleasePage = "https://github.com/bailu12300/chaomi/releases";
        // 启动器日志: 单文件达 500MB 即滚动轮转, 保留 5 份归档; 内容完整落盘不截断、不上传。
        private const long LogFileMaxBytes = 500L * 1024 * 1024;
        private const int LogArchiveKeep = 5;
        // runtime 运行日志(play-*.log 等非启动器自身日志)总量回收上限, 超出按最旧清理; 不做任何自动上传。
        private const long RuntimeLogLimitBytes = 500L * 1024 * 1024;
        // 上游源码仓库: 只读监听最新提交, 不自动下载/编译/替换。
        private const string UpstreamCommitsApi = "https://api.github.com/repos/ProjectLeonida/mandy/commits?per_page=10";
        private const string UpstreamRepoPage = "https://github.com/ProjectLeonida/mandy";
        // 抖音推广: 每次打开启动器自动弹出名片窗, 二维码内嵌在 exe 资源里; 按钮用浏览器打开主页。
        // 主页直链(含 sec_uid)拿到后替换 DouyinUrl; 现先用抖音号搜索页兜底。
        private const string DouyinUrl = "https://www.douyin.com/search?keyword=82458558400";
        private const string DouyinTitle = "关注抖音";
        private const string DouyinName = "只因zhiyin";
        private const string DouyinId = "82458558400";

        private LauncherConfig cfg;
        private bool dlssCapable;
        private string gpuName = "(未检测到显卡)";
        private bool hagsOn;
        private string osInfo = "";
        private string cpuInfo = "";
        private string memInfo = "";
        private long vramMiB;
        private double memGb;
        private double availGb;
        private bool mobileGpu;

        private Button btnCheck, btnPack, btnGamepad, btnDlssFsr;
        private Label lblVersion, lblPrivacy, lblSys, lblCpuMem, lblReq, lblCache, lblDisclaimer;

        // 路径控件
        private TextBox txtGameDir, txtVictoryDir, txtDataDir, txtCacheDir;
        private ComboBox cboExe;
        private Label lblExeVer, lblDirLabel, lblExeLabel;
        // 画质控件
        private CheckBox chkSeriesS, chkFrameGen, chkPreload, chkShowPanel, chkShowFpsLine, chkPrecompileAll;
        private ComboBox cboRes, cboDlss, cboFgType, cboFgX, cboTexture, cboFps, cboRayTracing;
        private bool uiLoading;
        private Label lblGpu, lblHags, lblFgNote, lblKeyHint;
        private TextBox txtLog;
        private Button btnLaunch, btnPreload, btnOpenLogs, btnClearWarm, btnShadersOnly, btnPipelinesOnly;
        // 预热忙闲标志: 避免启动前预热/手动预热/退出后补编重叠; postWarmArmed 防止一次会话重复挂监控。
        private bool warmBusy;
        private bool postWarmArmed;
        // 退出后补编闭环状态: postWarmDone 本轮已成功入库; postWarmTried 本轮已尝试(防关窗兜底重复触发);
        // gameSeen 监控是否观察到过游戏进程; warmGuard 保护忙闲/状态标志并发; logLock 串行写日志文件。
        private bool postWarmDone;
        private bool postWarmTried;
        private bool gameSeen;
        private readonly object warmGuard = new object();
        private readonly object logLock = new object();
        // 上游源码只读监听: 状态行 + 更新内容列表 + 刷新/打开仓库入口; 不做任何下载/编译/替换。
        private Label lblUpstream;
        private TextBox txtUpstreamNotes;
        private Button btnUpstreamRefresh, btnUpstreamPage;
        private System.Windows.Forms.Timer upstreamTimer;

        private static string ConfigPath()
        {
            return Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "config.ini");
        }

        public MainForm()
        {
            this.Icon = LoadAppIcon();
            bool firstRun = !File.Exists(ConfigPath());
            cfg = LauncherConfig.Load(ConfigPath());
            // 记忆目录无效时, 按包内特征文件自动扫描定位游戏目录; 找不到保留空, 由用户手动浏览
            if (!Directory.Exists(cfg.GameDir) || !File.Exists(Path.Combine(cfg.GameDir, "game_scarlett_master.exe")))
            {
                string found = LocateGameDir();
                if (found != null) cfg.GameDir = found;
            }
            DetectHardware();
            // 首次启动(无本地配置)给低配套默认: 720p / performance / 关插帧 / 纹理 60 / 25 帧; 已有配置尊重用户手选, 不覆盖
            if (firstRun)
            {
                cfg.Res = "720";
                cfg.SeriesS = true;
                cfg.Dlss = "performance";
                cfg.FrameGen = false;
                cfg.FgType = "auto";
                cfg.FgX = 2;
                cfg.TextureRoom = 60;
                cfg.Fps = 25;
            }

            // 软件层面准入拦截: AMD / 移动版 / 显存不足 / 内存不足 一律不进主界面, 弹窗 10 秒后自动退出
            string rejectWhy;
            if (!CheckRequirements(out rejectWhy))
            {
                ShowRejectExit(rejectWhy);
                return;
            }

            BuildUi();
            LoadToUi();
            ApplyLock();
            // 版本检查只在手动点击“检查更新”按钮时触发, 不在启动时自动联网。
            // 抖音名片不再启动自动弹出, 入口放在菜单「帮助」里手动打开。
            // 每次开启动器先校验预热缓存: 与当前移植层不符就清旧缓存并后台两段重编。
            this.Shown += OnShownAutoCheck;
        }

        // 启动后自检: mandy 线按层指纹判定预热缓存; 缺失/层变更 → 后台清旧缓存并重编, 就绪则直接放行。
        private void OnShownAutoCheck(object sender, EventArgs e)
        {
            this.Shown -= OnShownAutoCheck;
            StartUpstreamWatch();
            if (!IsMandy) return;
            SaveConfig();
            if (!ValidatePaths())
            {
                Log("[自检] 路径或移植层未就绪, 跳过自动预热; 请先核对目录后再手动预热。");
                RefreshCacheLabel();
                return;
            }
            try { Directory.CreateDirectory(MandyCacheRoot()); } catch { }

            if (!MandyWarmStale())
            {
                Log("[自检] 预热缓存与当前移植层一致, 无需重编。");
                RefreshCacheLabel();
                return;
            }

            Log("[自检] 预热缓存缺失或移植层已变更, 自动清理旧缓存并在后台重新预热(请勿关闭启动器)...");
            RefreshCacheLabel();
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                try { RunMandyPreloadCore(true); }
                catch (Exception ex) { Log("[自检预热失败] " + ex.Message); }
                try { this.Invoke((MethodInvoker)RefreshCacheLabel); } catch { }
            });
            t.IsBackground = true;
            t.Start();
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

            // 显存: 注册表 QWORD qwMemorySize(字节), 按主显卡名匹配, 否则取最大一块
            try
            {
                RegistryKey clsKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
                if (clsKey != null)
                {
                    foreach (string sub in clsKey.GetSubKeyNames())
                    {
                        if (!Regex.IsMatch(sub, @"^\d{4}$")) continue;
                        RegistryKey sk = clsKey.OpenSubKey(sub);
                        if (sk == null) continue;
                        string desc = (sk.GetValue("DriverDesc") as string) ?? "";
                        object qw = sk.GetValue("HardwareInformation.qwMemorySize");
                        sk.Close();
                        if (qw == null) continue;
                        long mib = Convert.ToInt64(qw) / 1024 / 1024;
                        if (gpuName.IndexOf(desc, StringComparison.OrdinalIgnoreCase) >= 0 || mib > vramMiB) vramMiB = mib;
                    }
                    clsKey.Close();
                }
            }
            catch { }

            mobileGpu = IsMobileGpu(gpuName);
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

            CollectSystemInfo();
        }

        // 系统版本 / CPU / 内存采集(注册表 + WMI)
        private void CollectSystemInfo()
        {
            // OS 版本: 注册表读真实 Build(Environment.OSVersion 在无 manifest 时会回退 6.2)
            try
            {
                RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                if (k != null)
                {
                    string product = (k.GetValue("ProductName") as string) ?? "Windows";
                    string ver = (k.GetValue("DisplayVersion") as string) ?? "";
                    string build = (k.GetValue("CurrentBuild") as string) ?? "";
                    object ubr = k.GetValue("UBR");
                    string buildFull = build + (ubr != null ? ("." + ubr.ToString()) : "");
                    string arch = Environment.Is64BitOperatingSystem ? "64位" : "32位";
                    osInfo = product + " " + ver + " (Build " + buildFull + ", " + arch + ")";
                    k.Close();
                }
            }
            catch { osInfo = "Windows (版本读取失败)"; }

            // CPU
            try
            {
                ManagementObjectSearcher cs = new ManagementObjectSearcher("SELECT Name,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor");
                foreach (ManagementObject o in cs.Get())
                {
                    string name = (o["Name"] as string) ?? "CPU";
                    object cores = o["NumberOfCores"];
                    object threads = o["NumberOfLogicalProcessors"];
                    cpuInfo = name.Trim() + "  " + cores + "核 / " + threads + "线程";
                    break;
                }
            }
            catch { cpuInfo = "CPU 读取失败"; }

            // 物理内存: 总量 + 当前可用(日志 memory pressure 多为运行时可用内存被后台占满, 准入只看总量不够)
            try
            {
                ManagementObjectSearcher ms = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
                foreach (ManagementObject o in ms.Get())
                {
                    memGb = Convert.ToDouble(o["TotalPhysicalMemory"]) / 1024.0 / 1024.0 / 1024.0;
                    break;
                }
                ManagementObjectSearcher mo = new ManagementObjectSearcher("SELECT FreePhysicalMemory FROM Win32_OperatingSystem");
                foreach (ManagementObject o in mo.Get())
                {
                    availGb = Convert.ToDouble(o["FreePhysicalMemory"]) / 1024.0 / 1024.0; // KB -> GB
                    break;
                }
                memInfo = "内存 " + Math.Round(memGb, 1) + " GB · 可用 " + Math.Round(availGb, 1) + " GB";
            }
            catch { memInfo = "内存读取失败"; }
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

        // 笔记本 / 移动版显卡(含 Laptop / Mobile / Notebook / MAX-Q 等字样), 一律不支持
        private static bool IsMobileGpu(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return Regex.IsMatch(name, @"Laptop|Mobile|Notebook|MAX-?Q|移动|笔记本", RegexOptions.IgnoreCase);
        }

        // AMD / Radeon / ATI 显卡: 本移植层不开放, 不论显存大小一律拒绝
        private static bool IsAmdCard(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return Regex.IsMatch(name, @"AMD|Radeon|ATI|Instinct|Ryzen\s?7\s?3|Ryzen\s?9\s?7", RegexOptions.IgnoreCase);
        }

        // 运行准入: 仅台式机、显存 8GB 档及以上、物理内存 32GB 档及以上放行。
        // 阈值留余量适配系统可用容量(标称 32G 显示约 31.8G, 标称 8G 显示约 8151MiB)。
        private bool CheckRequirements(out string reason)
        {
            reason = "";
            if (IsAmdCard(gpuName))
            {
                reason = "检测到 AMD 显卡(" + gpuName + ")。本移植层仅支持 NVIDIA RTX 40 系及更新台式机显卡, AMD 不论显存大小均不开放, 已拒绝运行。";
                return false;
            }
            if (mobileGpu)
            {
                reason = "检测到笔记本 / 移动版显卡(" + gpuName + ")。本移植层仅支持台式机显卡, 已拒绝启动。";
                return false;
            }
            if (vramMiB > 0 && vramMiB < 7600)
            {
                reason = "显存不足: 检测到 " + vramMiB + " MiB, 需要 8GB 及以上台式机显卡, 已拒绝启动。";
                return false;
            }
            if (memGb > 0 && memGb < 30)
            {
                reason = "内存不足: 检测到 " + Math.Round(memGb, 1) + " GB, 需要 32GB 及以上内存, 已拒绝启动。";
                return false;
            }
            return true;
        }

        // 准入拒绝: 弹倒计时窗, 10 秒后自动关闭并退出程序
        private void ShowRejectExit(string reason)
        {
            using (RejectDialog dlg = new RejectDialog(reason))
            {
                dlg.ShowDialog();
            }
            Application.Exit();
        }

        // 10 秒倒计时拒绝窗: 到点自动关闭, 由调用方退出程序
        private class RejectDialog : Form
        {
            private int left = 10;
            public RejectDialog(string reason)
            {
                this.Text = "不满足运行条件";
                this.Width = 480;
                this.Height = 230;
                this.StartPosition = FormStartPosition.CenterScreen;
                this.FormBorderStyle = FormBorderStyle.FixedDialog;
                this.MaximizeBox = false;
                this.MinimizeBox = false;
                this.Font = new Font("Microsoft YaHei", 9F);

                Label lblMsg = new Label();
                lblMsg.Left = 22; lblMsg.Top = 22; lblMsg.Width = 420; lblMsg.Height = 90;
                lblMsg.ForeColor = Color.DarkRed;
                lblMsg.Text = reason;
                this.Controls.Add(lblMsg);

                Label lblCount = new Label();
                lblCount.Left = 22; lblCount.Top = 130; lblCount.Width = 420;
                lblCount.Font = new Font("Microsoft YaHei", 10F, FontStyle.Bold);
                this.Controls.Add(lblCount);

                System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
                timer.Interval = 1000;
                timer.Tick += delegate
                {
                    left--;
                    if (left <= 0) { timer.Stop(); this.Close(); return; }
                    lblCount.Text = left + " 秒后自动关闭...";
                };
                lblCount.Text = left + " 秒后自动关闭...";
                timer.Start();
            }
        }

        // ---------------------------- UI 搭建 ----------------------------
        private void BuildUi()
        {
            this.Text = "ChaomiLauncher · GTA6 Xbox 移植启动器";
            this.Width = 1000;
            this.Height = 860;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = new Font("Microsoft YaHei", 9.5F);
            this.MinimumSize = new Size(960, 800);

            // 不再使用传统下拉菜单栏: 所有操作入口以平铺按钮直接放在各页签内, 一眼可见可点。

            // ---- 底部日志通栏(拉高, 留足滚动查看空间) ----
            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 260;
            this.Controls.Add(bottom);

            lblDisclaimer = new Label();
            lblDisclaimer.Text = "声明: 本项目为开源学习用途, 仅供个人研究测试, 禁止商业盈利、二次售卖或用于任何付费服务。";
            lblDisclaimer.Location = new Point(12, 6);
            lblDisclaimer.Width = 960;
            lblDisclaimer.ForeColor = Color.Firebrick;
            bottom.Controls.Add(lblDisclaimer);

            lblPrivacy = new Label();
            lblPrivacy.Text = "隐私: 本启动器不自动上传日志或本机数据; 检查更新仅取 GitHub 公开版本号。反馈问题请用「打包日志」手动导出后自行提交。";
            lblPrivacy.Location = new Point(12, 28);
            lblPrivacy.Width = 960;
            lblPrivacy.ForeColor = Color.DimGray;
            bottom.Controls.Add(lblPrivacy);

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.MaxLength = 0;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.Location = new Point(12, 54);
            txtLog.Size = new Size(960, 200);
            txtLog.Font = new Font("Consolas", 9F);
            bottom.Controls.Add(txtLog);

            // ---- 主体分页 ----
            TabControl tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            this.Controls.Add(tabs);

            // ===== 页签: 启动 =====
            TabPage pageStart = new TabPage("启动");
            tabs.TabPages.Add(pageStart);

            // ===== 上游源码更新(只读监听: 只查询公开提交并展示, 不下载/编译/替换) =====
            GroupBox gbUpstream = NewGroup("上游源码更新 · 仅监听", 12, 12, 960, 118);
            pageStart.Controls.Add(gbUpstream);

            lblUpstream = new Label();
            lblUpstream.Text = "正在查询上游最新提交…";
            lblUpstream.Location = new Point(16, 24);
            lblUpstream.Width = 700;
            lblUpstream.ForeColor = Color.DimGray;
            gbUpstream.Controls.Add(lblUpstream);

            btnUpstreamRefresh = new Button();
            btnUpstreamRefresh.Text = "刷新";
            btnUpstreamRefresh.Location = new Point(730, 20);
            btnUpstreamRefresh.Size = new Size(100, 30);
            btnUpstreamRefresh.Click += delegate { CheckUpstream(true); };
            gbUpstream.Controls.Add(btnUpstreamRefresh);

            btnUpstreamPage = new Button();
            btnUpstreamPage.Text = "打开仓库";
            btnUpstreamPage.Location = new Point(838, 20);
            btnUpstreamPage.Size = new Size(110, 30);
            btnUpstreamPage.Click += delegate { try { Process.Start(UpstreamRepoPage); } catch { } };
            gbUpstream.Controls.Add(btnUpstreamPage);

            txtUpstreamNotes = new TextBox();
            txtUpstreamNotes.Multiline = true;
            txtUpstreamNotes.ReadOnly = true;
            txtUpstreamNotes.MaxLength = 0;
            txtUpstreamNotes.ScrollBars = ScrollBars.Vertical;
            txtUpstreamNotes.Location = new Point(16, 56);
            txtUpstreamNotes.Size = new Size(932, 50);
            txtUpstreamNotes.Font = new Font("Consolas", 9F);
            gbUpstream.Controls.Add(txtUpstreamNotes);

            GroupBox gbPath = NewGroup("路径与目录", 12, 130, 960, 176);
            pageStart.Controls.Add(gbPath);
            _parent = gbPath;
            int py = 30;

            RowLabel("游戏目录", 16, py);
            txtGameDir = NewTextBox(172, py, 600);
            Button b1 = BrowseButton(790, py);
            b1.Click += delegate { BrowseGame(); };
            py += 38;

            lblDirLabel = RowLabel("移植层目录", 16, py);
            txtVictoryDir = NewTextBox(172, py, 600);
            Button b2 = BrowseButton(790, py);
            b2.Click += delegate { BrowseVictory(); };
            py += 38;

            // 移植层已固化 mandy: 运行时固定 leonida.exe, 不再提供下拉切换/版本标注, 该行不占位。
            lblExeLabel = RowLabel("运行时", 16, py);
            lblExeLabel.Visible = false;
            cboExe = new ComboBox();
            cboExe.DropDownStyle = ComboBoxStyle.DropDownList;
            cboExe.Location = new Point(172, py);
            cboExe.Width = 170;
            cboExe.SelectedIndexChanged += delegate { RefreshExeVer(); };
            lblExeVer = new Label();
            lblExeVer.Location = new Point(352, py + 3);
            lblExeVer.Width = 300;
            lblExeVer.ForeColor = Color.DimGray;

            RowLabel("数据目录", 16, py);
            txtDataDir = NewTextBox(172, py, 600);
            Button bData = BrowseButton(790, py);
            bData.Click += delegate { BrowseDataDir(); };
            py += 38;

            RowLabel("预热缓存", 16, py);
            txtCacheDir = NewTextBox(172, py, 600);
            Button bCache = BrowseButton(790, py);
            bCache.Click += delegate { BrowseCacheDir(); };

            GroupBox gbAction = NewGroup("操作", 12, 354, 960, 184);
            pageStart.Controls.Add(gbAction);
            _parent = gbAction;

            btnPreload = new Button();
            btnPreload.Text = "预编译(着色器+管线)";
            btnPreload.Location = new Point(16, 28);
            btnPreload.Size = new Size(160, 38);
            btnPreload.Click += delegate { RunPreload(); };
            gbAction.Controls.Add(btnPreload);

            btnClearWarm = new Button();
            btnClearWarm.Text = "清缓存重预热";
            btnClearWarm.Location = new Point(188, 28);
            btnClearWarm.Size = new Size(160, 38);
            btnClearWarm.Click += delegate { ClearWarmAndPreload(); };
            gbAction.Controls.Add(btnClearWarm);

            btnCheck = new Button();
            btnCheck.Text = "检查更新";
            btnCheck.Location = new Point(16, 80);
            btnCheck.Size = new Size(108, 36);
            btnCheck.Click += delegate { CheckUpdate(true); };
            gbAction.Controls.Add(btnCheck);

            btnPack = new Button();
            btnPack.Text = "打包日志";
            btnPack.Location = new Point(132, 80);
            btnPack.Size = new Size(108, 36);
            btnPack.Click += delegate { PackLogs(); };
            gbAction.Controls.Add(btnPack);

            btnOpenLogs = new Button();
            btnOpenLogs.Text = "打开日志";
            btnOpenLogs.Location = new Point(248, 80);
            btnOpenLogs.Size = new Size(108, 36);
            btnOpenLogs.Click += delegate { OpenLogs(); };
            gbAction.Controls.Add(btnOpenLogs);

            btnGamepad = new Button();
            btnGamepad.Text = "手柄测试";
            btnGamepad.Location = new Point(364, 80);
            btnGamepad.Size = new Size(108, 36);
            btnGamepad.Click += delegate { OpenGamepad(); };
            gbAction.Controls.Add(btnGamepad);

            btnDlssFsr = new Button();
            btnDlssFsr.Text = "DLSS/FSR";
            btnDlssFsr.Location = new Point(480, 80);
            btnDlssFsr.Size = new Size(108, 36);
            btnDlssFsr.Click += delegate { OpenRuntime(); };
            gbAction.Controls.Add(btnDlssFsr);

            btnLaunch = new Button();
            btnLaunch.Text = "开始游戏";
            btnLaunch.Location = new Point(772, 66);
            btnLaunch.Size = new Size(172, 50);
            btnLaunch.Font = new Font("Microsoft YaHei", 11.5F, FontStyle.Bold);
            btnLaunch.Click += delegate { LaunchGame(); };
            gbAction.Controls.Add(btnLaunch);

            // 缓存 / 存档入口平铺在第三行
            Button btnCacheDir = new Button();
            btnCacheDir.Text = "打开缓存目录";
            btnCacheDir.Location = new Point(16, 124);
            btnCacheDir.Size = new Size(160, 36);
            btnCacheDir.Click += delegate { OpenDirectory(MandyCacheRoot(), "预热缓存"); };
            gbAction.Controls.Add(btnCacheDir);

            Button btnSaveDir = new Button();
            btnSaveDir.Text = "打开存档目录";
            btnSaveDir.Location = new Point(188, 124);
            btnSaveDir.Size = new Size(160, 36);
            btnSaveDir.Click += delegate { OpenDirectory(MandyDataDir(), "数据存档"); };
            gbAction.Controls.Add(btnSaveDir);

            Button btnClearCache = new Button();
            btnClearCache.Text = "清预热缓存(不删存档)";
            btnClearCache.Location = new Point(360, 124);
            btnClearCache.Size = new Size(180, 36);
            btnClearCache.Click += delegate { ClearMandyWarmCache(); };
            gbAction.Controls.Add(btnClearCache);

            // 两段预编译可单独触发/观察: 着色器翻译(shaders) 与 管线编译(warm) 各一个入口, 与一键全跑并排第一行。
            btnShadersOnly = new Button();
            btnShadersOnly.Text = "仅编译着色器";
            btnShadersOnly.Location = new Point(360, 28);
            btnShadersOnly.Size = new Size(140, 38);
            btnShadersOnly.Click += delegate { RunShadersOnly(); };
            gbAction.Controls.Add(btnShadersOnly);

            btnPipelinesOnly = new Button();
            btnPipelinesOnly.Text = "仅编译管线";
            btnPipelinesOnly.Location = new Point(512, 28);
            btnPipelinesOnly.Size = new Size(140, 38);
            btnPipelinesOnly.Click += delegate { RunPipelinesOnly(); };
            gbAction.Controls.Add(btnPipelinesOnly);

            // ===== 页签: 画质 =====
            TabPage pageQuality = new TabPage("画质");
            tabs.TabPages.Add(pageQuality);
            GroupBox gbQ = NewGroup("画质与链路", 12, 12, 960, 540);
            pageQuality.AutoScroll = true;
            pageQuality.Controls.Add(gbQ);
            _parent = gbQ;
            int qy = 30;

            RowLabel("主机档位", 16, qy);
            chkSeriesS = new CheckBox();
            chkSeriesS.Text = "Series S(输出 1080; 随分辨率自动配对: 720/1080→S, 1440/2160→X)";
            chkSeriesS.Location = new Point(172, qy + 2);
            chkSeriesS.Width = 520;
            gbQ.Controls.Add(chkSeriesS);
            qy += 38;

            cboRes = AddCombo("输出分辨率", 172, qy, new string[] { "720", "1080", "1440", "2160" },
                new string[] {
                    "720p · 1280×720 缩放渲染(显存 5–6GB, 低配首选)",
                    "1080p(1k) · 原生 1920×1080(显存 7–8GB)",
                    "1440p(2k) · 原生 2560×1440(显存 10–12GB)",
                    "2160p(4k) · 原生 3840×2160(显存 12GB+)"
                });
            cboRes.SelectedIndexChanged += ResChanged;
            qy += 38;

            cboDlss = AddCombo("DLSS 超分", 172, qy, new string[] { "off", "performance", "balanced", "quality", "ultraperformance", "dlaa" },
                new string[] {
                    "off · 关闭(走游戏自带 FSR)",
                    "performance · 性能(内部 0.5×)",
                    "balanced · 平衡(内部 0.58×)",
                    "quality · 质量(内部 0.67×)",
                    "ultraperformance · 超级性能(内部 0.33×)",
                    "dlaa · DLAA 原生抗锯齿(不放大)"
                });
            qy += 38;

            RowLabel("帧生成", 16, qy);
            chkFrameGen = new CheckBox();
            chkFrameGen.Text = "启用插帧";
            chkFrameGen.Location = new Point(172, qy + 2);
            chkFrameGen.Width = 90;
            chkFrameGen.CheckedChanged += delegate { ApplyLock(); };
            gbQ.Controls.Add(chkFrameGen);
            cboFgType = new ComboBox();
            cboFgType.DropDownStyle = ComboBoxStyle.DropDownList;
            cboFgType.Location = new Point(272, qy);
            cboFgType.Width = 200;
            // 移植层无"强制 DLSS/FSR 后端"开关: 后端由本机携带的 SDK 运行时自动探测(Streamline → DLSS FG,
            // 否则 FidelityFX → FSR3 FG)。这里只保留自动项, 避免下拉选了却不生效。
            cboFgType.Items.AddRange(new object[] {
                new ComboItem("auto", "后端自动 · 按本机运行时(DLSS 优先, 回落 FSR3)")
            });
            gbQ.Controls.Add(cboFgType);
            cboFgX = new ComboBox();
            cboFgX.DropDownStyle = ComboBoxStyle.DropDownList;
            cboFgX.Location = new Point(482, qy);
            cboFgX.Width = 100;
            cboFgX.Items.AddRange(new object[] { "2× 插帧", "3× 插帧" });
            gbQ.Controls.Add(cboFgX);
            qy += 38;

            cboRayTracing = AddCombo("光线追踪", 172, qy, new string[] { "off", "software", "hwrt" },
                new string[] {
                    "off · 关闭(无结构构建/硬件光追, 负载最低, 低配首选)",
                    "software · 软件光追(结构由 CPU 构建, -RayTracing; 首次编译慢, 负载高)",
                    "hwrt · 硬件光追 trial(DXR1.1 走光追核心, -HardwareRT; 首次需重编译, 8GB 卡慎开)"
                });
            cboRayTracing.SelectedIndexChanged += delegate { ApplyLock(); };
            qy += 38;

            chkPrecompileAll = new CheckBox();
            chkPrecompileAll.Text = "全量编译管线(编全部已知历史管线, 覆盖不只已用到的; 首次很慢且占 GB 级。默认勾选; 不勾则只编已用到的管线, 快速档)";
            chkPrecompileAll.Location = new Point(172, qy);
            chkPrecompileAll.Width = 600;
            gbQ.Controls.Add(chkPrecompileAll);
            qy += 38;

            cboTexture = AddCombo("纹理显存占比", 172, qy, new string[] { "60", "70", "80" },
                new string[] { "60% · 基础档(8GB 卡默认, 最稳)", "70% · 稳妥(留显存给插帧)", "80% · 纹理更饱满" });
            qy += 38;

            cboFps = AddCombo("渲染帧上限", 172, qy, new string[] { "20", "25", "30", "60", "1000" },
                new string[] { "20 fps · 低配稳帧", "25 fps · 20~30 间平滑档", "30 fps · 省电稳定", "60 fps · 更流畅", "1000 · 不限速" });
            qy += 38;

            chkPreload = new CheckBox();
            chkPreload.Text = "启动前预热着色器(已有缓存自动跳过; 首次/更新驱动后建议勾)";
            chkPreload.Location = new Point(172, qy);
            chkPreload.Width = 600;
            gbQ.Controls.Add(chkPreload);
            // mandy 线预热由启动器按钮/开机自检编排, 此框不显示也不占位, 避免画质页留空行。
            if (!IsMandy) qy += 38;

            chkShowPanel = new CheckBox();
            chkShowPanel.Text = "启动即显示 F3 统计面板(帧率 / 帧时间 / 显存占用)";
            chkShowPanel.Location = new Point(172, qy);
            chkShowPanel.Width = 600;
            gbQ.Controls.Add(chkShowPanel);
            qy += 38;

            chkShowFpsLine = new CheckBox();
            chkShowFpsLine.Text = "顶部显示 FPS 行";
            chkShowFpsLine.Location = new Point(172, qy);
            chkShowFpsLine.Width = 600;
            gbQ.Controls.Add(chkShowFpsLine);
            qy += 38;

            lblKeyHint = SmallLabel("游戏内按键: F1 = 设置菜单(超分/插帧/帧上限/锐度等) · F3 = 统计面板", 16, qy);
            lblKeyHint.Width = 900;
            lblKeyHint.ForeColor = Color.DimGray;
            qy += 30;

            lblFgNote = SmallLabel("", 16, qy);
            lblFgNote.Width = 900;
            lblFgNote.ForeColor = Color.DarkRed;

            // ===== 页签: 硬件与准入 =====
            TabPage pageHw = new TabPage("硬件与准入");
            tabs.TabPages.Add(pageHw);
            GroupBox gbHw = NewGroup("硬件 / 运行条件", 12, 12, 960, 284);
            pageHw.Controls.Add(gbHw);
            _parent = gbHw;
            int hy = 30;
            lblGpu = SmallLabel("", 16, hy); lblGpu.Width = 930; hy += 32;
            lblHags = SmallLabel("", 16, hy); lblHags.Width = 930; hy += 32;
            lblSys = SmallLabel("", 16, hy); lblSys.Width = 930; hy += 32;
            lblCpuMem = SmallLabel("", 16, hy); lblCpuMem.Width = 440;
            lblVersion = SmallLabel("", 470, hy); lblVersion.Width = 300; lblVersion.ForeColor = Color.DimGray;
            hy += 32;
            lblReq = SmallLabel("", 16, hy); lblReq.Width = 930; hy += 32;
            lblCache = SmallLabel("", 16, hy); lblCache.Width = 930;

            // 帮助类入口平铺在硬件页底部
            Button btnAbout = new Button();
            btnAbout.Text = "关于";
            btnAbout.Location = new Point(16, 236);
            btnAbout.Size = new Size(108, 32);
            btnAbout.Click += delegate { MessageBox.Show(this, "ChaomiLauncher\n版本 " + LauncherTag.Replace("launcher-", ""), "关于"); };
            gbHw.Controls.Add(btnAbout);

            Button btnPromo = new Button();
            btnPromo.Text = "抖音名片";
            btnPromo.Location = new Point(132, 236);
            btnPromo.Size = new Size(108, 32);
            btnPromo.Click += delegate { ShowPromo(); };
            gbHw.Controls.Add(btnPromo);

            Button btnCopyDyin = new Button();
            btnCopyDyin.Text = "复制抖音号";
            btnCopyDyin.Location = new Point(248, 236);
            btnCopyDyin.Size = new Size(108, 32);
            btnCopyDyin.Click += delegate { CopyDouyin(); };
            gbHw.Controls.Add(btnCopyDyin);

            this.FormClosing += delegate
            {
                SaveConfig();
                try { PostGameWarmupFallback(); } catch { }
            };
        }

        // 当前辅助方法把控件挂到的父容器(GroupBox / TabPage); 搭建时按需切换。
        private Control _parent;

        private Label SmallLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Width = 180;
            _parent.Controls.Add(l);
            return l;
        }

        // 同行行标签: 固定宽、右对齐、垂直居中, 与右侧控件对齐到同一基线
        private Label RowLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Width = 140;
            l.TextAlign = ContentAlignment.MiddleRight;
            _parent.Controls.Add(l);
            return l;
        }

        private TextBox NewTextBox(int x, int y, int w)
        {
            TextBox t = new TextBox();
            t.Location = new Point(x, y);
            t.Width = w;
            _parent.Controls.Add(t);
            return t;
        }

        private ComboBox AddCombo(string label, int x, int y, string[] values, string[] disp)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Location = new Point(x, y);
            c.Width = 320;
            for (int i = 0; i < values.Length; i++)
            {
                c.Items.Add(new ComboItem(values[i], disp[i]));
            }
            _parent.Controls.Add(c);
            RowLabel(label, 16, y);
            return c;
        }

        private Button BrowseButton(int x, int y)
        {
            Button b = new Button();
            b.Text = "浏览…";
            b.Location = new Point(x, y);
            b.Width = 96;
            b.Height = 32;
            _parent.Controls.Add(b);
            return b;
        }

        // 分区容器: 一块带标题边框的分组, 内部控件相对它定位; 由调用者挂到对应页签/面板。
        private GroupBox NewGroup(string text, int x, int y, int w, int h)
        {
            GroupBox g = new GroupBox();
            g.Text = text;
            g.Location = new Point(x, y);
            g.Size = new Size(w, h);
            g.Font = new Font("Microsoft YaHei", 9.5F, FontStyle.Bold);
            return g;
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
            uiLoading = true;
            txtGameDir.Text = cfg.GameDir;
            txtDataDir.Text = cfg.DataDir;
            txtCacheDir.Text = cfg.CacheDir;
            if (IsMandy)
            {
                lblDirLabel.Text = "移植层目录";
                lblExeLabel.Text = "运行时";
                txtVictoryDir.Text = RuntimeDir();
                cboExe.Items.Clear();
                cboExe.Items.Add("leonida.exe");
                cboExe.Text = "leonida.exe";
            }
            else
            {
                lblDirLabel.Text = "移植层目录";
                lblExeLabel.Text = "移植层程序";
                txtVictoryDir.Text = cfg.VictoryDir;
                RefreshExeList();
                cboExe.Text = cfg.VictoryExe;
            }
            RefreshExeVer();
            // 分辨率归一化; 主机档位随分辨率配对(720/1080→S, 1440/2160→X)
            cfg.Res = LauncherConfig.NormalizeRes(cfg.Res);
            cfg.SeriesS = ResolvesSeriesS(cfg.Res);
            chkSeriesS.Checked = cfg.SeriesS;
            SelectCombo(cboRes, cfg.Res);
            SelectCombo(cboDlss, cfg.Dlss);
            chkFrameGen.Checked = cfg.FrameGen;
            SelectCombo(cboRayTracing, cfg.RayTracing);
            chkPrecompileAll.Checked = cfg.PrecompileAll;
            SelectCombo(cboFgType, cfg.FgType);
            cboFgX.SelectedIndex = cfg.FgX == 3 ? 1 : 0;
            SelectCombo(cboTexture, cfg.TextureRoom.ToString());
            SelectCombo(cboFps, cfg.Fps.ToString());
            chkPreload.Checked = cfg.Preload;
            chkShowPanel.Checked = cfg.ShowPanel;
            chkShowFpsLine.Checked = cfg.ShowFpsLine;
            // mandy 线预热由启动器按钮编排(着色器→管线), 不再靠此开关; victory 线保留该选项
            chkPreload.Visible = !IsMandy;
            uiLoading = false;

            string vram = vramMiB > 0 ? "  显存 " + vramMiB + " MiB" : "";
            lblGpu.Text = "显卡: " + gpuName + vram + "    DLSS: " + (dlssCapable ? "支持(RTX 40 系及更新)" : "不支持(将自动降级 FSR3)");
            lblHags.Text = "硬件加速 GPU 计划(HAGS): " + (hagsOn ? "已开启 ✓(帧生成要求)" : "未开启 ✗ 帧生成会失败, 请到 显示设置→显卡 默认图形设置 打开后重启");
            lblSys.Text = "系统: " + osInfo;
            lblCpuMem.Text = cpuInfo + "    " + memInfo;
            // 可用内存低于 6GB 给橙色提示: 日志 memory pressure / 纹理预取受限多源于后台占满可用内存
            if (availGb > 0 && availGb < 6)
            {
                lblCpuMem.ForeColor = Color.DarkOrange;
                lblCpuMem.Text += "  ⚠ 可用内存偏低, 建议关闭后台程序再启动";
            }
            else
            {
                lblCpuMem.ForeColor = SystemColors.ControlText;
            }

            string reqWhy;
            if (CheckRequirements(out reqWhy))
            {
                lblReq.Text = "运行准入: ✓ 满足(NVIDIA 台式机 / 8GB 以上显存 / 32GB 以上内存)";
                lblReq.ForeColor = Color.DarkGreen;
            }
            else
            {
                lblReq.Text = "运行准入: ✗ " + reqWhy;
                lblReq.ForeColor = Color.DarkRed;
            }

            // 版本号常驻显示, 无需点检查更新
            lblVersion.Text = "版本 " + LauncherTag.Replace("launcher-", "");

            // 打开即检测预热缓存: mandy 按层指纹判定(shaders + pipelines), victory 走旧缓存判定。
            RefreshCacheLabel();
        }

        // 刷新硬件页缓存状态标签; 后台预热结束后也回调一次。
        private void RefreshCacheLabel()
        {
            if (lblCache == null) return;
            if (IsMandy)
            {
                string warmDir = MandyCacheRoot();
                if (!MandyWarmStale())
                {
                    lblCache.Text = "预编译缓存: ✓ 着色器/管线已就绪 · 目录 " + warmDir;
                    lblCache.ForeColor = Color.DarkGreen;
                }
                else
                {
                    lblCache.Text = "预编译缓存: ✗ 未就绪或层已变更 · 目录 " + warmDir + "(首次/换层后先预编译)";
                    lblCache.ForeColor = Color.DarkOrange;
                }
            }
            else
            {
                string cacheDirInfo = cfg.CacheDir.Length > 0 ? cfg.CacheDir : DefaultCacheDir();
                if (CacheReady())
                {
                    lblCache.Text = "着色器缓存: ✓ 已就绪 · 目录 " + cacheDirInfo;
                    lblCache.ForeColor = Color.DarkGreen;
                }
                else
                {
                    lblCache.Text = "着色器缓存: ✗ 未就绪 · 目录 " + cacheDirInfo + "(首次/更新驱动后建议先预热)";
                    lblCache.ForeColor = Color.DarkOrange;
                }
            }
        }

        // 切分辨率: 联动主机档位勾选到移植层可接受的 Profile(720/1080→Series S, 1440/2160→Series X)。
        private void ResChanged(object sender, EventArgs e)
        {
            if (uiLoading) return;
            chkSeriesS.Checked = ResolvesSeriesS(ComboValue(cboRes));
            ApplyLock();
        }

        private void ApplyLock()
        {
            bool fg = chkFrameGen.Checked;
            string rt = cboRayTracing != null ? ComboValue(cboRayTracing) : "off";
            bool rtOn = rt != "off";

            // 能力判定分两层: 显卡在名单(dlssCapable) 且 移植层携带对应 SDK DLL, 二者齐备才算可用;
            // 缺运行时 DLL 的功能在界面上灰显禁用, 避免选了却不生效。
            bool dlssDll = HasDlssRuntime();
            bool fgDll = HasStreamlineRuntime() || HasFsrRuntime();
            bool dlssUsable = dlssCapable && dlssDll;
            bool fgUsable = fgDll;

            // 光追与帧生成互斥: 开光追时运行时移除帧生成, 禁用插帧选项并提示。
            if (rtOn)
            {
                chkFrameGen.Enabled = false;
                cboFgType.Enabled = false;
                cboFgX.Enabled = false;
                cboDlss.Enabled = dlssUsable;
                lblFgNote.Text = rt == "hwrt"
                    ? "已启用硬件光追 trial: 光追与插帧互斥, 帧生成被运行时关闭。"
                    : "已启用软件光追: 光追与插帧互斥, 帧生成被运行时关闭。";
                return;
            }

            // 帧生成: 移植层未携带任何 FG 运行时(Streamline / FSR3 均缺失) → 勾选框、后端、倍率整体灰显。
            if (!fgUsable)
            {
                chkFrameGen.Enabled = false;
                if (chkFrameGen.Checked) chkFrameGen.Checked = false;
                cboFgType.Enabled = false;
                cboFgX.Enabled = false;
                lblFgNote.Text = "移植层未携带帧生成运行时(Streamline / FSR3 均缺失), 插帧不可用, 已灰显。";
            }
            else
            {
                chkFrameGen.Enabled = true;
                cboFgType.Enabled = fg;
                cboFgX.Enabled = fg;
            }

            // DLSS 超分: 显卡不在名单或缺 DLSS DLL → 灰显并强制 off。
            if (!dlssUsable)
            {
                SelectCombo(cboDlss, "off");
                cboDlss.Enabled = false;
                lblFgNote.Text = !dlssCapable
                    ? "当前显卡不在 DLSS 名单(RTX 40/50/60 系及更新): 超分关闭。"
                    : "移植层未携带 DLSS 运行时(nvngx_dlss.dll), 超分已灰显。";
            }
            else
            {
                cboDlss.Enabled = true;
                if (!fgUsable) lblFgNote.Text = "";
                else if (!fg) lblFgNote.Text = "已关闭帧生成: 仅超分, 显存更宽裕。";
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

        // 移植层程序旁的版本备注: 远端镜像包显示 #序号 + 版本号; 本地实验品单独标注
        private void RefreshExeVer()
        {
            string exe = cboExe.Text.Trim();
            if (IsMandy)
            {
                lblExeVer.Text = "Leonida 便携整包";
                lblExeVer.ForeColor = Color.DarkGreen;
                return;
            }
            bool localLab = exe.Length > 0 && !exe.Equals("victory.exe", StringComparison.OrdinalIgnoreCase);
            if (localLab)
            {
                lblExeVer.Text = "本地实验品 · 未走镜像";
                lblExeVer.ForeColor = Color.Orange;
                return;
            }
            if (!string.IsNullOrEmpty(cfg.UpstreamTag))
            {
                string up = cfg.UpstreamTag.StartsWith("upstream-") ? cfg.UpstreamTag.Substring("upstream-".Length) : cfg.UpstreamTag;
                string rank = cfg.UpstreamRank > 0 ? "#" + cfg.UpstreamRank + " " : "";
                lblExeVer.Text = rank + up;
                lblExeVer.ForeColor = Color.DarkGreen;
            }
            else
            {
                lblExeVer.Text = "官方包 · 版本未记录";
                lblExeVer.ForeColor = Color.DimGray;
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
                if (!IsMandy) RefreshExeList();
            }
        }

        private void BrowseDataDir()
        {
            FolderBrowserDialog dlg = new FolderBrowserDialog();
            if (Directory.Exists(txtDataDir.Text)) dlg.SelectedPath = txtDataDir.Text;
            if (dlg.ShowDialog() == DialogResult.OK) txtDataDir.Text = dlg.SelectedPath;
        }

        private void BrowseCacheDir()
        {
            FolderBrowserDialog dlg = new FolderBrowserDialog();
            if (Directory.Exists(txtCacheDir.Text)) dlg.SelectedPath = txtCacheDir.Text;
            if (dlg.ShowDialog() == DialogResult.OK) txtCacheDir.Text = dlg.SelectedPath;
        }

        private void SaveConfig()
        {
            cfg.GameDir = txtGameDir.Text.Trim();
            if (IsMandy)
            {
                string md = txtVictoryDir.Text.Trim();
                cfg.MandyDir = (md == PortableMandyDir()) ? "" : md;
            }
            else
            {
                cfg.VictoryDir = txtVictoryDir.Text.Trim();
                cfg.VictoryExe = cboExe.Text;
            }
            cfg.DataDir = txtDataDir.Text.Trim();
            cfg.CacheDir = txtCacheDir.Text.Trim();
            cfg.Res = LauncherConfig.NormalizeRes(ComboValue(cboRes));
            cfg.SeriesS = ResolvesSeriesS(cfg.Res); // 以分辨率配对为准, 配合移植层避免渲染高度超过输出高度被拦截
            cfg.Dlss = ComboValue(cboDlss);
            cfg.FrameGen = chkFrameGen.Checked;
            cfg.RayTracing = LauncherConfig.NormalizeRayTracing(ComboValue(cboRayTracing));
            cfg.PrecompileAll = chkPrecompileAll.Checked;
            cfg.FgType = ComboValue(cboFgType);
            cfg.FgX = cboFgX.SelectedIndex == 1 ? 3 : 2;
            int tr; int.TryParse(ComboValue(cboTexture), out tr); cfg.TextureRoom = LauncherConfig.NormalizeTextureRoom(tr);
            int fps; int.TryParse(ComboValue(cboFps), out fps); cfg.Fps = LauncherConfig.NormalizeFps(fps);
            cfg.Preload = chkPreload.Checked;
            cfg.ShowPanel = chkShowPanel.Checked;
            cfg.ShowFpsLine = chkShowFpsLine.Checked;
            try { cfg.Save(ConfigPath()); } catch { }
            // mandy 线: 面板/FPS 行开关写入移植层 F1 持久化文件, 内层脚本启动时读取生效。
            if (IsMandy) SyncMandyMenuSettings();
        }

        // ---------------------------- 命令拼装 ----------------------------
        private string VictoryExePath()
        {
            return Path.Combine(cfg.VictoryDir, cfg.VictoryExe);
        }

        // 移植层已固化为 mandy(Leonida Continued) 源码自编译线: 界面不提供类型切换/下载替换/回滚,
        // 要换移植层只能改这里的源码并重新编译。PortKind 仅作历史配置兼容读取, 不再参与分流。
        private bool IsMandy
        {
            get { return true; }
        }

        // 便携移植层目录: 启动器 exe 同目录下的 mandy\ 子文件夹(绿色整包随包携带, 解压即玩)。
        private string PortableMandyDir()
        {
            return Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "mandy");
        }

        // 实际使用的移植层目录: 配置里显式填了绝对路径且该目录存在才覆盖; 否则回退便携 mandy 目录。
        private string RuntimeDir()
        {
            string cfgDir = (cfg.MandyDir ?? "").Trim();
            if (cfgDir.Length > 0 && Directory.Exists(cfgDir)) return cfgDir;
            return PortableMandyDir();
        }

        private string MandyPlayScript()
        {
            return Path.Combine(RuntimeDir(), "scripts", "play-d3d12.ps1");
        }

        private string MandyRuntimeExe()
        {
            return Path.Combine(RuntimeDir(), "d3d12", "target", "diag", "leonida.exe");
        }

        // F1 菜单持久化文件: 内层 play-nvidia.ps1 启动时读取并覆盖默认设置。
        private string MandyMenuSettingsFile()
        {
            return Path.Combine(RuntimeDir(), "d3d12", "leonida-settings.txt");
        }

        // 把面板 / 顶部 FPS 行开关写进 F1 持久化文件; 关闭则移除对应键(等价 unset)。
        private void SyncMandyMenuSettings()
        {
            try
            {
                string file = MandyMenuSettingsFile();
                string dir = Path.GetDirectoryName(file);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                var existing = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(file))
                {
                    foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
                    {
                        string t = raw.Trim();
                        if (t.Length == 0 || t.StartsWith("#")) continue;
                        int eq = t.IndexOf('=');
                        if (eq <= 0) continue;
                        existing[t.Substring(0, eq).Trim()] = t.Substring(eq + 1).Trim();
                    }
                }
                SetMenuSetting(existing, "LEONIDA_PANEL", cfg.ShowPanel);
                SetMenuSetting(existing, "LEONIDA_FPS_LINE", cfg.ShowFpsLine);
                // 渲染帧上限: 移植层读 LEONIDA_FPS_CAP, unset=跟随标题(60), 0=不限速, n=锁 n fps。
                // 界面 1000 档=不限速, 映射成 0; 其余档位直接下发。此前 mandy 线漏下发, 帧率上限形同虚设。
                int fpsCap = LauncherConfig.NormalizeFps(cfg.Fps);
                existing["LEONIDA_FPS_CAP"] = fpsCap == 1000 ? "0" : fpsCap.ToString();
                // 高 draws 场景: 槽位等待不持提交锁(上游 9000-11000 draws/frame 实测帧 92.7→68.1ms)。
                existing["LEONIDA_DYNAMIC_WAIT"] = "1";
                // 纹理占比: 按界面档位下发移植层(60/70/80, 移植层 clamp 50-97); 默认 90 对 8GB 卡偏激进,
                // 容易占满显存触发 card has no room 与卡顿, 低配走界面保守档。
                existing["LEONIDA_TEXTURE_ROOM_PERCENT"] = LauncherConfig.NormalizeTextureRoom(cfg.TextureRoom).ToString();
                // 管线 book 常开: 把进游戏创建过的管线记进 known-*.bin, 供后续 warm 预编。
                // 上游脚本仅在非 -NoPrecompile 时写该开关, 而启动器传了 -NoPrecompile 编排预热,
                // 导致 book 一直没开、known 清单为空、warm 读到 0 pipelines known 无管线可编; 这里兜底常开。
                existing["LEONIDA_PIPELINE_BOOK"] = "1";
                var sb = new StringBuilder();
                foreach (var kv in existing) sb.AppendLine(kv.Key + "=" + kv.Value);
                File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex) { Log("[提示] 写入移植层菜单设置失败: " + ex.Message); }
        }

        private static void SetMenuSetting(Dictionary<string, string> d, string key, bool on)
        {
            if (on) d[key] = "1"; else d.Remove(key);
        }

        // 移植层包完整性自检: 运行时 exe / Agility SDK / 启动脚本在位。
        private bool MandyPackageReady(out string why)
        {
            why = "";
            if (!File.Exists(MandyRuntimeExe())) { why = "缺少运行时 leonida.exe: " + MandyRuntimeExe(); return false; }
            string agility = Path.Combine(RuntimeDir(), "d3d12", "target", "diag", "D3D12", "D3D12Core.dll");
            if (!File.Exists(agility)) { why = "缺少 Agility SDK D3D12Core.dll(Win10 需新版 D3D12 运行时)"; return false; }
            if (!File.Exists(MandyPlayScript())) { why = "缺少启动脚本: " + MandyPlayScript(); return false; }
            return true;
        }

        // 8GB 低配准入 + CPU 侧合并开关(来自本机实测 lowspec 链路)
        // 数值对照上游 SETTINGS 基线与 8GB 卡默认值核定: 目标缓冲预留/arena/buffer 上限不再压到 1.5G,
        // 避免渲染目标挤爆纹理队列、arena 被挤到系统内存加重物理内存压力。
        private Dictionary<string, string> LowSpecSets(bool frameGen)
        {
            Dictionary<string, string> s = new Dictionary<string, string>();
            s["VICTORY_TEXTURE_ROOM_PERCENT"] = LauncherConfig.NormalizeTextureRoom(cfg.TextureRoom).ToString();
            // arena 拷贝允许留在显存的上限: 上游默认 4096, 8G 卡折中 2048, 余量给系统内存
            s["VICTORY_MEMORY_CARD_MB"] = "2048";
            // 标题 buffer 拷贝留在显存的上限: 上游 <=12G 预算默认 512; 8G 显存紧张时回到默认值, 压 buffer 镜像占用
            s["VICTORY_CARD_BUFFERS_MB"] = "512";
            s["VICTORY_LEVELS_ON_DEMAND"] = "0";
            // 渲染目标预留: 上游 8GB 卡默认 2560MB, 压到 1536 会在首帧挤爆纹理队列(日志 no room)
            s["VICTORY_CARD_ROOM_FOR_TARGETS_MB"] = "2560";
            s["VICTORY_CARD_ROOM_FOR_TARGETS_SETTLE_MS"] = "8000";
            s["VICTORY_THIN"] = frameGen ? "1" : "0";
            // 提交合并: 上游基线 8; 试 16 加大相邻提交合批以降 draw call 数, 若花屏/黑块增多回退 8
            s["VICTORY_JOIN_PARTS"] = "16";
            // 纹理驻留软上限: 3000 收至 2048, 降显存/物理内存占用; 偶发纹理滞后可接受, 黑块增多再回 3000
            s["VICTORY_TEXTURE_SOFT_MB"] = "2048";
            s["VICTORY_COMPILE_MEMORY"] = "0";
            s["VICTORY_SLOT_EVICT"] = "1";
            s["VICTORY_SAMPLED_MARKS"] = "1";
            s["VICTORY_BUDGET_PACK"] = "1";
            // 允许逐出已采样纹理: 缓解显存周转不开导致的同槽位反复重传抖动(日志 picked changed after upload)
            s["VICTORY_SAMPLED_EVICT"] = "1";
            s["VICTORY_GPU_DETILE"] = "1";
            s["VICTORY_INDIRECT_MERGE"] = "1";
            s["VICTORY_EFFICIENCY_MODE"] = "1";
            s["VICTORY_WIDE_MERGE"] = "1";
            s["VICTORY_LAZY_VIEWS"] = "1";
            // 管线编译并发: 不写死, 交层按 limited-RAM 自动取(≤32G 内存 clamp 2~8), 避免冷缓存排队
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
            psi.EnvironmentVariables["VICTORY_DISPLAY_MODE"] = cfg.Res == "720" ? "1280x720" : "1920x1080";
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
            // 原生 720p(1280x720) 下 ultraperformance 内部 0.33x 低于 DLSS 最小渲染尺寸, 层内返回 0x0; 自动降到 performance(0.5x)
            if (cfg.Res == "720" && dlss == "ultraperformance")
            {
                Log("720p 下 ultraperformance 内部尺寸非法(日志 0x0), 已自动改用 performance");
                dlss = "performance";
            }

            List<string> args = new List<string>();
            args.Add("play");
            if (cfg.SeriesS) args.Add("--series-s");
            // 上游 --res 只认 1440/1080to1440/4k; 原生 720p 用占位档 + NATIVE_SIZE 覆盖输出尺寸
            string resArg = cfg.Res == "720" ? "1440" : cfg.Res;
            args.Add("--res"); args.Add(resArg);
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
            // 已有缓存就不再带 --preload, 避免启动时重复编管线
            if (cfg.Preload && !CacheReady()) args.Add("--preload");

            Dictionary<string, string> sets = LowSpecSets(fg);
            if (cfg.Res == "720") sets["VICTORY_NATIVE_SIZE"] = "1280x720";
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

        // 预热缓存默认目录: 优先复用本机已有 GTA6 着色器缓存根(E:\gta\shaders), 避免重复编译;
        // 不存在再落到游戏目录所在盘根的 gta6-victory-cache, 避免占系统盘。
        private string DefaultCacheDir()
        {
            string legacy = @"E:\gta";
            try
            {
                if (Directory.Exists(legacy)
                    && File.Exists(Path.Combine(legacy, "shaders", "pipelines", "host-pipelines.bin")))
                    return legacy;
            }
            catch { }
            string root = Path.GetPathRoot(cfg.GameDir);
            if (string.IsNullOrEmpty(root)) root = Path.GetPathRoot(cfg.VictoryDir);
            return Path.Combine(root, "gta6-victory-cache");
        }

        // 已有可用着色器/管线缓存: 库文件 host-pipelines.bin 或完成标记 warm-done.txt 存在且非空。
        // 命中即跳过预热, 避免重复编译; 换驱动/换显卡/清缓存后缓存失效, 会重新预热。
        private bool CacheReady()
        {
            try
            {
                string cacheDir = cfg.CacheDir.Length > 0 ? cfg.CacheDir : DefaultCacheDir();
                string pipeDir = Path.Combine(cacheDir, "pipelines");
                string lib = Path.Combine(pipeDir, "host-pipelines.bin");
                if (File.Exists(lib) && new FileInfo(lib).Length > 0) return true;
                string done = Path.Combine(pipeDir, "warm-done.txt");
                if (File.Exists(done) && new FileInfo(done).Length > 0) return true;
                return false;
            }
            catch { return false; }
        }

        private string LogsDir()
        {
            return Path.Combine(cfg.VictoryDir, "logs");
        }

        private string LauncherLogPath()
        {
            return Path.Combine(LogsDir(), "launcher.log");
        }

        // runtime 运行日志回收: 非启动器自身(launcher*)的 .log/.txt 总量超 500MB 时按最旧删除;
        // 启动器自身日志由 WriteLogFile 按 500MB 滚动轮转管理, 不在此删除。
        private void RetainLogs()
        {
            try
            {
                string dir = LogsDir();
                if (!Directory.Exists(dir)) return;
                List<FileInfo> list = Directory.GetFiles(dir)
                    .Where(delegate(string f)
                    {
                        string e = Path.GetExtension(f).ToLower();
                        string n = Path.GetFileName(f);
                        return (e == ".log" || e == ".txt") && !n.StartsWith("launcher", StringComparison.OrdinalIgnoreCase);
                    })
                    .Select(delegate(string f) { return new FileInfo(f); })
                    .OrderBy(delegate(FileInfo f) { return f.LastWriteTime; })
                    .ToList();
                long total = 0;
                foreach (FileInfo f in list) total += f.Length;
                foreach (FileInfo f in list)
                {
                    if (total <= RuntimeLogLimitBytes) break;
                    try { total -= f.Length; f.Delete(); } catch { }
                }
            }
            catch { }
        }

        // 启动器日志完整追加; 主文件达 500MB 滚动归档: launcher.log → launcher.1.log,
        // 旧归档顺延编号, 超出保留份数(5)的最旧归档删除。
        private void WriteLogFile(string line)
        {
            lock (logLock)
            {
                try
                {
                    string dir = LogsDir();
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    string lp = LauncherLogPath();
                    if (File.Exists(lp) && new FileInfo(lp).Length > LogFileMaxBytes)
                    {
                        RotateLauncherLog(dir);
                    }
                    File.AppendAllText(lp, line + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }
        }

        private void RotateLauncherLog(string dir)
        {
            try
            {
                // 最旧一份(编号最大)先删; 其余从高到低顺延。
                string oldest = Path.Combine(dir, "launcher." + LogArchiveKeep + ".log");
                if (File.Exists(oldest)) { try { File.Delete(oldest); } catch { } }
                for (int i = LogArchiveKeep - 1; i >= 1; i--)
                {
                    string cur = Path.Combine(dir, "launcher." + i + ".log");
                    string next = Path.Combine(dir, "launcher." + (i + 1) + ".log");
                    if (File.Exists(cur)) { try { File.Move(cur, next); } catch { } }
                }
                string main = LauncherLogPath();
                if (File.Exists(main)) { try { File.Move(main, Path.Combine(dir, "launcher.1.log")); } catch { } }
            }
            catch { }
        }

        private void Log(string line)
        {
            if (txtLog == null) { WriteLogFile(line); return; }
            if (this.InvokeRequired)
            {
                try { this.Invoke((MethodInvoker)delegate { AppendLog(line); }); }
                catch { WriteLogFile(line); }
            }
            else AppendLog(line);
        }

        private void AppendLog(string line)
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

        // 特征判定: 主程序 game_scarlett_master.exe 在位, 且带主机包特征文件(gameos.xvd / MicrosoftGame.Config)
        private static bool LooksLikeGameDir(string dir)
        {
            try
            {
                if (!File.Exists(Path.Combine(dir, "game_scarlett_master.exe"))) return false;
                return File.Exists(Path.Combine(dir, "gameos.xvd"))
                    || File.Exists(Path.Combine(dir, "MicrosoftGame.Config"));
            }
            catch { return false; }
        }

        // 在常见盘符与用户下载目录下限定深度扫描, 命中第一个符合特征的目录
        private string LocateGameDir()
        {
            List<string> starts = new List<string>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (d.DriveType == DriveType.Fixed && d.IsReady) starts.Add(d.RootDirectory.FullName);
                }
            }
            catch { }
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (Directory.Exists(profile)) starts.Add(profile);

            string[] subNames = new string[] { "", "Desktop", "Downloads", "Documents", "迅雷下载", "下载", "桌面" };
            List<string> roots = new List<string>();
            foreach (string s in starts)
                foreach (string sn in subNames)
                {
                    string p = Path.Combine(s, sn);
                    if (Directory.Exists(p) && !roots.Contains(p)) roots.Add(p);
                }

            foreach (string r in roots)
            {
                string hit = SearchGameDir(r, 3);
                if (hit != null) return hit;
            }
            return null;
        }

        private string SearchGameDir(string dir, int depth)
        {
            if (LooksLikeGameDir(dir)) return dir;
            if (depth <= 0) return null;
            string[] subs;
            try { subs = Directory.GetDirectories(dir); }
            catch { return null; }
            foreach (string sub in subs)
            {
                string hit = SearchGameDir(sub, depth - 1);
                if (hit != null) return hit;
            }
            return null;
        }

        // 从 exe 嵌入资源读取抖音名片二维码
        private static Image LoadPromoImage()
        {
            try
            {
                Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("douyin.png");
                if (st == null) return null;
                return Image.FromStream(st);
            }
            catch { return null; }
        }

        // 启动器自定义图标(嵌入资源 chaomi.ico); 加载失败回退系统默认图标
        internal static Icon LoadAppIcon()
        {
            try
            {
                Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("chaomi.ico");
                if (st == null) return null;
                return new Icon(st);
            }
            catch { return null; }
        }

        // 右上角抖音号点按复制到剪贴板
        private void CopyDouyin()
        {
            try
            {
                Clipboard.SetText(DouyinId);
                Log("[抖音号] 已复制到剪贴板: " + DouyinId);
                MessageBox.Show("抖音号 " + DouyinId + " 已复制到剪贴板。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { Log("[复制抖音号失败] " + ex.Message); }
        }

        // 每次打开启动器自动弹出抖音名片: 二维码 + 昵称/抖音号 + 浏览器跳转按钮
        private void ShowPromo()
        {
            if (string.IsNullOrEmpty(DouyinUrl)) return;

            Form dlg = new Form();
            dlg.Icon = LoadAppIcon();
            dlg.Text = DouyinTitle;
            dlg.Width = 300;
            dlg.Height = 540;
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.Font = new Font("Microsoft YaHei", 9F);

            PictureBox pic = new PictureBox();
            pic.Location = new Point(30, 15);
            pic.Size = new Size(220, 270);
            pic.SizeMode = PictureBoxSizeMode.Zoom;
            Image promo = LoadPromoImage();
            if (promo != null) pic.Image = promo;
            dlg.Controls.Add(pic);

            Label lblName = new Label();
            lblName.Text = DouyinName;
            lblName.Font = new Font("Microsoft YaHei", 13F, FontStyle.Bold);
            lblName.TextAlign = ContentAlignment.MiddleCenter;
            lblName.Location = new Point(20, 295);
            lblName.Size = new Size(240, 28);
            dlg.Controls.Add(lblName);

            Label lblId = new Label();
            lblId.Text = "抖音号: " + DouyinId;
            lblId.TextAlign = ContentAlignment.MiddleCenter;
            lblId.Location = new Point(20, 328);
            lblId.Size = new Size(240, 24);
            dlg.Controls.Add(lblId);

            Button bOpen = new Button();
            bOpen.Text = "前往抖音主页";
            bOpen.Location = new Point(25, 372);
            bOpen.Size = new Size(120, 32);
            bOpen.Click += delegate { try { Process.Start(DouyinUrl); } catch { } };
            dlg.Controls.Add(bOpen);

            Button bClose = new Button();
            bClose.Text = "关闭";
            bClose.Location = new Point(155, 372);
            bClose.Size = new Size(80, 32);
            bClose.Click += delegate { dlg.Close(); };
            dlg.Controls.Add(bClose);

            dlg.ShowDialog(this);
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
            if (IsMandy)
            {
                if (!Directory.Exists(RuntimeDir()))
                {
                    Log("[错误] 移植层目录不存在: " + RuntimeDir());
                    return false;
                }
                if (!File.Exists(MandyPlayScript()))
                {
                    Log("[错误] 找不到 mandy 启动脚本: " + MandyPlayScript());
                    return false;
                }
                if (!File.Exists(MandyRuntimeExe()))
                {
                    Log("[错误] 找不到运行时 leonida.exe: " + MandyRuntimeExe());
                    return false;
                }
                return true;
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

            string why;
            if (!CheckRequirements(out why))
            {
                Log("[准入拒绝] " + why);
                MessageBox.Show(this, why, "不满足运行条件", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 移植层分流: mandy(Leonida runtime) 由自带 ps1 拉起; 其余走旧 victory.exe 线
            if (IsMandy)
            {
                if (MandyWarmStale())
                {
                    DialogResult dr = MessageBox.Show(
                        "着色器/管线预编译缓存未就绪(首次启动或更换移植层后需先编译)。\n" +
                        "建议先在后台完成着色器 + 管线预编译再进游戏; 直接进入会边玩边编译、开头帧率很低。\n\n" +
                        "是 = 先预编译, 完成后自动进入游戏; 否 = 不预编译, 直接进入游戏。",
                        "预编译未完成", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (dr == DialogResult.Yes)
                    {
                        // 后台跑两段预编译, 完成后回到 UI 线程拉起游戏; 预热期间开始按钮置灰。
                        SetWarmBusy(true);
                        Thread t = new Thread(delegate()
                        {
                            try { RunMandyPreloadCore(false); }
                            catch (Exception ex) { Log("[启动前预编译失败] " + ex.Message); }
                            try { this.Invoke((MethodInvoker)delegate { SetWarmBusy(false); RefreshCacheLabel(); StartMandy(); }); }
                            catch { }
                        });
                        t.IsBackground = true;
                        t.Start();
                        return;
                    }
                    Log("[提示] 未预编译即直接进入游戏, 开头可能边玩边编译、帧率很低。");
                }
                StartMandy();
                return;
            }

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

        // mandy(Leonida runtime) 启动: 把界面配置映射成 play-d3d12.ps1 参数, 由其自带脚本完成环境变量与拉起。
        private void StartMandy()
        {
            // 移植层包完整性自检: 缺运行时/Agility SDK/脚本直接拦下并提示。
            string pkgWhy;
            if (!MandyPackageReady(out pkgWhy))
            {
                Log("[错误] 移植层不完整: " + pkgWhy);
                MessageBox.Show(this, "移植层文件不完整:\n" + pkgWhy, "启动中止", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            // 启动前把面板/FPS 行开关同步进 F1 持久化文件。
            SyncMandyMenuSettings();

            // 清残留 leonida 实例, 避免重复实例
            try
            {
                foreach (Process p in Process.GetProcessesByName("leonida"))
                {
                    try { p.Kill(); } catch { }
                }
            }
            catch { }

            List<string> ps = new List<string>();
            ps.Add("-NoProfile");
            ps.Add("-ExecutionPolicy");
            ps.Add("Bypass");
            ps.Add("-File");
            ps.Add("\"" + MandyPlayScript() + "\"");
            ps.Add("-Game");
            ps.Add("\"" + cfg.GameDir + "\"");

            // 数据/缓存目录: 留空交脚本默认(%LOCALAPPDATA%\Leonida\d3d12), 其下派生 cache-2 / data。
            // 预热缓存单独填写时走 -Cache 落到指定盘, 与存档 data 目录分离。
            if (cfg.DataDir.Trim().Length > 0) { ps.Add("-Data"); ps.Add("\"" + cfg.DataDir.Trim() + "\""); }
            // 预热缓存: 留空由启动器解析到游戏同盘默认目录, 一并传给脚本, 避免其落系统盘默认。
            ps.Add("-Cache"); ps.Add("\"" + MandyCacheRoot() + "\"");

            // 主机档位随分辨率配对: 720/1080→Series S(输出 1080), 1440/2160→Series X(输出 1440/4K), 配合移植层避免渲染高度超过输出高度被拦截
            if (ResolvesSeriesS(cfg.Res)) ps.Add("-SeriesS"); else ps.Add("-SeriesX");

            // DLSS 超分: 仅传脚本枚举内的预设; off/ultraperformance/dlaa 不在枚举, 不传(无 DLSS 文件时画面拉伸)。
            // 注意: -Dlss 自己定渲染高度, 生效时不能再带 -Resolution(脚本会拒绝/冲突)。
            string dlss = MandyDlss();
            if (dlss.Length > 0) { ps.Add("-Dlss"); ps.Add(dlss); }
            else
            {
                if (!HasDlssRuntime() && cfg.Dlss != "off")
                    Log("[提示] 本机无 DLSS 运行时文件, 已忽略超分档, 按原生分辨率渲染(画面拉伸); 需超分请先运行 d3d12\\Get-NVIDIA-DLSS.cmd。");
                // 分辨率: 仅传脚本枚举内的四档
                string res = MandyResolution();
                if (res.Length > 0) { ps.Add("-Resolution"); ps.Add(res); }
            }

            // 帧生成: 运行时以移植层是否携带为准, 不带就降级关闭, 启动器不下载补 DLL。
            //   有 Streamline → DLSS 帧生成; 无 Streamline 但有 AMD FSR3 DLL → FSR3 插帧; 都没有 → 关闭。
            if (cfg.FrameGen)
            {
                if (HasStreamlineRuntime())
                {
                    ps.Add("-FrameGen"); ps.Add(cfg.FgX.ToString());
                }
                else if (HasFsrRuntime())
                {
                    ps.Add("-FsrFrameGen");
                }
                else
                {
                    Log("[提示] 移植层未携带 Streamline / FSR3 插帧运行时, 帧生成已关闭(不补下载 DLL)。");
                    ps.Add("-NoFrameGen");
                }
            }
            else { ps.Add("-NoFrameGen"); }

            // 光线追踪: off 不传; software → -RayTracing(软件 BVH 构建, LEONIDA_BVH_BUILDER);
            // hwrt → -HardwareRT(DXR1.1 硬件光追 trial, LEONIDA_HW_RT)。互斥兜底在内层脚本:
            // BVH/HW_RT 且开了帧生成时会移除帧生成, 这里只做下发与日志提示。
            if (cfg.RayTracing == "software")
            {
                ps.Add("-RayTracing");
                if (cfg.FrameGen) Log("[提示] 已启用软件光追: 光追与插帧互斥, 运行时会关闭帧生成。");
            }
            else if (cfg.RayTracing == "hwrt")
            {
                ps.Add("-HardwareRT");
                if (cfg.FrameGen) Log("[提示] 已启用硬件光追 trial: 光追与插帧互斥, 运行时会关闭帧生成。");
            }

            // 预热已由启动器直接编排(着色器 shaders → 管线 warm), 脚本不再内部预编译。
            ps.Add("-NoPrecompile");
            // runtime stderr(info 帧时间 / 槽位等待 / 显存占用行)落 %LOCALAPPDATA%\Leonida\logs\play-*.log, 便于回看定位。
            ps.Add("-Log");

            string argLine = string.Join(" ", ps);
            Log("=== 启动游戏(mandy / Leonida) ===");
            Log(MandyPlayScript() + " " + argLine);

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "powershell.exe";
                psi.Arguments = argLine;
                psi.WorkingDirectory = RuntimeDir();
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                // 与预热/warm 段对齐: 进游戏进程也用同一缓存根/数据根/游戏目录, 否则运行时把管线库和
                // book 记进默认目录, warm 在启动器指定的缓存根读不到, 闭环断裂。
                psi.EnvironmentVariables["LEONIDA_GAME_DIR"] = cfg.GameDir;
                psi.EnvironmentVariables["LEONIDA_CACHE_DIR"] = MandyCacheRoot();
                psi.EnvironmentVariables["LEONIDA_DATA_DIR"] = Path.Combine(MandyDataDir(), "data");
                // 管线 book 记录常开(known.rs 读进程环境变量): 把进游戏创建过的管线记进 known-*.bin,
                // 供退出后/下次 warm 预编。脚本内部仅在非 -NoPrecompile 时写该开关, 启动器传了 -NoPrecompile, 这里兜底。
                psi.EnvironmentVariables["LEONIDA_PIPELINE_BOOK"] = "1";

                Process p = new Process();
                p.StartInfo = psi;
                p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                Log("[已启动] PID " + p.Id);
                ArmPostGameWarmup();
            }
            catch (Exception ex)
            {
                Log("[启动失败] " + ex.Message);
            }
        }

        // 分辨率档对应的移植层主机 Profile: 720/1080 走 Series S(输出 1080), 1440/2160 走 Series X(输出 1440/4K)。
        private bool ResolvesSeriesS(string res)
        {
            return res == "720" || res == "1080";
        }

        // 启动器分辨率档 → mandy 脚本 -Resolution 枚举(2160/1440/1080/720/540/480)。
        private string MandyResolution()
        {
            switch (cfg.Res)
            {
                case "720": return "720";
                case "1080": return "1080";
                case "1440": return "1440";
                case "2160": return "2160";
                default: return "";
            }
        }

        // 运行时 DLL 一律以移植层目录是否携带为准: 带了就复用, 没带就降级;
        // 启动器不内置、不打包、不远程下载这些 DLL。路径对照 play-nvidia.ps1。
        private string MandyD3d12Root()
        {
            return Path.Combine(RuntimeDir(), "d3d12");
        }

        // NVIDIA DLSS 超分运行时(rel\nvngx_dlss.dll)。
        private bool HasDlssRuntime()
        {
            string dll = Path.Combine(MandyD3d12Root(), "nvidia-sdk", "DLSS",
                "lib", "Windows_x86_64", "rel", "nvngx_dlss.dll");
            return File.Exists(dll);
        }

        // NVIDIA Streamline(DLSS 帧生成所需, sl.interposer.dll)。
        private bool HasStreamlineRuntime()
        {
            string dll = Path.Combine(MandyD3d12Root(), "nvidia-sdk", "Streamline", "bin", "x64", "sl.interposer.dll");
            return File.Exists(dll);
        }

        // AMD FSR3 帧生成: 两个签名 DLL 都在才算携带。
        private bool HasFsrRuntime()
        {
            string dir = Path.Combine(MandyD3d12Root(), "amd-sdk", "FidelityFX", "bin");
            return File.Exists(Path.Combine(dir, "amd_fidelityfx_loader_dx12.dll"))
                && File.Exists(Path.Combine(dir, "amd_fidelityfx_framegeneration_dx12.dll"));
        }

        // 启动器 DLSS 预设 → mandy 脚本 -Dlss 枚举(quality/balanced/performance/ultra)。
        // 本机无 DLSS 运行时文件时返回空: 不传 -Dlss, 走原生 -Resolution 渲染, 避免脚本按超分档
        // 把渲染压到 960x540, 触发游戏 Shipping FSR4 校验(只认 1280x720 / 1920x1080)而闪退。
        private string MandyDlss()
        {
            if (!HasDlssRuntime()) return "";
            switch (cfg.Dlss)
            {
                case "quality":
                case "balanced":
                case "performance":
                case "ultra": return cfg.Dlss;
                default: return "";
            }
        }

        // ---------------------------- mandy 预热编排(启动器直接掌控) ----------------------------
        // 两段预热关系(对应 leonida CLI):
        //   1) 着色器 shaders:  `leonida shaders <游戏目录|shaders.rpf>` 把游戏 shader 逐个翻译成
        //      移植层缓存, 落在 cache-2\shaders; 换翻译器/层代码要重翻。
        //   2) 管线 warm:      `leonida warm --used` 把运行用过的管线在独立进程编译成驱动可用的
        //      PSO 缓存, 落在 cache-2\pipelines + 驱动 DXCache; 依赖着色器缓存, 换层/换驱动要重编。
        // 顺序: 先着色器、后管线, 两段就绪再 run 进游戏。存档在 data\<账号>, 清预热绝不删除。

        private string DefaultMandyRoot()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Leonida", "d3d12");
        }

        // 目录合法性 / 可写兜底: 盘符不存在、路径非法或无法创建时回退默认根, 避免预热/存档落到坏路径上。
        private string EnsureWritableRoot(string dir, string label)
        {
            try
            {
                string full = Path.GetFullPath(dir);
                string root = Path.GetPathRoot(full);
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                {
                    Log("[提示] " + label + " 所在盘不存在: " + dir + ", 已回退默认目录。");
                    return DefaultMandyRoot();
                }
                Directory.CreateDirectory(full);
                return full;
            }
            catch (Exception ex)
            {
                Log("[提示] " + label + " 目录不可用(" + ex.Message + "), 已回退默认目录。");
                return DefaultMandyRoot();
            }
        }

        // 存档根(data\<账号> 落这里); 留空走本机默认目录。
        private string MandyDataDir()
        {
            return cfg.DataDir.Trim().Length > 0 ? EnsureWritableRoot(cfg.DataDir.Trim(), "数据存档") : DefaultMandyRoot();
        }

        // 预热缓存根: 界面「预热缓存」填写后独立落到任意盘; 留空则默认落游戏所在盘(避免占系统盘)。
        private string MandyCacheRoot()
        {
            return cfg.CacheDir.Trim().Length > 0 ? EnsureWritableRoot(cfg.CacheDir.Trim(), "预热缓存")
                : DefaultMandyCacheDir();
        }

        // 默认预热缓存: 游戏目录所在盘根下的 leonida-cache; 游戏/源码盘都不可用时再回退系统盘默认根。
        private string DefaultMandyCacheDir()
        {
            string root = Path.GetPathRoot(cfg.GameDir);
            if (string.IsNullOrEmpty(root)) root = Path.GetPathRoot(RuntimeDir());
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                return Path.Combine(DefaultMandyRoot(), "cache-2");
            return EnsureWritableRoot(Path.Combine(root, "leonida-cache"), "预热缓存");
        }
        private string MandyShadersDir() { return Path.Combine(MandyCacheRoot(), "shaders"); }
        private string MandyPipelinesDir() { return Path.Combine(MandyCacheRoot(), "pipelines"); }
        private string MandyMarkerPath() { return Path.Combine(MandyCacheRoot(), "warm-marker.txt"); }

        // 层指纹: 源码目录 + 运行时 leonida.exe 大小/时间 + built-with 特性清单。
        // 任一变化即判定旧预热缓存失效, 需要清掉重编。
        private string CurrentFingerprint()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("MandyDir=").AppendLine(RuntimeDir());
            string rt = MandyRuntimeExe();
            if (File.Exists(rt))
            {
                FileInfo fi = new FileInfo(rt);
                sb.Append("ExeSize=").AppendLine(fi.Length.ToString());
                sb.Append("ExeTimeUtc=").AppendLine(fi.LastWriteTimeUtc.Ticks.ToString());
            }
            string bw = Path.Combine(RuntimeDir(), "d3d12", "target", "diag", "built-with.txt");
            sb.Append("BuiltWith=").AppendLine(File.Exists(bw) ? File.ReadAllText(bw).Trim() : "");
            return sb.ToString();
        }

        // 旧着色器/管线缓存是否已失效: 目录缺失/为空, 或 marker 记录的指纹与当前层不一致。
        private bool MandyWarmStale()
        {
            try
            {
                if (!Directory.Exists(MandyShadersDir()) ||
                    !Directory.EnumerateFiles(MandyShadersDir(), "*", SearchOption.AllDirectories).Any()) return true;
                if (!Directory.Exists(MandyPipelinesDir()) ||
                    !Directory.EnumerateFiles(MandyPipelinesDir(), "*", SearchOption.AllDirectories).Any()) return true;
                if (!File.Exists(MandyMarkerPath())) return true;
                return File.ReadAllText(MandyMarkerPath()).Trim() != CurrentFingerprint().Trim();
            }
            catch { return true; }
        }

        // 只清预热缓存(shaders + pipelines + 指纹标记), 保留 data 存档目录。
        private void ClearMandyWarmCache()
        {
            try { if (Directory.Exists(MandyShadersDir())) Directory.Delete(MandyShadersDir(), true); }
            catch (Exception ex) { Log("[清着色器缓存] " + ex.Message); }
            try { if (Directory.Exists(MandyPipelinesDir())) Directory.Delete(MandyPipelinesDir(), true); }
            catch (Exception ex) { Log("[清管线缓存] " + ex.Message); }
            try { if (File.Exists(MandyMarkerPath())) File.Delete(MandyMarkerPath()); } catch { }
        }

        // 跑一个 leonida 子命令(预热两段用), 回流日志并同步等待, 返回退出码。
        private int RunMandyTool(string exe, string[] args, string stage)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = string.Join(" ", args.Select(a => "\"" + a + "\"").ToArray());
                // 工作目录用 d3d12 工程根(与 play-nvidia.ps1 的 Push-Location $root 一致), leonida.toml 在这一层查找。
                psi.WorkingDirectory = MandyD3d12Root();
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.EnvironmentVariables["LEONIDA_GAME_DIR"] = cfg.GameDir;
                psi.EnvironmentVariables["LEONIDA_CACHE_DIR"] = MandyCacheRoot();
                psi.EnvironmentVariables["LEONIDA_DATA_DIR"] = Path.Combine(MandyDataDir(), "data");

                Process p = new Process();
                p.StartInfo = psi;
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Log("  " + e.Data); };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Log("  " + e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
                return p.ExitCode;
            }
            catch (Exception ex)
            {
                Log("[" + stage + " 失败] " + ex.Message);
                return -1;
            }
        }

        // 启动器直接编排 mandy 预热: 先着色器、后管线; forceRebuild=true 时先清旧缓存再重编。
        // UI 入口: 先把界面配置落盘并校验路径, 再进编译段(可同步/后台复用)。
        private void RunMandyPreload(bool forceRebuild)
        {
            SaveConfig();
            RetainLogs();
            if (!ValidatePaths()) return;
            // 后台跑两段预编译, 避免长编译冻结 UI; 忙闲/按钮置灰由 RunMandyPreloadCore 内 SetWarmBusy 联动。
            Thread t = new Thread(delegate() { RunMandyPreloadCore(forceRebuild); });
            t.IsBackground = true;
            t.Start();
        }

        // 编译段: 假定 cfg 已同步、路径已校验; 不触碰 UI 控件, 可在后台线程运行。
        private void RunMandyPreloadCore(bool forceRebuild)
        {
            lock (warmGuard)
            {
                if (warmBusy) { Log("[预热] 已有预热任务在进行, 跳过本次。"); return; }
                warmBusy = true;
            }
            SetWarmBusy(true);
            try
            {
            if (forceRebuild)
            {
                ClearMandyWarmCache();
                Log("[清缓存] 已删除旧着色器/管线缓存(存档 data 目录保留不动)。");
            }
            else if (!MandyWarmStale())
            {
                Log("[跳过预热] 着色器/管线缓存已就绪(层指纹一致), 无需重复编译; 如需强制重编请点「清缓存重预热」。");
                return;
            }

            // 第一段: 翻译着色器进 cache-2\shaders(与管线编译拆成两个独立阶段, 可分别观察/重试)。
            int c1 = RunShadersStage();
            if (c1 != 0)
            {
                Log("[中止] 着色器翻译未通过(退出码 " + c1 + "), 未进入管线编译。");
                return;
            }

            // 第二段: 编译管线进 cache-2\pipelines。
            int c2 = RunPipelinesStage();
            if (c2 != 0)
            {
                Log("[警告] 管线编译未通过(退出码 " + c2 + "), 可再点一次预热重试。");
                return;
            }

            try
            {
                Directory.CreateDirectory(MandyCacheRoot());
                File.WriteAllText(MandyMarkerPath(), CurrentFingerprint(), Encoding.UTF8);
            }
            catch { }
            Log("[预热完成] 着色器与管线缓存已就绪, 可开始游戏。");
            }
            finally
            {
                lock (warmGuard) { warmBusy = false; }
                SetWarmBusy(false);
            }
        }

        // 着色器阶段: 把游戏 shader archive 全部翻译成移植层缓存(落 cache-2\shaders); 换翻译器/层代码要重翻。
        private int RunShadersStage()
        {
            string exe = MandyRuntimeExe();
            Log("=== 预编译 1/2 · 翻译着色器(shaders) ===");
            string archive = Path.Combine(cfg.GameDir, "shaders.rpf");
            string from = File.Exists(archive) ? archive : cfg.GameDir;
            return RunMandyTool(exe, new string[] { "shaders", from }, "着色器");
        }

        // 管线阶段: 把已知管线在独立进程编译成驱动可用的 PSO(落 cache-2\pipelines + 驱动 DXCache)。
        // PrecompileAll(默认): warm 不带 --used, 编全部历史创建过的已知管线; 不勾: warm --used, 只编此前画到过的(快速档)。
        private int RunPipelinesStage()
        {
            string exe = MandyRuntimeExe();
            string[] warmArgs = cfg.PrecompileAll
                ? new string[] { "warm" }
                : new string[] { "warm", "--used" };
            Log(cfg.PrecompileAll
                ? "=== 预编译 2/2 · 编译管线(warm 全量, 覆盖全部已知管线) ==="
                : "=== 预编译 2/2 · 编译管线(warm --used, 仅已用到) ===");
            return RunMandyTool(exe, warmArgs, "管线");
        }

        // 预热忙闲联动 UI: 编译期间置灰开始/预热按钮, 状态行显示进度; 空闲恢复。可跨线程调用。
        private void SetWarmBusy(bool busy)
        {
            Action apply = delegate
            {
                if (btnLaunch != null) btnLaunch.Enabled = !busy;
                if (btnPreload != null) btnPreload.Enabled = !busy;
                if (btnShadersOnly != null) btnShadersOnly.Enabled = !busy;
                if (btnPipelinesOnly != null) btnPipelinesOnly.Enabled = !busy;
                if (busy && lblCache != null)
                {
                    lblCache.Text = "预编译中: 着色器 → 管线, 请勿关闭启动器…";
                    lblCache.ForeColor = Color.DarkOrange;
                }
                else
                {
                    RefreshCacheLabel();
                }
            };
            try
            {
                if (this.InvokeRequired) this.Invoke(apply); else apply();
            }
            catch { }
        }

        // 单独触发着色器阶段(翻译 shaders); 单阶段不写就绪 marker, 不代表两段都就绪。
        private void RunShadersOnly()
        {
            if (!IsMandy) { MessageBox.Show("「仅编译着色器」仅 mandy(Leonida) 源码移植层可用。", "提示"); return; }
            SaveConfig();
            RetainLogs();
            if (!ValidatePaths()) return;
            Thread t = new Thread(delegate()
            {
                lock (warmGuard)
                {
                    if (warmBusy) { Log("[预编译] 已有任务在进行, 跳过本次。"); return; }
                    warmBusy = true;
                }
                SetWarmBusy(true);
                try { RunShadersStage(); }
                finally { lock (warmGuard) { warmBusy = false; } SetWarmBusy(false); }
            });
            t.IsBackground = true;
            t.Start();
        }

        // 单独触发管线阶段(warm); 覆盖范围随画质页"全量编译管线"开关。
        private void RunPipelinesOnly()
        {
            if (!IsMandy) { MessageBox.Show("「仅编译管线」仅 mandy(Leonida) 源码移植层可用。", "提示"); return; }
            SaveConfig();
            RetainLogs();
            if (!ValidatePaths()) return;
            Thread t = new Thread(delegate()
            {
                lock (warmGuard)
                {
                    if (warmBusy) { Log("[预编译] 已有任务在进行, 跳过本次。"); return; }
                    warmBusy = true;
                }
                SetWarmBusy(true);
                try { RunPipelinesStage(); }
                finally { lock (warmGuard) { warmBusy = false; } SetWarmBusy(false); }
            });
            t.IsBackground = true;
            t.Start();
        }

        // 本轮游戏进程(含平滑运动副本 leonida_sm)。
        private static Process[] GameProcesses()
        {
            try
            {
                var a = Process.GetProcessesByName("leonida");
                var b = Process.GetProcessesByName("leonida_sm");
                var list = new List<Process>(a.Length + b.Length);
                list.AddRange(a);
                list.AddRange(b);
                return list.ToArray();
            }
            catch { return new Process[0]; }
        }

        // 退出后补编: 把本轮新绘制到的管线 warm --used 规整进管线库, 下一轮启动直接命中, 不再现场编译。
        // 不触碰 UI 控件; 可由监控线程与关窗兜底复用, 与手动预热/预编译通过 warmBusy 互斥。
        private void RunPostGameWarmup()
        {
            if (!IsMandy) return;
            lock (warmGuard)
            {
                if (warmBusy || postWarmDone || postWarmTried) return;
                postWarmTried = true;
                warmBusy = true;
            }
            try
            {
                string exe = MandyRuntimeExe();
                Log("[预热闭环] 开始后台补编本轮用到的管线并入库存档…");
                int code = RunMandyTool(exe, new string[] { "warm", "--used" }, "退出后管线补编");
                if (code == 0)
                {
                    postWarmDone = true;
                    Log("[预热闭环] 补编完成, 本轮管线已入库。");
                }
                else
                {
                    Log("[预热闭环] 补编退出码 " + code + ", 可下次预热重试。");
                }
            }
            catch (Exception ex)
            {
                Log("[预热闭环] 补编失败: " + ex.Message);
            }
            finally
            {
                lock (warmGuard) { warmBusy = false; }
            }
        }

        // 退出后补编闭环: 监控游戏进程退出, 本轮结束后把新绘制到的管线 warm --used 入库,
        // 下一轮启动直接从库加载, 不再现场编译。仅补编已用到的管线, 不做全量编译, 不下载替换。
        private void ArmPostGameWarmup()
        {
            if (postWarmArmed || !IsMandy) return;
            postWarmArmed = true;
            Thread t = new Thread(delegate()
            {
                try
                {
                    // 等游戏进程出现: 脚本要先加载库/查着色器才起 leonida(_sm).exe, 窗口放宽到 10 分钟。
                    DateTime deadline = DateTime.Now.AddSeconds(600);
                    bool appeared = false;
                    while (DateTime.Now < deadline)
                    {
                        if (GameProcesses().Length > 0) { appeared = true; gameSeen = true; break; }
                        Thread.Sleep(3000);
                    }
                    if (!appeared)
                    {
                        Log("[预热闭环] 10 分钟内未检测到游戏进程, 跳过退出后补编。");
                        return;
                    }

                    int pid = 0;
                    try { pid = GameProcesses().Select(p => p.Id).FirstOrDefault(); } catch { }
                    Log("[预热闭环] 检测到游戏进程 PID=" + pid + ", 等待退出后补编…");

                    // 等游戏进程全部退出, 再留 3s 让运行时把 early 清单/库写完。
                    while (GameProcesses().Length > 0) Thread.Sleep(5000);
                    Thread.Sleep(3000);

                    // 不依赖 UI 线程 Invoke: 后台线程直接跑补编; 子进程独立, 启动器关闭不影响已启动部分。
                    Thread wt = new Thread(delegate() { RunPostGameWarmup(); });
                    wt.IsBackground = true;
                    wt.Start();
                }
                catch (Exception ex)
                {
                    try { Log("[预热闭环] 监控异常: " + ex.Message); } catch { }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        // 关窗兜底: 本轮确实进过游戏、进程已退出、补编尚未跑时, 关窗前再起一次补编, 避免直接关窗丢闭环。
        // 不阻塞关闭: 起后台线程, 子进程独立运行; 启动器退出后已启动的补编子进程仍会继续跑完。
        private void PostGameWarmupFallback()
        {
            if (!IsMandy || !gameSeen) return;
            if (GameProcesses().Length > 0) return;          // 游戏还在跑, 留给监控线程/下次
            if (postWarmDone || postWarmTried || warmBusy) return;
            Thread wt = new Thread(delegate() { RunPostGameWarmup(); });
            wt.IsBackground = true;
            wt.Start();
        }

        // 清缓存重预热: 仅 mandy(Leonida) 移植层支持; 先删旧着色器/管线缓存再两段重编, 存档保留。
        private void ClearWarmAndPreload()
        {
            if (!IsMandy)
            {
                MessageBox.Show("「清缓存重预热」仅 mandy(Leonida) 源码移植层可用。", "提示");
                return;
            }
            RunMandyPreload(true);
        }

        private void RunPreload()
        {
            SaveConfig();
            RetainLogs();
            if (!ValidatePaths()) return;

            // mandy: 预热由启动器直接编排(着色器 shaders → 管线 warm), 缓存就绪后再进游戏。
            if (IsMandy)
            {
                RunMandyPreload(false);
                return;
            }

            // 预热缓存目录: 以界面填写为准, 留空走默认目录; 预热进程与游戏启动共用同一目录
            string cacheDir = cfg.CacheDir.Length > 0 ? cfg.CacheDir : DefaultCacheDir();
            try { Directory.CreateDirectory(cacheDir); } catch { }

            if (CacheReady())
            {
                Log("[跳过预热] 检测到已有可用着色器缓存(" + cacheDir + "), 无需重复预热; 如需强制重编请先删除缓存目录下的 shaders\\pipelines。");
                return;
            }

            Log("=== 独立预热着色器(victory preload) ===");
            Log("[预热缓存目录] " + cacheDir);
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
                // 显式把解析后的缓存目录带上预热进程, 避免落到默认位置
                psi.EnvironmentVariables["VICTORY_CACHE_DIR"] = cacheDir;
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

        private void OpenDirectory(string path, string label)
        {
            try
            {
                if (!Directory.Exists(path)) Directory.CreateDirectory(path);
                Process.Start("explorer.exe", path);
            }
            catch (Exception ex) { Log("[" + label + " 打开失败] " + ex.Message); }
        }

        private void OpenGamepad()
        {
            try { new GamepadForm().Show(); }
            catch (Exception ex) { Log("[手柄测试打开失败] " + ex.Message); }
        }

        private void OpenRelease()
        {
            try { new ReleaseForm(cfg, ConfigPath()).Show(); }
            catch (Exception ex) { Log("[移植层版本打开失败] " + ex.Message); }
        }

        private void OpenRuntime()
        {
            try { new RuntimeForm(cfg).Show(); }
            catch (Exception ex) { Log("[DLSS/FSR 运行时打开失败] " + ex.Message); }
        }

        // 版本规范: launcher-vYY.MMDD.xxx(如 v26.1201 = 2026-12-01, v26.1201.001 = 同日第 1 个构建, v26.0101 = 2026-01-01)。
        // 剥掉 launcher- 与前导 v, 按 '.' 分段填序值: [年份后两位, 月日 MMDD, 同日序号]。
        private static long[] ParseLauncherTag(string tag)
        {
            long[] v = new long[4];
            string s = tag ?? "";
            int dash = s.IndexOf('-');
            if (dash >= 0) s = s.Substring(dash + 1);
            s = s.TrimStart('v', 'V');
            string[] p = s.Split('.');
            for (int i = 0; i < 4; i++)
            {
                long n = 0;
                if (i < p.Length) long.TryParse(p[i], out n);
                v[i] = n;
            }
            return v;
        }

        // remote 是否比 local 更新: 按 年份 / 月日 / 同日序号 逐段比较, 不用字符串相等, 避免同包反复被判为新版
        private static bool IsNewer(string remoteTag, string localTag)
        {
            long[] a = ParseLauncherTag(remoteTag);
            long[] b = ParseLauncherTag(localTag);
            for (int i = 0; i < 3; i++)
            {
                if (a[i] != b[i]) return a[i] > b[i];
            }
            return false;
        }

        // ---------------------------- 上游源码只读监听 ----------------------------
        private sealed class UpCommit
        {
            public string Sha; public string Short; public string Date; public string Title;
        }

        // 读本地 mandy 源码 HEAD 的 40 位提交 sha(编译基线); 读不到返回空串。
        private string ReadLocalMandyHeadSha()
        {
            try
            {
                string gitDir = Path.Combine(RuntimeDir(), ".git");
                string head = File.ReadAllText(Path.Combine(gitDir, "HEAD")).Trim();
                string sha = null;
                if (head.StartsWith("ref:"))
                {
                    string rel = head.Substring(4).Trim();
                    string refFile = Path.Combine(gitDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(refFile)) sha = File.ReadAllText(refFile).Trim();
                    else
                    {
                        string packed = Path.Combine(gitDir, "packed-refs");
                        if (File.Exists(packed))
                        {
                            foreach (string line in File.ReadAllLines(packed))
                            {
                                if (line.EndsWith(" " + rel, StringComparison.Ordinal)) { sha = line.Split(' ')[0].Trim(); break; }
                            }
                        }
                    }
                }
                else sha = head;
                return (sha != null && sha.Length >= 40) ? sha.Substring(0, 40) : "";
            }
            catch { return ""; }
        }

        // 查询上游 main 最新提交并在界面展示; 只读取公开 API, 不下载/编译/替换。
        // 以本地编译基线 HEAD 为准比对落后提交数; 网络失败静默标注状态, 不弹窗。
        private void CheckUpstream(bool manual)
        {
            if (this.InvokeRequired) { try { this.Invoke((MethodInvoker)delegate { CheckUpstream(manual); }); } catch { } return; }
            lblUpstream.Text = "正在查询上游最新提交…";
            lblUpstream.ForeColor = Color.DimGray;

            Thread t = new Thread(delegate()
            {
                List<UpCommit> commits = new List<UpCommit>();
                string body = NetHelp.HttpGetBody(UpstreamCommitsApi);
                if (!string.IsNullOrEmpty(body))
                {
                    MatchCollection shas = Regex.Matches(body, "\"sha\"\\s*:\\s*\"([0-9a-f]{40})\"");
                    MatchCollection dates = Regex.Matches(body, "\"date\"\\s*:\\s*\"([^\"]+)\"");
                    MatchCollection msgs = Regex.Matches(body, "\"message\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                    int n = Math.Min(shas.Count, Math.Min(dates.Count, msgs.Count));
                    for (int i = 0; i < n; i++)
                    {
                        string sha = shas[i].Groups[1].Value;
                        string msg = msgs[i].Groups[1].Value.Replace("\\n", " ").Replace("\\\"", "\"").Replace("\\\\", "\\");
                        string title = msg.Split('\n')[0].Trim();
                        if (title.Length > 120) title = title.Substring(0, 120) + "…";
                        commits.Add(new UpCommit { Sha = sha, Short = sha.Substring(0, 9), Date = dates[i].Groups[1].Value, Title = title });
                    }
                }
                string local = ReadLocalMandyHeadSha();

                this.Invoke((MethodInvoker)delegate
                {
                    if (commits.Count == 0)
                    {
                        lblUpstream.Text = "上游状态未知(网络不可达或被限流, 稍后可点刷新)";
                        lblUpstream.ForeColor = Color.DimGray;
                        txtUpstreamNotes.Clear();
                        if (manual) Log("[上游] 查询失败: 网络不可达或被限流。");
                        return;
                    }
                    UpCommit latest = commits[0];
                    int localIdx = -1;
                    for (int i = 0; i < commits.Count; i++) { if (commits[i].Sha == local) { localIdx = i; break; } }
                    List<UpCommit> fresh = new List<UpCommit>();
                    if (localIdx < 0) fresh = commits;
                    else for (int i = 0; i < localIdx; i++) fresh.Add(commits[i]);

                    string date = latest.Date.Length >= 10 ? latest.Date.Substring(0, 10) : latest.Date;
                    if (fresh.Count == 0)
                    {
                        lblUpstream.Text = "上游已是当前基线 · 最新 " + latest.Short + " (" + date + ")";
                        lblUpstream.ForeColor = Color.SeaGreen;
                        txtUpstreamNotes.Text = latest.Short + " " + latest.Title;
                    }
                    else
                    {
                        lblUpstream.Text = "上游有 " + fresh.Count + " 个新提交 · 最新 " + latest.Short + " (" + date + ") · 仅展示未更新";
                        lblUpstream.ForeColor = Color.DarkOrange;
                        StringBuilder sb = new StringBuilder();
                        foreach (UpCommit c in fresh.Take(8)) sb.AppendLine(c.Short + " " + c.Title);
                        txtUpstreamNotes.Text = sb.ToString().TrimEnd();
                        Log("[上游] 发现 " + fresh.Count + " 个新提交, 最新 " + latest.Short + " (仅监听, 未下载/编译)。");
                    }
                    cfg.UpstreamSeenSha = latest.Sha;
                    try { SaveConfig(); } catch { }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        // 上游监听: 启动 5 秒后首次查询, 之后每 30 分钟轮询一次; 仅只读, 不触发下载/编译。
        private void StartUpstreamWatch()
        {
            try
            {
                upstreamTimer = new System.Windows.Forms.Timer();
                upstreamTimer.Interval = 30 * 60 * 1000;
                upstreamTimer.Tick += delegate { CheckUpstream(false); };
                upstreamTimer.Start();

                System.Windows.Forms.Timer first = new System.Windows.Forms.Timer();
                first.Interval = 5000;
                first.Tick += delegate { first.Stop(); first.Dispose(); CheckUpstream(false); };
                first.Start();
            }
            catch { }
        }

        // 版本检查: 直连 GitHub 公开 Release API, 不依赖自建服务器; 网络失败静默跳过。
        // 只认 launcher-v 前缀的 tag, 避免把仓库里其他旧 Release 误判为启动器更新。
        // 发现新版后内置下载: 先落到同目录 ChaomiLauncher.new.exe, 再由启动器自身 --apply-update 实例在程序内覆盖当前 exe 并重启, 不走外部批处理。
        private void CheckUpdate(bool manual)
        {
            lblVersion.Text = "检查更新中…";
            Thread t = new Thread(delegate()
            {
                string latest = null;
                string assetUrl = null;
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
                    Match a = Regex.Match(body, "\"browser_download_url\"\\s*:\\s*\"([^\"]+ChaomiLauncher\\.exe)\"");
                    if (a.Success) assetUrl = a.Groups[1].Value;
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
                        lblVersion.Text = "版本 " + LauncherTag.Replace("launcher-", "");
                        if (manual) Log("[检查更新] 暂未查到启动器发布, 或网络不可达, 已跳过。");
                        return;
                    }
                    if (!IsNewer(latest, LauncherTag))
                    {
                        lblVersion.Text = "版本 " + LauncherTag.Replace("launcher-", "") + " · 已是最新";
                        if (manual) Log("[检查更新] 当前已是最新。");
                        return;
                    }

                    // 有新版: 兜底拼下载直链, 后台下载到 .new.exe
                    if (string.IsNullOrEmpty(assetUrl))
                        assetUrl = "https://github.com/bailu12300/chaomi/releases/download/" + latest + "/ChaomiLauncher.exe";
                    string url = assetUrl;
                    lblVersion.Text = "发现新版 " + latest + " · 下载中…";
                    Log("[检查更新] 发现新版 " + latest + ", 开始下载更新包…");

                    Thread dl = new Thread(delegate()
                    {
                        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                        string neu = Path.Combine(dir, "ChaomiLauncher.new.exe");
                        bool ok = DownloadFile(url, neu);
                        this.Invoke((MethodInvoker)delegate()
                        {
                            if (ok)
                            {
                                Log("[更新] 新版已下载, 即将在启动器内部完成覆盖并重启。");
                                MessageBox.Show("新版 " + latest + " 已下载完成。" + Environment.NewLine +
                                    "启动器将退出并在内部完成版本覆盖后重启。", "更新",
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                                // 拉起自身替换实例(--apply-update): 由其在程序内等待旧版退出、覆盖 exe 并重启;
                                // 不生成、不调用外部 cmd/批处理脚本。
                                try
                                {
                                    Process.Start(new ProcessStartInfo
                                    {
                                        FileName = Process.GetCurrentProcess().MainModule.FileName,
                                        Arguments = "--apply-update",
                                        UseShellExecute = true
                                    });
                                }
                                catch (Exception ex) { Log("[更新] 拉起替换实例失败: " + ex.Message); }
                                Application.Exit();
                            }
                            else
                            {
                                lblVersion.Text = "有新版: " + latest;
                                Log("[更新] 下载失败, 请到 Release 页面手动下载: " + RepoReleasePage);
                                try { Process.Start(RepoReleasePage); } catch { }
                            }
                        });
                    });
                    dl.IsBackground = true;
                    dl.Start();
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        // 下载文件到本地, 成功且体积有效返回 true
        private bool DownloadFile(string url, string dest)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "ChaomiLauncher";
                req.Timeout = 20000;
                req.AllowAutoRedirect = true;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream rs = resp.GetResponseStream())
                using (FileStream fs = File.Create(dest))
                {
                    byte[] buf = new byte[8192];
                    int n;
                    while ((n = rs.Read(buf, 0, buf.Length)) > 0) fs.Write(buf, 0, n);
                }
                return File.Exists(dest) && new FileInfo(dest).Length > 10000;
            }
            catch { return false; }
        }

    }

    // ---------------------------- XInput 互操作 ----------------------------
    internal static class XInput
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Gamepad
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX, sThumbLY, sThumbRX, sThumbRY;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct State { public uint dwPacketNumber; public Gamepad Gamepad; }
        [StructLayout(LayoutKind.Sequential)]
        public struct Vibration { public ushort wLeftMotorSpeed; public ushort wRightMotorSpeed; }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint GetStateDelegate(uint dwUserIndex, ref State pState);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint SetStateDelegate(uint dwUserIndex, ref Vibration pVibration);

        private static GetStateDelegate _getState;
        private static SetStateDelegate _setState;
        // 实际加载到的 XInput 运行库(诊断显示用); 优先 1.4, 回退 1.3 / 9.1.0
        public static string LoadedDll = "";

        static XInput()
        {
            string[] candidates = { "xinput1_4.dll", "xinput1_3.dll", "xinput9_1_0.dll" };
            foreach (string dll in candidates)
            {
                IntPtr h = LoadLibrary(dll);
                if (h == IntPtr.Zero) continue;
                IntPtr g = GetProcAddress(h, "XInputGetState");
                IntPtr s = GetProcAddress(h, "XInputSetState");
                if (g != IntPtr.Zero && s != IntPtr.Zero)
                {
                    _getState = (GetStateDelegate)Marshal.GetDelegateForFunctionPointer(g, typeof(GetStateDelegate));
                    _setState = (SetStateDelegate)Marshal.GetDelegateForFunctionPointer(s, typeof(SetStateDelegate));
                    LoadedDll = dll;
                    return;
                }
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibrary(string lpLibFileName);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

        public const uint Success = 0;
        public const ushort DPAD_UP = 0x0001, DPAD_DOWN = 0x0002, DPAD_LEFT = 0x0004, DPAD_RIGHT = 0x0008;
        public const ushort START = 0x0010, BACK = 0x0020, LEFT_THUMB = 0x0040, RIGHT_THUMB = 0x0080;
        public const ushort LEFT_SHOULDER = 0x0100, RIGHT_SHOULDER = 0x0200;
        public const ushort A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;

        public static bool HasBackend { get { return _getState != null; } }

        public static bool GetState(uint index, out State state)
        {
            state = new State();
            if (_getState == null) return false;
            return _getState(index, ref state) == Success;
        }

        public static void SetVibration(uint index, ushort left, ushort right)
        {
            if (_setState == null) return;
            Vibration v = new Vibration();
            v.wLeftMotorSpeed = left;
            v.wRightMotorSpeed = right;
            _setState(index, ref v);
        }
    }

    // ---------------------------- 网络 / 下载辅助 ----------------------------
    internal static class NetHelp
    {
        internal static string HttpGetBody(string url)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "ChaomiLauncher";
                req.Timeout = 8000;
                req.AllowAutoRedirect = true;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream rs = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(rs, Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
            catch { return null; }
        }

        internal static bool DownloadFile(string url, string dest)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "ChaomiLauncher";
                req.Timeout = 20000;
                req.AllowAutoRedirect = true;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream rs = resp.GetResponseStream())
                using (FileStream fs = File.Create(dest))
                {
                    byte[] buf = new byte[8192];
                    int n;
                    while ((n = rs.Read(buf, 0, buf.Length)) > 0) fs.Write(buf, 0, n);
                }
                return File.Exists(dest) && new FileInfo(dest).Length > 1000;
            }
            catch { return false; }
        }

        internal static string FormatSize(long bytes)
        {
            if (bytes >= 1048576) return (bytes / 1048576).ToString() + " MB";
            if (bytes >= 1024) return (bytes / 1024).ToString() + " KB";
            return bytes.ToString() + " B";
        }
    }

    // ---------------------------- 移植层版本窗口(独立入口) ----------------------------
    internal class ReleaseForm : Form
    {
        // 静态清单: Actions 定时生成提交仓库, 启动器走 raw/Pages 匿名静态资源, 绕开匿名 GitHub API 限流(403)。
        private const string ManifestRaw = "https://raw.githubusercontent.com/bailu12300/chaomi/main/docs/port-releases.json";
        private const string ManifestPages = "https://bailu12300.github.io/chaomi/port-releases.json";
        private const string RepoReleasesApi = "https://api.github.com/repos/bailu12300/chaomi/releases?per_page=100";
        private const string UpstreamPrefix = "upstream-";
        private const int KeepLocal = 3;

        private readonly LauncherConfig cfg;
        private readonly string configPath;
        private List<ReleaseItem> items = new List<ReleaseItem>();
        private List<ReleaseItem> visible = new List<ReleaseItem>();

        private ListBox lstRelease;
        private Button btnRefresh, btnApplyRelease, btnRollback, btnClose;
        private Label lblStatus;

        internal ReleaseForm(LauncherConfig config, string cfgPath)
        {
            cfg = config;
            configPath = cfgPath;
            Icon = MainForm.LoadAppIcon();
            Text = "移植层版本";
            Width = 540;
            Height = 380;
            Font = new Font("Microsoft YaHei", 9F);
            StartPosition = FormStartPosition.CenterParent;
            BuildUi();
            RefreshReleases();
        }

        private void BuildUi()
        {
            Label tip = new Label();
            tip.Text = "当前固定使用 mandy（Leonida Continued）移植层; 运行时随启动器整包携带, 位于 exe 旁 mandy 目录, 无需本机源码树或编译环境。";
            tip.Location = new Point(12, 10);
            tip.Size = new Size(510, 30);
            this.Controls.Add(tip);

            lstRelease = new ListBox();
            lstRelease.Location = new Point(12, 46);
            lstRelease.Size = new Size(510, 190);
            lstRelease.SelectedIndexChanged += delegate { UpdateApplyButton(); };
            this.Controls.Add(lstRelease);

            btnRefresh = new Button();
            btnRefresh.Text = "刷新列表";
            btnRefresh.Location = new Point(12, 250);
            btnRefresh.Size = new Size(90, 28);
            btnRefresh.Click += delegate { RefreshReleases(); };
            this.Controls.Add(btnRefresh);

            btnApplyRelease = new Button();
            btnApplyRelease.Text = "下载并切换";
            btnApplyRelease.Location = new Point(112, 250);
            btnApplyRelease.Size = new Size(120, 28);
            btnApplyRelease.Enabled = false;
            btnApplyRelease.Click += delegate { ApplyRelease(); };
            this.Controls.Add(btnApplyRelease);

            btnRollback = new Button();
            btnRollback.Text = "回滚上一版";
            btnRollback.Location = new Point(240, 250);
            btnRollback.Size = new Size(120, 28);
            btnRollback.Click += delegate { RollbackLast(); };
            this.Controls.Add(btnRollback);

            lblStatus = new Label();
            lblStatus.Location = new Point(12, 300);
            lblStatus.Size = new Size(380, 30);
            this.Controls.Add(lblStatus);

            btnClose = new Button();
            btnClose.Text = "关闭";
            btnClose.Location = new Point(426, 298);
            btnClose.Size = new Size(96, 28);
            btnClose.Click += delegate { this.Close(); };
            this.Controls.Add(btnClose);
        }

        private void RefreshReleases()
        {
            lblStatus.Text = "正在拉取移植层版本列表…";
            btnRefresh.Enabled = false;
            Thread t = new Thread(delegate()
            {
                List<ReleaseItem> loaded = FetchReleases();
                this.Invoke((MethodInvoker)delegate()
                {
                    items = loaded;
                    RenderList();
                    btnRefresh.Enabled = true;
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        private void RenderList()
        {
            lstRelease.Items.Clear();
            visible.Clear();
            int switchable = 0;
            foreach (ReleaseItem r in items)
            {
                visible.Add(r);
                if (r.CanSwitch) switchable++;
                string cur = r.Tag == cfg.UpstreamTag && r.Tag.Length > 0 ? "  [当前]" : "";
                string up = r.IsUpstream ? "  · 上游" : "";
                string score = r.Score > 0 ? "  ·  " + r.Score.ToString("0.0") + "%" : "";
                string vendor = r.Vendor.Length > 0 ? " [" + r.Vendor + "]" : "";
                string rank = r.Rank > 0 ? "#" + r.Rank + "  " : "";
                string name = r.Name.Length > 0 ? r.Name + "  " : "";
                string tag = r.NTag ? "  [N卡]" : "";
                string reports = "  (N" + r.NReports + "/A" + r.AReports + ")";
                string kindBadge = r.Kind == "source" ? "  [源码自编译]" : r.Kind == "zip" ? "  [覆盖包]" : "  [单 exe]";
                string badge = r.CanSwitch ? "" : "  [暂不可切]";
                lstRelease.Items.Add(rank + vendor + tag + kindBadge + " " + name + r.UpTag + score + reports + up + badge + cur);
            }
            if (items.Count == 0)
                lblStatus.Text = "未查到移植层版本(可能网络受限, 请稍后刷新)。";
            else if (switchable == 0)
                lblStatus.Text = "暂无可选用的移植层(无 N 卡标签或不适配本机)。";
            else
                lblStatus.Text = "共 " + items.Count + " 个移植层; 源码自编译型在本机目录运行, 单 exe/覆盖包支持下载替换。";
            UpdateApplyButton();
        }

        // 数据源: 固定指定 mandy(Leonida Continued) 源码自编译移植层, 不再按榜单前三动态收录。
        private List<ReleaseItem> FetchReleases()
        {
            List<ReleaseItem> list = new List<ReleaseItem>();
            ReleaseItem m = new ReleaseItem();
            m.Repo = "ProjectLeonida/mandy";
            m.Name = "mandy (Leonida Continued)";
            m.UpTag = "main";
            m.Tag = "";
            m.Url = "https://github.com/ProjectLeonida/mandy";
            m.Score = 66.5;
            m.NTag = true;
            m.NReports = 22;
            m.AReports = 4;
            m.Vendor = "NVIDIA/AMD";
            m.Kind = "source";
            m.IsUpstream = false;
            m.Rank = 1;
            list.Add(m);
            return list;
        }

        private static List<ReleaseItem> ParseManifest(string body)
        {
            List<ReleaseItem> list = new List<ReleaseItem>();
            if (body == null) return list;
            Match arr = Regex.Match(body, "\"releases\"\\s*:\\s*\\[(.*)\\]", RegexOptions.Singleline);
            if (!arr.Success) return list;
            MatchCollection objs = Regex.Matches(arr.Groups[1].Value, "\\{[^{}]*\\}", RegexOptions.Singleline);
            foreach (Match om in objs)
            {
                string o = om.Value;
                string upTag = JStr(o, "upstreamTag");
                if (upTag.Length == 0) continue;
                ReleaseItem r = new ReleaseItem();
                r.UpTag = upTag;
                r.Tag = JStr(o, "mirrorTag");
                r.Url = JStr(o, "url");
                r.Name = JStr(o, "name");
                r.Vendor = JStr(o, "vendor");
                r.Kind = JStr(o, "kind");
                int rank; int.TryParse(JStr(o, "rank"), out rank); r.Rank = rank;
                double score; double.TryParse(JStr(o, "score"), out score); r.Score = score;
                r.NTag = JBool(o, "nTag");
                r.NReports = JInt(o, "nReports");
                r.AReports = JInt(o, "aReports");
                r.IsUpstream = JBool(o, "upstream");
                r.Ver = ParseVer(upTag);
                list.Add(r);
            }
            list.Sort((a, b) =>
            {
                if (a.Rank != b.Rank) return a.Rank.CompareTo(b.Rank);
                return CompareVer(a.Ver, b.Ver);
            });
            return list;
        }

        private static string JStr(string obj, string key)
        {
            Match m = Regex.Match(obj, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : "";
        }

        private static bool JBool(string obj, string key)
        {
            Match m = Regex.Match(obj, "\"" + key + "\"\\s*:\\s*(true|false)");
            return m.Success && m.Groups[1].Value == "true";
        }

        private static int JInt(string obj, string key)
        {
            Match m = Regex.Match(obj, "\"" + key + "\"\\s*:\\s*([0-9]+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        // 兜底: 清单不可用时, 回退本人仓匿名 API 解析 upstream-* 镜像(可能被 403 限流)。
        private List<ReleaseItem> FetchUpstreamFallback()
        {
            List<ReleaseItem> result = new List<ReleaseItem>();
            string body = NetHelp.HttpGetBody(RepoReleasesApi);
            if (body == null) return result;

            MatchCollection tags = Regex.Matches(body, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
            MatchCollection times = Regex.Matches(body, "\"published_at\"\\s*:\\s*\"([^\"]+)\"");
            for (int i = 0; i < tags.Count; i++)
            {
                string tag = tags[i].Groups[1].Value;
                if (!tag.StartsWith(UpstreamPrefix, StringComparison.Ordinal)) continue;
                string upTag = tag.Substring(UpstreamPrefix.Length);
                string pub = i < times.Count ? times[i].Groups[1].Value : "";
                string url = "https://github.com/bailu12300/chaomi/releases/download/" + tag + "/victory.exe";
                ReleaseItem r = new ReleaseItem();
                r.Tag = tag; r.UpTag = upTag; r.Url = url; r.Published = pub; r.Ver = ParseVer(upTag);
                r.Name = "VIctory-NVIDIA"; r.Vendor = "NVIDIA";
                r.Kind = "exe"; r.NTag = true; r.IsUpstream = true; r.Rank = 0;
                result.Add(r);
            }

            result.Sort((a, b) => CompareVer(a.Ver, b.Ver));
            for (int i = 0; i < result.Count; i++) result[i].Rank = i + 1;
            return result;
        }

        // vYYYY.MM.DD.NN -> 4 段整数; 段不足补 0, 容错短 tag
        private static long[] ParseVer(string upTag)
        {
            long[] v = new long[4];
            string s = upTag.TrimStart('v', 'V');
            string[] p = s.Split('.');
            for (int i = 0; i < 4; i++)
            {
                long n = 0;
                if (i < p.Length) long.TryParse(p[i], out n);
                v[i] = n;
            }
            return v;
        }

        // 降序(新在前): a 比 b 新时 a 排在前
        private static int CompareVer(long[] a, long[] b)
        {
            for (int i = 0; i < 4; i++)
            {
                if (a[i] != b[i]) return b[i].CompareTo(a[i]);
            }
            return 0;
        }

        private void UpdateApplyButton()
        {
            int idx = lstRelease.SelectedIndex;
            if (idx < 0 || idx >= visible.Count)
            {
                btnApplyRelease.Enabled = false;
                return;
            }
            ReleaseItem r = visible[idx];
            btnApplyRelease.Enabled = r.CanSwitch;
            btnApplyRelease.Text = r.Kind == "source" ? "打开目录" : "下载并切换";
            if (!r.CanSwitch) lblStatus.Text = SwitchReason(r);
        }

        private static string SwitchReason(ReleaseItem r)
        {
            if (!r.NTag) return "该版本未携带 NVIDIA 标签, 暂不可切换。";
            if (r.Kind != "exe" && r.NReports < r.AReports) return "AMD 倾向整包, 本机 N 卡不适配, 暂不可切换。";
            return "该版本暂不支持切换。";
        }

        // 源码自编译型移植层: 不下载不替换, 仅打开本机源码目录(编译/运行由其自带脚本完成)。
        private void OpenSourceLayer(ReleaseItem r)
        {
            string dir = cfg.MandyDir;
            if (!Directory.Exists(dir))
            {
                MessageBox.Show("未找到 " + r.Name + " 源码目录: " + dir +
                    "\n请先克隆该仓库到本机并完成首次编译(见移植层 README)。",
                    "源码型移植层", MessageBoxButtons.OK, MessageBoxIcon.Information);
                lblStatus.Text = "源码目录不存在: " + dir;
                return;
            }
            try { Process.Start("explorer.exe", "\"" + dir + "\""); } catch { }
            lblStatus.Text = "已打开 " + r.Name + " 源码目录: " + dir;
        }

        // 快照备份时排除的缓存 / 日志 / 备份目录
        private static readonly string[] BackupExclude = { "cache", "logs", "warmed", "versions" };

        private void ApplyRelease()
        {
            int idx = lstRelease.SelectedIndex;
            if (idx < 0 || idx >= visible.Count)
            {
                MessageBox.Show("请先在列表里选择一个版本。", "提示");
                return;
            }
            ReleaseItem r = visible[idx];
            if (!r.CanSwitch)
            {
                MessageBox.Show(SwitchReason(r), "暂不可切换", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (r.Kind == "source")
            {
                OpenSourceLayer(r);
                return;
            }
            string dir = cfg.VictoryDir;
            if (!Directory.Exists(dir))
            {
                MessageBox.Show("移植层目录不存在: " + dir, "提示");
                return;
            }

            if (r.Kind != "exe")
            {
                DialogResult dr = MessageBox.Show(
                    "该版本为压缩包(zip), 将解压覆盖移植层目录。\n覆盖前会自动备份当前版本快照, 可在本面板回滚上一版。\n\n确定切换到 " + r.UpTag + " 吗?",
                    "覆盖确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
                if (dr != DialogResult.OK) return;
            }

            btnApplyRelease.Enabled = false;
            lblStatus.Text = "正在下载 " + r.UpTag + " …";
            Thread t = new Thread(delegate()
            {
                string versionsDir = Path.Combine(dir, "versions");
                Directory.CreateDirectory(versionsDir);
                bool ok = false;
                string err = "";
                try
                {
                    if (r.Kind == "exe")
                    {
                        string local = Path.Combine(versionsDir, "victory-" + r.UpTag + ".exe");
                        if (!File.Exists(local) || new FileInfo(local).Length < 1000000)
                            ok = NetHelp.DownloadFile(r.Url, local);
                        else
                            ok = true;
                        if (ok)
                        {
                            string target = Path.Combine(dir, cfg.VictoryExe);
                            File.Copy(local, target, true);
                        }
                    }
                    else
                    {
                        string zip = Path.Combine(versionsDir, "portable-" + r.UpTag + ".zip");
                        if (!File.Exists(zip) || new FileInfo(zip).Length < 1000)
                            ok = NetHelp.DownloadFile(r.Url, zip);
                        else
                            ok = true;
                        if (ok)
                        {
                            // 覆盖前把当前目录打成快照, 供回滚上一版
                            string backup = Path.Combine(versionsDir, "backup.zip");
                            BackupDirectory(dir, backup, BackupExclude);
                            ExtractZipSmart(zip, dir);
                        }
                    }
                    if (ok)
                    {
                        cfg.UpstreamTag = r.Tag;
                        cfg.UpstreamRank = r.Rank;
                        cfg.Save(configPath);
                        PruneLocalVersions(versionsDir);
                    }
                }
                catch (Exception ex) { err = ex.Message; ok = false; }

                this.Invoke((MethodInvoker)delegate()
                {
                    btnApplyRelease.Enabled = true;
                    if (ok)
                    {
                        lblStatus.Text = "已切换到 " + r.UpTag + "。";
                        MessageBox.Show("已下载并切换到 " + r.UpTag + "。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        RefreshReleases();
                    }
                    else
                    {
                        lblStatus.Text = "切换失败: " + err;
                        MessageBox.Show("切换失败, 请先关闭游戏后重试。" + Environment.NewLine + err, "失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        // 回滚到最近一次覆盖前的目录快照
        private void RollbackLast()
        {
            string dir = cfg.VictoryDir;
            string backup = Path.Combine(dir, "versions", "backup.zip");
            if (!File.Exists(backup))
            {
                MessageBox.Show("暂无可用的回滚快照(仅解压覆盖过压缩包后才会生成快照)。", "回滚", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DialogResult dr = MessageBox.Show("将把移植层目录还原到上一版快照, 当前未备份的改动会被覆盖。\n确定回滚吗?", "回滚确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (dr != DialogResult.OK) return;

            btnRollback.Enabled = false;
            lblStatus.Text = "正在回滚上一版…";
            Thread t = new Thread(delegate()
            {
                bool ok = false;
                string err = "";
                try
                {
                    ExtractZipSmart(backup, dir);
                    cfg.UpstreamTag = "";
                    cfg.UpstreamRank = 0;
                    cfg.Save(configPath);
                    ok = true;
                }
                catch (Exception ex) { err = ex.Message; }
                this.Invoke((MethodInvoker)delegate()
                {
                    btnRollback.Enabled = true;
                    if (ok)
                    {
                        lblStatus.Text = "已回滚到上一版。";
                        MessageBox.Show("已回滚到上一版快照。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        RefreshReleases();
                    }
                    else
                    {
                        lblStatus.Text = "回滚失败: " + err;
                        MessageBox.Show("回滚失败: " + err, "失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        // 打包目录到 zip, 排除指定缓存/日志/备份子目录
        private static void BackupDirectory(string srcDir, string zipPath, string[] excludeDirs)
        {
            if (File.Exists(zipPath)) { try { File.Delete(zipPath); } catch { } }
            using (FileStream fs = File.Create(zipPath))
            using (ZipArchive arch = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (string file in Directory.GetFiles(srcDir, "*", SearchOption.AllDirectories))
                {
                    string rel = file.Substring(srcDir.Length).TrimStart('\\', '/');
                    bool excluded = false;
                    foreach (string ex in excludeDirs)
                    {
                        if (rel.Equals(ex, StringComparison.OrdinalIgnoreCase) ||
                            rel.StartsWith(ex + "\\", StringComparison.OrdinalIgnoreCase) ||
                            rel.StartsWith(ex + "/", StringComparison.OrdinalIgnoreCase))
                        { excluded = true; break; }
                    }
                    if (excluded) continue;
                    arch.CreateEntryFromFile(file, rel);
                }
            }
        }

        // 解压到目标目录; 若包内所有文件都套在同一顶层目录下, 自动剥掉该层
        private static void ExtractZipSmart(string zip, string targetDir)
        {
            using (ZipArchive arch = ZipFile.OpenRead(zip))
            {
                string topDir = null;
                bool nested = true;
                foreach (ZipArchiveEntry e in arch.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    int slash = e.FullName.IndexOf('/');
                    if (slash <= 0) { nested = false; break; }
                    string top = e.FullName.Substring(0, slash);
                    if (topDir == null) topDir = top;
                    else if (topDir != top) { nested = false; break; }
                }
                foreach (ZipArchiveEntry e in arch.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    string rel = e.FullName;
                    if (nested && topDir != null)
                    {
                        int slash = rel.IndexOf('/');
                        if (slash >= 0) rel = rel.Substring(slash + 1);
                    }
                    string dest = Path.Combine(targetDir, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    e.ExtractToFile(dest, true);
                }
            }
        }

        private void PruneLocalVersions(string versionsDir)
        {
            DirectoryInfo di = new DirectoryInfo(versionsDir);
            // 单 exe 备份与留档 zip 各自按时间倒序保留 KeepLocal; backup.zip 是回滚快照, 不清理。
            PrunePattern(di, "victory-*.exe");
            PrunePattern(di, "portable-*.zip");
        }

        private static void PrunePattern(DirectoryInfo di, string pattern)
        {
            FileInfo[] files = di.GetFiles(pattern);
            Array.Sort(files, delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
            for (int i = KeepLocal; i < files.Length; i++)
            {
                try { files[i].Delete(); } catch { }
            }
        }

        private class ReleaseItem
        {
            public string Tag = "";          // 本人仓镜像 tag
            public string UpTag = "";
            public string Repo = "";          // 上游仓库 owner/name
            public string Url = "";
            public string Published = "";
            public long[] Ver = new long[4];
            public int Rank;                  // 榜单名次 1/2/3; 兜底 API 为本地序号
            public string Name = "";
            public double Score;
            public string Vendor = "";
            public string Kind = "exe";
            public bool NTag;                 // 是否携带 NVIDIA 标签(byVendor.NVIDIA 有报告)
            public int NReports;
            public int AReports;
            public bool IsUpstream;
            // 可选用: 带 N 标签; 单 exe 直接替换, zip 覆盖包要求 N 报告占优(排除 AMD 主导整包在 N 卡机器误切),
            // source 为源码自编译移植层(本机目录, 不走下载替换)。
            public bool CanSwitch
            {
                get
                {
                    if (!NTag) return false;
                    if (Kind == "source" || Kind == "exe") return true;
                    return NReports >= AReports;
                }
            }
        }
    }

    // ---------------------------- DLSS / FSR 运行时窗口(独立入口) ----------------------------
    internal class RuntimeForm : Form
    {
        private const string RepoReleasesApi = "https://api.github.com/repos/bailu12300/chaomi/releases?per_page=100";
        private const string RuntimePrefix = "runtime-";
        private const string RuntimeZipName = "runtime-dlss-fsr.zip";
        private const string RepoReleaseDownload = "https://github.com/bailu12300/chaomi/releases/download/";

        // 运行时清单: 相对移植层目录 / 最小有效字节 / 分组
        private static readonly string[][] RuntimeFiles = new string[][]
        {
            new string[] { @"Streamline\bin\x64\nvngx_dlss.dll",            "10000000", "DLSS 超分" },
            new string[] { @"Streamline\bin\x64\nvngx_dlssg.dll",          "1000000",  "DLSS 帧生成" },
            new string[] { @"Streamline\bin\x64\sl.common.dll",             "100000",   "DLSS 运行时" },
            new string[] { @"Streamline\bin\x64\sl.dlss.dll",               "100000",   "DLSS 运行时" },
            new string[] { @"Streamline\bin\x64\sl.dlss_g.dll",             "100000",   "DLSS 运行时" },
            new string[] { @"Streamline\bin\x64\sl.interposer.dll",          "100000",   "DLSS 运行时" },
            new string[] { @"Streamline\bin\x64\sl.pcl.dll",                "100000",   "DLSS 运行时" },
            new string[] { @"Streamline\bin\x64\sl.reflex.dll",            "100000",   "DLSS 运行时" },
            new string[] { @"fidelityfx\amd_fidelityfx_framegeneration_dx12.dll", "5000000", "FSR 帧生成" },
            new string[] { @"fidelityfx\amd_fidelityfx_loader_dx12.dll",     "10000",    "FSR 帧生成" },
            new string[] { @"D3D12\D3D12Core.dll",                          "1000000",  "D3D12 运行时" },
        };

        private readonly LauncherConfig cfg;
        private ListBox lstRuntime;
        private Button btnCheckRuntime, btnApplyRuntime, btnClose;
        private Label lblStatus;

        internal RuntimeForm(LauncherConfig config)
        {
            cfg = config;
            Icon = MainForm.LoadAppIcon();
            Text = "DLSS / FSR 运行时";
            Width = 540;
            Height = 380;
            Font = new Font("Microsoft YaHei", 9F);
            StartPosition = FormStartPosition.CenterParent;
            BuildUi();
            CheckRuntime();
        }

        private void BuildUi()
        {
            Label tip = new Label();
            tip.Text = "检查 DLSS / FSR 运行时是否齐全; 缺失时从远端一键补齐, 不内置在启动器内。";
            tip.Location = new Point(12, 10);
            tip.Size = new Size(510, 30);
            this.Controls.Add(tip);

            lstRuntime = new ListBox();
            lstRuntime.Location = new Point(12, 46);
            lstRuntime.Size = new Size(510, 190);
            this.Controls.Add(lstRuntime);

            btnCheckRuntime = new Button();
            btnCheckRuntime.Text = "检查状态";
            btnCheckRuntime.Location = new Point(12, 250);
            btnCheckRuntime.Size = new Size(90, 28);
            btnCheckRuntime.Click += delegate { CheckRuntime(); };
            this.Controls.Add(btnCheckRuntime);

            btnApplyRuntime = new Button();
            btnApplyRuntime.Text = "一键补齐";
            btnApplyRuntime.Location = new Point(112, 250);
            btnApplyRuntime.Size = new Size(120, 28);
            btnApplyRuntime.Click += delegate { ApplyRuntime(); };
            this.Controls.Add(btnApplyRuntime);

            lblStatus = new Label();
            lblStatus.Location = new Point(12, 300);
            lblStatus.Size = new Size(380, 30);
            this.Controls.Add(lblStatus);

            btnClose = new Button();
            btnClose.Text = "关闭";
            btnClose.Location = new Point(426, 298);
            btnClose.Size = new Size(96, 28);
            btnClose.Click += delegate { this.Close(); };
            this.Controls.Add(btnClose);
        }

        private void CheckRuntime()
        {
            lstRuntime.Items.Clear();
            int missing = 0;
            string dir = cfg.VictoryDir;
            foreach (string[] row in RuntimeFiles)
            {
                string rel = row[0];
                long min = long.Parse(row[1]);
                string kind = row[2];
                string full = Path.Combine(dir, rel);
                bool ok = File.Exists(full) && new FileInfo(full).Length >= min;
                if (!ok) missing++;
                string size = File.Exists(full) ? NetHelp.FormatSize(new FileInfo(full).Length) : "-";
                lstRuntime.Items.Add((ok ? "✓" : "✗") + " [" + kind + "] " + rel + "  (" + size + ")");
            }
            lblStatus.Text = missing == 0 ? "运行时齐全: DLSS / FSR 可正常使用。" : "缺少 " + missing + " 个运行时文件, 可点“一键补齐”。";
            btnApplyRuntime.Enabled = missing > 0;
        }

        private void ApplyRuntime()
        {
            btnApplyRuntime.Enabled = false;
            lblStatus.Text = "正在查询远端运行时包…";
            Thread t = new Thread(delegate()
            {
                string zipUrl = null;
                string body = NetHelp.HttpGetBody(RepoReleasesApi);
                if (body != null)
                {
                    MatchCollection tags = Regex.Matches(body, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                    foreach (Match m in tags)
                    {
                        if (m.Groups[1].Value.StartsWith(RuntimePrefix, StringComparison.Ordinal))
                        {
                            // 资产名固定, 按 tag 拼直链, 避免 tag/资产索引错位
                            zipUrl = RepoReleaseDownload + m.Groups[1].Value + "/" + RuntimeZipName;
                            break;
                        }
                    }
                }

                bool ok = false;
                string err = "";
                string zip = null;
                try
                {
                    if (zipUrl == null) throw new Exception("远端暂未发布运行时包(runtime-* Release)。");
                    zip = Path.Combine(Path.GetTempPath(), "chaomi-runtime.zip");
                    ok = NetHelp.DownloadFile(zipUrl, zip);
                    if (!ok) throw new Exception("运行时包下载失败。");
                    ExtractZip(zip, cfg.VictoryDir);
                }
                catch (Exception ex) { err = ex.Message; ok = false; }

                this.Invoke((MethodInvoker)delegate()
                {
                    try { if (zip != null && File.Exists(zip)) File.Delete(zip); } catch { }
                    btnApplyRuntime.Enabled = true;
                    if (ok)
                    {
                        CheckRuntime();
                        MessageBox.Show("运行时已补齐。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        lblStatus.Text = "补齐失败: " + err;
                        MessageBox.Show("补齐失败: " + err, "失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        private void ExtractZip(string zip, string targetDir)
        {
            using (ZipArchive arch = ZipFile.OpenRead(zip))
            {
                foreach (ZipArchiveEntry e in arch.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    string dest = Path.Combine(targetDir, e.FullName);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    e.ExtractToFile(dest, true);
                }
            }
        }
    }

    // ---------------------------- 手柄测试窗口 ----------------------------
    internal class GamepadForm : Form
    {
        private ComboBox cboSlot;
        private Label lblConn;
        private System.Windows.Forms.Timer timer;
        private uint slot;
        private readonly Dictionary<ushort, Button> buttons = new Dictionary<ushort, Button>();
        private ProgressBar barLT, barRT;
        private Label valLT, valRT, valLX, valLY, valRX, valRY;
        // 上一轮状态缓存: 仅在数值变化时刷新控件, 避免每帧全量重绘造成的反馈迟滞
        private bool prevConn;
        private ushort prevButtons;
        private byte prevLT, prevRT;
        private short prevLX, prevLY, prevRX, prevRY;
        // 连续掉线次数与迟滞阈值(10ms 轮询, 约 150ms 内的瞬断不判离线, 抗蓝牙重连抖动)
        private int missCount;
        private uint prevSlot;
        private const int MissThreshold = 15;

        public GamepadForm()
        {
            Icon = MainForm.LoadAppIcon();
            Text = "手柄功能测试 (XInput)";
            Width = 640;
            Height = 600;
            Font = new Font("Microsoft YaHei", 9F);
            StartPosition = FormStartPosition.CenterParent;
            BuildUi();

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 10;
            timer.Tick += delegate { Poll(); };
            timer.Start();

            FormClosing += delegate { XInput.SetVibration(slot, 0, 0); timer.Stop(); };
        }

        private void BuildUi()
        {
            Label l0 = new Label();
            l0.Text = "手柄序号:"; l0.Location = new Point(12, 16); l0.Width = 70;
            this.Controls.Add(l0);

            cboSlot = new ComboBox();
            cboSlot.DropDownStyle = ComboBoxStyle.DropDownList;
            cboSlot.Location = new Point(86, 12);
            cboSlot.Width = 120;
            for (uint i = 0; i < 4; i++) cboSlot.Items.Add("手柄 " + (i + 1));
            cboSlot.SelectedIndex = 0;
            cboSlot.SelectedIndexChanged += delegate { slot = (uint)cboSlot.SelectedIndex; missCount = 0; ClearPrevState(); };
            this.Controls.Add(cboSlot);

            lblConn = new Label();
            lblConn.Location = new Point(220, 16);
            lblConn.Width = 380;
            lblConn.ForeColor = Color.DarkRed;
            this.Controls.Add(lblConn);

            // 按键区: 肩键 / 系统键
            AddButton(XInput.LEFT_SHOULDER, "LB", 12, 52);
            AddButton(XInput.RIGHT_SHOULDER, "RB", 84, 52);
            AddButton(XInput.BACK, "Back", 156, 52);
            AddButton(XInput.START, "Start", 228, 52);
            AddButton(XInput.LEFT_THUMB, "LS 按压", 300, 52);
            AddButton(XInput.RIGHT_THUMB, "RS 按压", 386, 52);

            // 方向键
            AddButton(XInput.DPAD_UP, "↑", 12, 104);
            AddButton(XInput.DPAD_DOWN, "↓", 12, 142);
            AddButton(XInput.DPAD_LEFT, "←", 50, 123);
            AddButton(XInput.DPAD_RIGHT, "→", 88, 123);

            // ABXY
            AddButton(XInput.A, "A", 228, 104);
            AddButton(XInput.B, "B", 300, 104);
            AddButton(XInput.X, "X", 228, 142);
            AddButton(XInput.Y, "Y", 300, 142);

            // 扳机
            Label llt = new Label(); llt.Text = "LT"; llt.Location = new Point(12, 196); llt.Width = 30; this.Controls.Add(llt);
            barLT = MakeBar(48, 194, 240); valLT = MakeVal(300, 196);
            Label lrt = new Label(); lrt.Text = "RT"; lrt.Location = new Point(12, 226); lrt.Width = 30; this.Controls.Add(lrt);
            barRT = MakeBar(48, 224, 240); valRT = MakeVal(300, 226);

            // 摇杆数值
            Label lj = new Label(); lj.Text = "左摇杆  X:"; lj.Location = new Point(12, 262); lj.Width = 80; this.Controls.Add(lj);
            valLX = MakeVal(96, 262);
            Label lj2 = new Label(); lj2.Text = "Y:"; lj2.Location = new Point(190, 262); lj2.Width = 24; this.Controls.Add(lj2);
            valLY = MakeVal(216, 262);

            Label rj = new Label(); rj.Text = "右摇杆  X:"; rj.Location = new Point(12, 292); rj.Width = 80; this.Controls.Add(rj);
            valRX = MakeVal(96, 292);
            Label rj2 = new Label(); rj2.Text = "Y:"; rj2.Location = new Point(190, 292); rj2.Width = 24; this.Controls.Add(rj2);
            valRY = MakeVal(216, 292);

            // 振动测试
            Label lv = new Label(); lv.Text = "振动测试:"; lv.Location = new Point(12, 336); lv.Width = 70; this.Controls.Add(lv);
            Button bvL = new Button(); bvL.Text = "左马达"; bvL.Location = new Point(86, 332); bvL.Width = 90;
            bvL.Click += delegate { Vibrate(65535, 0); }; this.Controls.Add(bvL);
            Button bvR = new Button(); bvR.Text = "右马达"; bvR.Location = new Point(184, 332); bvR.Width = 90;
            bvR.Click += delegate { Vibrate(0, 65535); }; this.Controls.Add(bvR);
            Button bvBoth = new Button(); bvBoth.Text = "双马达"; bvBoth.Location = new Point(282, 332); bvBoth.Width = 90;
            bvBoth.Click += delegate { Vibrate(65535, 65535); }; this.Controls.Add(bvBoth);
            Button bvStop = new Button(); bvStop.Text = "停止振动"; bvStop.Location = new Point(380, 332); bvStop.Width = 90;
            bvStop.Click += delegate { XInput.SetVibration(slot, 0, 0); }; this.Controls.Add(bvStop);

            Label note = new Label();
            note.Text = "说明: 仅识别 XInput 兼容手柄(Xbox 手柄、带 XInput 转换器的设备)。PS 手柄请先用 DS4Windows 等工具转为 XInput 再测试。\n推动摇杆、按下按键时对应按钮高亮、数值变化; 振动约 0.8 秒后自动停止。";
            note.Location = new Point(12, 384);
            note.Width = 600;
            note.ForeColor = Color.DimGray;
            this.Controls.Add(note);
        }

        private void AddButton(ushort mask, string text, int x, int y)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Width = 68;
            b.Height = 34;
            this.Controls.Add(b);
            buttons[mask] = b;
        }

        private ProgressBar MakeBar(int x, int y, int w)
        {
            ProgressBar p = new ProgressBar();
            p.Location = new Point(x, y);
            p.Width = w; p.Height = 16; p.Minimum = 0; p.Maximum = 100;
            this.Controls.Add(p);
            return p;
        }

        private Label MakeVal(int x, int y)
        {
            Label l = new Label();
            l.Location = new Point(x, y);
            l.Width = 70;
            this.Controls.Add(l);
            return l;
        }

        private static double DeadZone(double v)
        {
            return Math.Abs(v) < 0.12 ? 0 : v;
        }

        private void Poll()
        {
            XInput.State st;
            bool ok = XInput.GetState(slot, out st);

            // 当前槽掉线: 回扫其余槽位。蓝牙/USB 重连后 XInput 槽号可能漂移, 自动迁回在线设备
            if (!ok)
            {
                for (uint i = 0; i < 4; i++)
                {
                    if (i == slot) continue;
                    XInput.State t;
                    if (XInput.GetState(i, out t))
                    {
                        slot = i;
                        st = t;
                        ok = true;
                        missCount = 0;
                        if (cboSlot.SelectedIndex != (int)i) cboSlot.SelectedIndex = (int)i;
                        break;
                    }
                }
            }

            if (ok)
            {
                missCount = 0;
            }
            else
            {
                // 掉线迟滞: 阈值内的瞬断保持上一帧, 不读脏状态、不判离线
                missCount++;
                if (missCount < MissThreshold) return;
                ClearPrevState();
            }

            // 连接状态: 上下线或槽号迁移时刷新(回扫自动换槽后序号要同步)
            if (ok != prevConn || slot != prevSlot)
            {
                prevConn = ok;
                prevSlot = slot;
                lblConn.Text = ok
                    ? "手柄 " + (slot + 1) + " 已连接" + (XInput.LoadedDll.Length > 0 ? "  ·  " + XInput.LoadedDll : "")
                    : "未检测到 XInput 手柄(序号 " + (slot + 1) + ")";
                lblConn.ForeColor = ok ? Color.DarkGreen : Color.DarkRed;
            }
            if (!ok) return;

            // 按键: 仅状态翻转的按钮改背景色
            ushort btns = st.Gamepad.wButtons;
            foreach (KeyValuePair<ushort, Button> kv in buttons)
            {
                bool down = (btns & kv.Key) != 0;
                bool was = (prevButtons & kv.Key) != 0;
                if (down != was) kv.Value.BackColor = down ? Color.LimeGreen : SystemColors.Control;
            }
            prevButtons = btns;

            // 扳机: 字节值变化才更新进度条与文字
            if (st.Gamepad.bLeftTrigger != prevLT)
            {
                prevLT = st.Gamepad.bLeftTrigger;
                double lt = prevLT / 255.0;
                barLT.Value = (int)(lt * 100);
                valLT.Text = (lt * 100).ToString("0") + "%";
            }
            if (st.Gamepad.bRightTrigger != prevRT)
            {
                prevRT = st.Gamepad.bRightTrigger;
                double rt = prevRT / 255.0;
                barRT.Value = (int)(rt * 100);
                valRT.Text = (rt * 100).ToString("0") + "%";
            }

            // 摇杆: 原始 short 变化才刷新数值
            if (st.Gamepad.sThumbLX != prevLX || st.Gamepad.sThumbLY != prevLY)
            {
                prevLX = st.Gamepad.sThumbLX; prevLY = st.Gamepad.sThumbLY;
                valLX.Text = DeadZone(prevLX / 32768.0).ToString("0.00");
                valLY.Text = DeadZone(prevLY / 32768.0).ToString("0.00");
            }
            if (st.Gamepad.sThumbRX != prevRX || st.Gamepad.sThumbRY != prevRY)
            {
                prevRX = st.Gamepad.sThumbRX; prevRY = st.Gamepad.sThumbRY;
                valRX.Text = DeadZone(prevRX / 32768.0).ToString("0.00");
                valRY.Text = DeadZone(prevRY / 32768.0).ToString("0.00");
            }
        }

        // 离线时清空上一轮缓存与界面反馈, 避免回连瞬间按键高亮/数值残留
        private void ClearPrevState()
        {
            prevButtons = 0; prevLT = 0; prevRT = 0;
            prevLX = 0; prevLY = 0; prevRX = 0; prevRY = 0;
            foreach (KeyValuePair<ushort, Button> kv in buttons) kv.Value.BackColor = SystemColors.Control;
            barLT.Value = 0; barRT.Value = 0;
            valLT.Text = "0%"; valRT.Text = "0%";
            valLX.Text = "0.00"; valLY.Text = "0.00"; valRX.Text = "0.00"; valRY.Text = "0.00";
        }

        private void Vibrate(ushort left, ushort right)
        {
            XInput.SetVibration(slot, left, right);
            Thread t = new Thread(delegate()
            {
                Thread.Sleep(800);
                try { this.Invoke((MethodInvoker)delegate { XInput.SetVibration(slot, 0, 0); }); } catch { }
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // GitHub API 走 HTTPS/TLS1.2
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // --apply-update: 替换模式。由刚下载完新版的实例拉起, 在启动器进程内等待旧版退出、
            // 覆盖 exe 并拉起新实例; 不生成、不调用外部批处理脚本, 完成后本实例退出, 不进主界面。
            if (args != null && Array.IndexOf(args, "--apply-update") >= 0)
            {
                UpdateApplier.ApplyAndRelaunch();
                return;
            }
            Application.Run(new MainForm());
        }
    }

    // 启动器内部自更新: 覆盖与交接全部在本程序内完成, 不写 cmd/批处理、不弹外部黑窗。
    // 运行中的 exe 被系统自锁, 进程不能覆盖自身; 因此主实例先把自身复制为临时副本载体
    // (ChaomiLauncher.updater.exe), 由这个不持有主 exe 文件锁的副本等待主实例退出后完成覆盖并重启。
    internal static class UpdateApplier
    {
        private const string MainExeName = "ChaomiLauncher.exe";
        private const string UpdaterName = "ChaomiLauncher.updater.exe";
        private const string NewExeName = "ChaomiLauncher.new.exe";

        public static void ApplyAndRelaunch()
        {
            try
            {
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                string dir = Path.GetDirectoryName(exe);
                string mainExe = Path.Combine(dir, MainExeName);
                string updater = Path.Combine(dir, UpdaterName);
                string neu = Path.Combine(dir, NewExeName);
                bool isUpdater = string.Equals(Path.GetFileName(exe), UpdaterName, StringComparison.OrdinalIgnoreCase);

                if (!isUpdater)
                {
                    // 主实例: 无待替换包则直接返回; 否则生成副本载体并拉起它, 随后主实例退出。
                    if (!File.Exists(neu)) return;
                    File.Copy(exe, updater, true);
                    Process.Start(new ProcessStartInfo(updater) { Arguments = "--apply-update", UseShellExecute = true });
                    return;
                }

                // 副本载体: 不锁主 exe。无包则清掉自身副本后返回。
                if (!File.Exists(neu))
                {
                    TryDeleteSelf(updater);
                    return;
                }

                // 重试覆盖主 exe: 主实例退出、文件锁释放后 copy 随即成功; 占用则短暂重试(最多约 15 秒)。
                bool ok = false;
                Exception lastErr = null;
                for (int i = 0; i < 30 && !ok; i++)
                {
                    try
                    {
                        File.Copy(neu, mainExe, true);
                        ok = File.Exists(mainExe) && new FileInfo(mainExe).Length > 10000;
                        if (ok) File.Delete(neu);
                    }
                    catch (Exception ex)
                    {
                        lastErr = ex;
                        Thread.Sleep(500);
                    }
                }
                if (!ok && lastErr != null)
                {
                    File.WriteAllText(Path.Combine(dir, "update-failed.log"),
                        "replace failed: " + lastErr.Message, Encoding.UTF8);
                }

                // 拉起主实例: 成功即新版, 失败回退当前磁盘版本; 随后清理副本载体自身。
                try { Process.Start(new ProcessStartInfo(mainExe) { UseShellExecute = true }); } catch { }
                TryDeleteSelf(updater);
            }
            catch { }
        }

        // 运行中的 exe 通常可被标记删除(进程退出后释放); 失败则留待下次覆盖, 不阻断更新。
        private static void TryDeleteSelf(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }
}
