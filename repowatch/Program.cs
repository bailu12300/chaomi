// =====================================================================
//  RepoWatch - 仓库更新监控小工具(零依赖, 仅 .NET Framework 内置程序集)
//  直连 GitHub 公开 API, 拉取内置清单仓库的最新 Release 与近期提交,
//  在界面上展示各仓库更新情况。不下载、不发布, 只做读取展示。
// =====================================================================
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace RepoWatch
{
    public class WatchRepo
    {
        public string Label;
        public string Repo;
        public string Badge;
        public string Note;
        public WatchRepo(string label, string repo, string badge, string note)
        {
            Label = label; Repo = repo; Badge = badge; Note = note;
        }
    }

    public class Asset
    {
        public string Name;
        public string Url;
    }

    // PortWatch 社区测评报告摘要(来自 community.json)。
    public class Report
    {
        public bool Has;
        public string Score;
        public string Reached;
        public string Fps;
        public string FpsRange;
        public string Fidelity;
        public string Vram;
        public string Ram;
        public string Works;
        public string Crash;
        public string Testers;
        public string Reports;
        public string WithEvidence;
        public string NvFps;
        public string AmdFps;
    }

    public class RepoData
    {
        public bool NotFound;
        public bool Unreachable;
        public string Error;
        public string Stars;
        public string Pushed;
        public bool Archived;
        public string Description;
        public bool HasRelease;
        public string RelTag;
        public string RelTime;
        public string RelName;
        public string RelBody;
        public List<Asset> Assets = new List<Asset>();
        public List<string> Commits = new List<string>();
        public Report Report = new Report();
    }

    public class MainForm : Form
    {
        private readonly List<WatchRepo> repos = new List<WatchRepo>();
        private Panel scroll;
        private Label lblStatus;
        private Button btnRefresh;
        private readonly Dictionary<string, Panel> panelByRepo = new Dictionary<string, Panel>();
        // 可选鉴权: 同目录 token.txt 首行, 或环境变量 GH_TOKEN/GITHUB_TOKEN; 留空则走匿名(60 次/小时)。
        private static readonly string ApiToken = LoadToken();

        private static string LoadToken()
        {
            try
            {
                string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "token.txt");
                if (File.Exists(file))
                {
                    string line = File.ReadAllText(file, Encoding.UTF8).Trim();
                    if (line.Length > 0) return line;
                }
            }
            catch { }
            string env = Environment.GetEnvironmentVariable("GH_TOKEN");
            if (string.IsNullOrEmpty(env)) env = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
            return env == null ? "" : env.Trim();
        }

        public MainForm()
        {
            Text = "RepoWatch · 仓库更新监控";
            Width = 880;
            Height = 1000;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei", 9F);

            // 监控清单: 本人仓库 + PortWatch The race 评分榜前三支持 NVIDIA 的公开可达移植层。
            // 数据源 community.json, 按 lab.score 降序, byVendor 含 NVIDIA; 排名与网站 #top 页一致。
            repos.Add(new WatchRepo("我的仓库", "bailu12300/chaomi", "本人仓库", "启动器自留仓库"));
            repos.Add(new WatchRepo("Eikkapine AMD Build", "eikkapine/victory-amd", "榜 #1 · 65.9 · NVIDIA", "社区测评榜第一"));
            repos.Add(new WatchRepo("foxhound", "readmet3xt-lab/foxhound", "榜 #2 · 60.5 · NVIDIA", "社区测评榜第二"));
            repos.Add(new WatchRepo("VIctory-NVIDIA", "trustno1-coder/VIctory-NVIDIA", "榜 #3 · 58.8 · NVIDIA · 上游", "当前本机移植层上游"));

            BuildUi();
            Load += delegate { RefreshAll(); };
        }

        private void BuildUi()
        {
            var top = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(12, 10, 12, 6) };
            btnRefresh = new Button { Text = "刷新", Width = 84, Height = 28, Left = 12, Top = 8 };
            btnRefresh.Click += delegate { RefreshAll(); };
            lblStatus = new Label { Left = 110, Top = 14, AutoSize = true, ForeColor = Color.DimGray };
            top.Controls.Add(btnRefresh);
            top.Controls.Add(lblStatus);
            Controls.Add(top);

            scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12, 6, 12, 12) };
            Controls.Add(scroll);
        }

        private void RefreshAll()
        {
            lblStatus.Text = "正在拉取仓库信息…";
            btnRefresh.Enabled = false;
            Thread t = new Thread(delegate()
            {
                Dictionary<string, Report> reports;
                try { reports = LoadReports(); }
                catch { reports = new Dictionary<string, Report>(StringComparer.OrdinalIgnoreCase); }
                foreach (var r in repos)
                {
                    RepoData data;
                    try { data = FetchRepo(r.Repo); }
                    catch (Exception ex) { data = new RepoData { Unreachable = true, Error = ex.Message }; }
                    Report rep;
                    if (reports.TryGetValue(r.Repo, out rep)) data.Report = rep;
                    WatchRepo captured = r;
                    this.Invoke((MethodInvoker)delegate { RenderRepo(captured, data); });
                }
                this.Invoke((MethodInvoker)delegate
                {
                    lblStatus.Text = "更新于 " + DateTime.Now.ToString("HH:mm:ss");
                    btnRefresh.Enabled = true;
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        // ------------------------- 数据拉取与解析 -------------------------

        private static RepoData FetchRepo(string repo)
        {
            var d = new RepoData();
            bool repo404, rel404, cm404;
            string repoJson = GetJson("https://api.github.com/repos/" + repo, out repo404);
            if (repo404) { d.NotFound = true; return d; }
            if (repoJson == null) { d.Unreachable = true; return d; }

            d.Stars = MatchGroup(repoJson, "\"stargazers_count\"\\s*:\\s*(\\d+)");
            d.Pushed = MatchGroup(repoJson, "\"pushed_at\"\\s*:\\s*\"([^\"]+)\"");
            d.Archived = Regex.IsMatch(repoJson, "\"archived\"\\s*:\\s*true");
            d.Description = Unescape(MatchGroup(repoJson, "\"description\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""));

            string relJson = GetJson("https://api.github.com/repos/" + repo + "/releases/latest", out rel404);
            if (relJson != null && !rel404)
            {
                d.HasRelease = true;
                d.RelTag = MatchGroup(relJson, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                d.RelTime = MatchGroup(relJson, "\"published_at\"\\s*:\\s*\"([^\"]+)\"");
                d.RelName = Unescape(MatchGroup(relJson, "\"name\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""));
                d.RelBody = Unescape(MatchGroup(relJson, "\"body\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""));
                if (d.RelBody != null && d.RelBody.Length > 240) d.RelBody = d.RelBody.Substring(0, 240) + " …";
                foreach (Match m in Regex.Matches(relJson, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
                {
                    string url = m.Groups[1].Value;
                    string file = Uri.UnescapeDataString(url.Substring(url.LastIndexOf('/') + 1));
                    d.Assets.Add(new Asset { Name = file, Url = url });
                }
            }

            string cmJson = GetJson("https://api.github.com/repos/" + repo + "/commits?per_page=5", out cm404);
            if (cmJson != null && !cm404)
            {
                int n = 0;
                foreach (Match m in Regex.Matches(cmJson, "\"message\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
                {
                    if (n >= 5) break;
                    string msg = Unescape(m.Groups[1].Value);
                    int nl = msg.IndexOf('\n');
                    if (nl >= 0) msg = msg.Substring(0, nl);
                    d.Commits.Add(msg.Trim());
                    n++;
                }
            }
            return d;
        }

        // 拉取 PortWatch 社区测评榜(community.json), 按仓库索引报告摘要。
        private static Dictionary<string, Report> LoadReports()
        {
            var map = new Dictionary<string, Report>(StringComparer.OrdinalIgnoreCase);
            bool nf;
            string json = GetJson("https://portwatch-vi.xyz/data/community.json", out nf);
            if (string.IsNullOrEmpty(json)) return map;
            var anchors = Regex.Matches(json, "\"repo\"\\s*:\\s*\"([^\"]+)\"");
            foreach (Match m in anchors)
            {
                string repo = m.Groups[1].Value;
                if (string.IsNullOrEmpty(repo) || map.ContainsKey(repo)) continue;
                int end = json.Length;
                foreach (Match m2 in anchors) { if (m2.Index > m.Index) { end = m2.Index; break; } }
                string win = json.Substring(m.Index, end - m.Index);
                map[repo] = ParseReport(win);
            }
            return map;
        }

        private static Report ParseReport(string win)
        {
            var r = new Report { Has = true };
            r.Score = MatchGroup(win, "\"lab\"\\s*:\\s*\\{[^}]*?\"score\"\\s*:\\s*([\\d.]+)");
            r.Reached = MatchGroup(win, "\"reached\"\\s*:\\s*\"([^\"]+)\"");
            r.Fps = MatchGroup(win, "\"gta\"\\s*:\\s*\\{[^}]*?\"fps\"\\s*:\\s*([\\d.]+)");
            r.Fidelity = MatchGroup(win, "\"gta\"\\s*:\\s*\\{[^}]*?\"render\"\\s*:\\s*([\\d.]+)");
            r.Vram = MatchGroup(win, "\"gta\"\\s*:\\s*\\{[^}]*?\"vramGb\"\\s*:\\s*([\\d.]+)");
            r.Ram = MatchGroup(win, "\"gta\"\\s*:\\s*\\{[^}]*?\"ramGb\"\\s*:\\s*([\\d.]+)");
            r.Testers = MatchGroup(win, "\"testers\"\\s*:\\s*(\\d+)");
            r.Reports = MatchGroup(win, "\"reports\"\\s*:\\s*(\\d+)");
            r.WithEvidence = MatchGroup(win, "\"withEvidence\"\\s*:\\s*(\\d+)");
            r.Works = MatchGroup(win, "\"worksShare\"\\s*:\\s*([\\d.]+)");
            r.Crash = MatchGroup(win, "\"crashesPerHour\"\\s*:\\s*([\\d.]+)");
            var fr = Regex.Match(win, "\"fpsRange\"\\s*:\\s*\\[\\s*([\\d.]+)\\s*,\\s*([\\d.]+)\\s*\\]");
            if (fr.Success) r.FpsRange = fr.Groups[1].Value + "–" + fr.Groups[2].Value;
            r.NvFps = MatchGroup(win, "\"NVIDIA\"\\s*:\\s*\\{[^}]*?\"fps\"\\s*:\\s*([\\d.]+)");
            r.AmdFps = MatchGroup(win, "\"AMD\"\\s*:\\s*\\{[^}]*?\"fps\"\\s*:\\s*([\\d.]+)");
            return r;
        }

        // 504 / 网关超时 / 网络抖动时重试一次; 404 不重试。
        private static string GetJson(string url, out bool notFound)
        {
            notFound = false;
            string body = TryGet(url, out notFound);
            if (body == null && !notFound)
            {
                Thread.Sleep(800);
                bool nf2;
                body = TryGet(url, out nf2);
                if (nf2) notFound = true;
            }
            return body;
        }

        private static string TryGet(string url, out bool notFound)
        {
            notFound = false;
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "RepoWatch";
                if (!string.IsNullOrEmpty(ApiToken)) req.Headers.Add("Authorization", "token " + ApiToken);
                req.Timeout = 12000;
                req.AllowAutoRedirect = true;
                var resp = (HttpWebResponse)req.GetResponse();
                var sr = new System.IO.StreamReader(resp.GetResponseStream(), Encoding.UTF8);
                string body = sr.ReadToEnd();
                sr.Close();
                resp.Close();
                return body;
            }
            catch (WebException we)
            {
                var hr = we.Response as HttpWebResponse;
                if (hr != null && (int)hr.StatusCode == 404) notFound = true;
                return null;
            }
            catch
            {
                return null;
            }
        }

        private static string MatchGroup(string text, string pattern)
        {
            if (string.IsNullOrEmpty(text)) return "";
            Match m = Regex.Match(text, pattern);
            return m.Success ? m.Groups[1].Value : "";
        }

        private static string Unescape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\r", "").Replace("\\n", " ").Replace("\\t", " ").Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        // ------------------------- 界面渲染 -------------------------

        private void RenderRepo(WatchRepo repo, RepoData d)
        {
            Panel card;
            if (!panelByRepo.TryGetValue(repo.Repo, out card))
            {
                card = new Panel { BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(14, 12, 14, 12), Margin = new Padding(0, 0, 0, 14) };
                scroll.Controls.Add(card);
                panelByRepo[repo.Repo] = card;
            }
            card.Controls.Clear();
            // 纵向堆叠: 排在已有卡片底部之下, 避免全部叠在 (0,0) 互相盖住。
            int top = 12;
            foreach (Control c in scroll.Controls) { if (c != card) top = Math.Max(top, c.Bottom + 14); }
            card.Top = top;
            card.Left = 0;
            int cardW = Math.Max(320, scroll.ClientSize.Width - 28);
            card.Width = cardW;
            int innerW = cardW - 28;
            int y = 12;

            // 标题行: 名称(粗体) + 徽章(蓝色, 同一行右跟)
            var title = new Label { Left = 14, Top = y, AutoSize = true, Font = new Font("Microsoft YaHei", 11F, FontStyle.Bold), Text = repo.Label };
            card.Controls.Add(title);
            title.Left = 14;
            var badge = new Label { Left = 14 + title.PreferredWidth + 10, Top = y + 3, AutoSize = true, ForeColor = Color.SteelBlue, Text = "[" + repo.Badge + "]" };
            card.Controls.Add(badge);
            y += 26;

            // 本人仓库不展示任何个人地址; 第三方公开项目保留可点击主页链接。
            bool hideAddress = repo.Repo.Equals("bailu12300/chaomi", StringComparison.OrdinalIgnoreCase);
            if (!hideAddress)
            {
                string repoUrl = "https://github.com/" + repo.Repo;
                AddLink(card, repoUrl, 14, ref y, innerW, repoUrl, Color.RoyalBlue, false);
            }
            if (!string.IsNullOrEmpty(repo.Note)) AddLine(card, repo.Note, 14, ref y, innerW, Color.Gray, 9F, false);
            y += 6;

            if (d.NotFound)
            {
                AddLine(card, "仓库已下架 / 404, 无法监控更新。", 14, ref y, innerW, Color.Firebrick, 9F, false);
                FinishCard(card, y);
                return;
            }
            if (d.Unreachable)
            {
                string msg = string.IsNullOrEmpty(d.Error) ? "网络不可达, 本次未能拉取(可点刷新重试)。" : "拉取失败: " + d.Error;
                AddLine(card, msg, 14, ref y, innerW, Color.Firebrick, 9F, false);
                FinishCard(card, y);
                return;
            }

            // 元信息行
            string meta = "★ " + d.Stars + "     最近推送: " + ShortTime(d.Pushed) + (d.Archived ? "     [已归档]" : "");
            AddLine(card, meta, 14, ref y, innerW, Color.Black, 9F, false);
            y += 4;

            if (!string.IsNullOrEmpty(d.Description))
            {
                AddLine(card, d.Description, 14, ref y, innerW, Color.DimGray, 9F, false);
                y += 4;
            }

            if (d.Report.Has)
            {
                var rp = d.Report;
                AddLine(card, "测评报告" + (string.IsNullOrEmpty(rp.Reached) ? "" : "  ·  " + Capitalize(rp.Reached)), 14, ref y, innerW, Color.Teal, 9F, true);

                var l1 = new List<string>();
                if (!string.IsNullOrEmpty(rp.Score)) l1.Add("评分 " + rp.Score + " 分");
                if (!string.IsNullOrEmpty(rp.Fps)) l1.Add(rp.Fps + " fps" + (string.IsNullOrEmpty(rp.FpsRange) ? "" : " (" + rp.FpsRange + ")"));
                if (l1.Count > 0) AddLine(card, string.Join("    ", l1.ToArray()), 28, ref y, innerW - 14, Color.Black, 9F, false);

                var l2 = new List<string>();
                if (!string.IsNullOrEmpty(rp.Fidelity)) l2.Add("画面保真 " + Pct(rp.Fidelity));
                if (!string.IsNullOrEmpty(rp.Vram)) l2.Add("显存 " + rp.Vram + " GB");
                if (!string.IsNullOrEmpty(rp.Ram)) l2.Add("内存 " + rp.Ram + " GB");
                if (l2.Count > 0) AddLine(card, string.Join("    ", l2.ToArray()), 28, ref y, innerW - 14, Color.DimGray, 9F, false);

                var l3 = new List<string>();
                if (!string.IsNullOrEmpty(rp.Works)) l3.Add("可用率 " + Pct(rp.Works));
                if (!string.IsNullOrEmpty(rp.Crash)) l3.Add("崩溃 " + rp.Crash + " 次/时");
                if (!string.IsNullOrEmpty(rp.Reports)) l3.Add(rp.Reports + " 份报告" + (string.IsNullOrEmpty(rp.WithEvidence) ? "" : " · " + rp.WithEvidence + " 有证据"));
                if (l3.Count > 0) AddLine(card, string.Join("    ", l3.ToArray()), 28, ref y, innerW - 14, Color.DimGray, 9F, false);

                var l4 = new List<string>();
                if (!string.IsNullOrEmpty(rp.NvFps)) l4.Add("NVIDIA " + rp.NvFps + " fps");
                if (!string.IsNullOrEmpty(rp.AmdFps)) l4.Add("AMD " + rp.AmdFps + " fps");
                if (l4.Count > 0) AddLine(card, string.Join("    ", l4.ToArray()), 28, ref y, innerW - 14, Color.SteelBlue, 9F, false);
                y += 4;
            }

            y += 6;
            // Release 块
            if (d.HasRelease)
            {
                string relUrl = "https://github.com/" + repo.Repo + "/releases/latest";
                AddLine(card, "最新 Release:  " + d.RelTag + "    (" + ShortTime(d.RelTime) + ")", 14, ref y, innerW, Color.DarkBlue, 9F, true);
                if (!hideAddress) AddLink(card, relUrl, 28, ref y, innerW - 14, relUrl, Color.DarkBlue, false);
                if (!string.IsNullOrEmpty(d.RelName)) AddLine(card, d.RelName, 28, ref y, innerW - 14, Color.Black, 9F, false);
                if (!string.IsNullOrEmpty(d.RelBody)) AddLine(card, d.RelBody, 28, ref y, innerW - 14, Color.DimGray, 9F, false);
                foreach (var a in d.Assets)
                {
                    if (hideAddress)
                    {
                        AddLine(card, "· 资产: " + a.Name, 28, ref y, innerW - 14, Color.DarkGreen, 9F, false);
                    }
                    else
                    {
                        AddLink(card, "· 下载: " + a.Name, 28, ref y, innerW - 14, a.Url, Color.DarkGreen, false);
                    }
                }
                y += 4;
            }
            else
            {
                AddLine(card, "暂无正式 Release。", 14, ref y, innerW, Color.DimGray, 9F, false);
                y += 4;
            }

            // 近期提交块
            if (d.Commits.Count > 0)
            {
                AddLine(card, "近期提交:", 14, ref y, innerW, Color.Black, 9F, true);
                foreach (var c in d.Commits)
                {
                    AddLine(card, "· " + c, 28, ref y, innerW - 14, Color.Gray, 9F, false);
                }
            }

            FinishCard(card, y);
        }

        private static void AddLine(Panel card, string text, int x, ref int y, int width, Color color, float size, bool bold)
        {
            if (width < 40) width = 40;
            var f = new Font("Microsoft YaHei", size, bold ? FontStyle.Bold : FontStyle.Regular);
            var lbl = new Label
            {
                Left = x,
                Top = y,
                Width = width,
                AutoSize = false,
                ForeColor = color,
                Font = f,
                Text = text
            };
            Size sz = TextRenderer.MeasureText(text, f, new Size(width, int.MaxValue), TextFormatFlags.WordBreak);
            lbl.Height = Math.Max(19, sz.Height + 2);
            card.Controls.Add(lbl);
            y += lbl.Height + 3;
        }

        private static void AddLink(Panel card, string text, int x, ref int y, int width, string url, Color color, bool bold)
        {
            if (width < 40) width = 40;
            var f = new Font("Microsoft YaHei", 9F, bold ? FontStyle.Bold : FontStyle.Regular);
            var ll = new LinkLabel
            {
                Left = x,
                Top = y,
                Width = width,
                AutoSize = false,
                ForeColor = color,
                Font = f,
                Text = text,
                LinkBehavior = LinkBehavior.AlwaysUnderline
            };
            ll.Links.Add(0, text.Length, url);
            ll.LinkClicked += delegate(object s, LinkLabelLinkClickedEventArgs e) { OpenUrl((string)e.Link.LinkData); };
            Size sz = TextRenderer.MeasureText(text, f, new Size(width, int.MaxValue), TextFormatFlags.WordBreak);
            ll.Height = Math.Max(19, sz.Height + 2);
            card.Controls.Add(ll);
            y += ll.Height + 3;
        }

        private static void OpenUrl(string url)
        {
            try { System.Diagnostics.Process.Start(url); } catch { }
        }

        private static void FinishCard(Panel card, int y)
        {
            card.Height = y + 10;
        }

        private static string ShortTime(string iso)
        {
            if (string.IsNullOrEmpty(iso)) return "—";
            if (iso.Length >= 16) return iso.Substring(0, 10) + " " + iso.Substring(11, 5);
            return iso;
        }

        private static string Pct(string ratio)
        {
            double v;
            if (double.TryParse(ratio, out v)) return (v * 100).ToString("0") + "%";
            return ratio;
        }

        private static string Capitalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return char.ToUpper(s[0]) + s.Substring(1);
        }

        [STAThread]
        public static void Main()
        {
            // GitHub API 仅接受 TLS 1.2+, 老 .NET Framework 默认协议表不含它, 需显式开启。
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
