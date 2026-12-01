# RepoWatch — 仓库更新监控小工具

零依赖的单文件 WinForms 小程序：直连 GitHub 公开 API，监控本人仓库与 PortWatch **The race（#top）评分榜前三支持 NVIDIA 的公开可达移植层**，在界面上展示各仓库的最新 Release、近期提交与社区测评报告摘要。只做读取展示，不下载、不发布。

> 本目录只放源码与编译脚本；编译出的 `RepoWatch.exe` 通过 GitHub Release 分发，不进 Git 仓库。

## 监控清单

| 仓库 | 榜单名次 | 说明 |
| --- | --- | --- |
| `bailu12300/chaomi` | 本人仓库 | 启动器自留仓库 |
| `eikkapine/victory-amd` | 榜 #1 · 65.9 · NVIDIA | 社区测评榜第一 |
| `readmet3xt-lab/foxhound` | 榜 #2 · 60.5 · NVIDIA | 社区测评榜第二 |
| `trustno1-coder/VIctory-NVIDIA` | 榜 #3 · 58.8 · NVIDIA · 上游 | 当前本机移植层上游 |

榜单以 PortWatch `community.json` 的 `lab.score` 降序为准，筛选 `byVendor` 含 NVIDIA 的条目，与网站 `#top` 页排名一致；纳入前已逐一核验仓库真实存在且为 public，私有 / 下架 / 无仓库条目不纳入。

## 展示内容

- **仓库概况**：星标数、最近推送时间、归档状态、仓库描述。
- **最新 Release**：版本号、发布时间、Release 名称与正文摘要、资产文件名；第三方公开项目附下载直链；无正式 Release 时标注「暂无正式 Release」。
- **近期提交**：最近 5 条提交信息首行。
- **测评报告**（来自 `community.json`，本人仓库无该数据则不显示）：评分、达成阶段（如 Playable）、平均帧率与范围、画面保真、显存 / 内存占用、可用率、每小时崩溃次数、报告份数与有证据份数、NVIDIA / AMD 分厂商帧率。
- **链接展示**：第三方公开项目的仓库主页、Release 发布页、资产下载直链以完整 URL 显示，可点击用默认浏览器打开；**本人仓库卡片不展示任何个人账号或仓库地址**。

## 数据源

- GitHub 公开 API：`/repos/{owner}/{repo}`、`/repos/{owner}/{repo}/releases/latest`、`/repos/{owner}/{repo}/commits?per_page=5`。
- 社区测评摘要：`https://portwatch-vi.xyz/data/community.json`。

## 编译方式

依赖 Windows 自带的 .NET Framework 4.x 运行库与内置 `csc.exe`，不需要 SDK 或第三方包：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# 产物: .\bin\RepoWatch.exe
```

## 手机网页版（PWA）

同一套监控逻辑另提供一个零构建的静态网页，位于仓库 `docs/`：`index.html`（内联样式与脚本）、`manifest.webmanifest`、`icon.svg`，由 GitHub Pages 托管。

- 手机浏览器打开站点后可「添加到主屏幕」，以独立窗口（standalone）竖屏卡片方式启动，无需安装 APK。
- 数据源、展示字段与隐私规则与桌面版一致；网页端走匿名 GitHub 接口（60 次 / 小时），不存储任何 token。

## 可选鉴权 token

匿名调用 GitHub API 限额为 60 次 / 小时。若需要更高额度，可在 exe 同目录放置 `token.txt`（首行写一个 Personal Access Token），或设置环境变量 `GH_TOKEN` / `GITHUB_TOKEN`；留空即走匿名。**程序不内置任何密钥**，`token.txt` 已在 `.gitignore` 中忽略，不会入库。

## 隐私说明

程序只向 GitHub 公开接口与 PortWatch 静态 JSON 发起读取请求，不上传本机路径、配置或任何个人数据。
