# ChaomiLauncher — 图形启动器

GTA6 Xbox 版 · VIctory 转译层的图形化启动器。单文件 WinForms 程序，依赖 Windows 自带的 .NET Framework 4.x 运行库，**免安装、不需要额外 SDK 或运行时**。

> 本目录只放启动器源码与编译脚本；编译出的 `ChaomiLauncher.exe` 通过 GitHub Release 分发，不进 Git 仓库。

## 功能

- **目录选择**：游戏目录（含 `game_scarlett_master.exe`）、移植层目录（含 `victory.exe`）均可浏览选择；移植层程序自动扫描目录下 `*.exe` 下拉切换（`victory.exe` / `victory-zone.exe`）。数据目录留空默认移植层 `data`；**预热缓存留空默认取游戏目录同盘的 `gta6-victory-cache`**，避免占用系统盘，可手动改到其他盘。
- **显卡识别与 DLSS 资格**：自动读取显卡型号。**仅 RTX 40 / 50 / 60 系及更新的 N 卡开放 DLSS**；其余显卡（AMD、Intel、RTX 20/30 系等）启动器自动把超分置 `off`、插帧后端强制 `fsr`（FSR3），界面同步锁定并给出提示。
- **分辨率选择**：`1440`（2560×1440）/ `1080to1440`（1080p 上采样，8GB 推荐）/ `4k`。
- **超分档位**：`off` / `performance`(0.5×) / `balanced`(0.58×) / `quality`(0.667×) / `ultraperformance`(0.333×) / `dlaa`。
- **帧生成（插帧）**：可开关；后端 `auto`（DLSS FG 优先，回落 FSR3）/ `dlss` / `fsr`；倍数 **2× / 3×（上限 3×）**。
- **纹理显存占比**：`70%`（稳妥，留显存给插帧）/ `80%`（纹理更多）两档。
- **着色器预热**：启动前勾选 `--preload`；也可点「预热着色器(独立)」单独跑 `victory preload <游戏目录>`，不进入游戏。
- **配置记忆**：上次选择写入 exe 同目录 `config.ini`，下次打开自动回填。
- **HAGS 检测**：读取注册表判断硬件加速 GPU 计划是否开启；未开启时提示（帧生成要求 HAGS）。
- **版本检查（手动）**：点「检查更新」才联网，直连 GitHub 公开 Release API，**不依赖自建服务器**；网络不可达或查不到启动器发布时静默跳过，不阻塞启动。只认 `launcher-v` 前缀的 tag，避免把仓库里其他旧 Release 误判为启动器更新。
- **日志本地回收**：界面下方实时显示子进程输出；启动游戏 / 预热前自动回收 `logs` 目录下 `.log` / `.txt`，**总量上限 50MB**，超出按最旧删除；启动器自身日志 `launcher.log` 超 50MB 滚动归档为 `launcher.1.log`。「打开日志目录」直达移植层 `logs` 目录。
- **隐私与手动打包**：**启动器不自动上传日志、配置或任何本机数据**；「检查更新」仅向 GitHub 公开 Release 接口请求版本号，不发送显卡、路径等信息。需要反馈问题时，点「打包日志」把日志与诊断截图导出到桌面 zip，**由你自行决定是否提交**，程序不会自动上传。
- **不使用远端日志容器**：GitHub 仓库 / Release / Packages 均不适合做日志存储（仓库单文件 100MB 上限、Packages 免费额度 500MB 共享、Release 用于版本二进制），因此本方案**不建远端日志容器、不设上报后端**；日志只在本机留存与回收。

## 界面项 → 命令行 / 环境变量映射

| 界面项 | 命令行参数 / 环境变量 |
| --- | --- |
| Series S 档 | `--series-s`（不勾为 Series X） |
| 输出分辨率 | `--res 1440 \| 1080to1440 \| 4k` |
| DLSS 超分 | `--dlss off\|dlaa\|quality\|balanced\|performance\|ultraperformance` |
| 帧生成开关 | 开：`--framegen <2\|3>`；关：`--no-framegen-ready` |
| 插帧后端 | `--fg-type auto\|dlss\|fsr` |
| 渲染帧上限 | `--fps 30\|60\|1000` |
| 启动前预热 | `--preload` |
| 独立预热 | `victory preload "<游戏目录>"` |
| 纹理显存占比 | `--set VICTORY_TEXTURE_ROOM_PERCENT=70\|80` |

启动器同时内置一套 8GB 低配准入 + CPU 侧合并开关（见下表），通过 `--set` 传给移植层；插帧开启时 `VICTORY_THIN=1`，关闭时 `0`。

| 环境变量 | 值 | 作用 |
| --- | --- | --- |
| `VICTORY_MEMORY_CARD_MB` | 1536 | 显存预算卡线 |
| `VICTORY_CARD_BUFFERS_MB` | 1536 | 缓冲预算 |
| `VICTORY_LEVELS_ON_DEMAND` | 0 | 关卡资源按需 |
| `VICTORY_CARD_ROOM_FOR_TARGETS_MB` | 1536 | 目标留量 |
| `VICTORY_CARD_ROOM_FOR_TARGETS_SETTLE_MS` | 8000 | 留量收敛时间 |
| `VICTORY_JOIN_PARTS` | 1 | 零件合并 |
| `VICTORY_TEXTURE_SOFT_MB` | 3000 | 纹理软上限 |
| `VICTORY_COMPILE_MEMORY` | 0 | 编译内存约束 |
| `VICTORY_SLOT_EVICT` | 1 | 槽位回收 |
| `VICTORY_SAMPLED_MARKS` | 1 | 采样标记 |
| `VICTORY_BUDGET_PACK` | 1 | 预算打包 |
| `VICTORY_SAMPLED_EVICT` | 0 | 采样回收 |
| `VICTORY_GPU_DETILE` | 1 | GPU 去块 |
| `VICTORY_INDIRECT_MERGE` | 1 | 间接合并 |
| `VICTORY_EFFICIENCY_MODE` | 1 | 效率模式 |
| `VICTORY_WIDE_MERGE` | 1 | 宽合并 |
| `VICTORY_LAZY_VIEWS` | 1 | 延迟视图 |
| `VICTORY_PIPELINE_WORKERS` | 2 | 管线并发 |
| `VICTORY_MEMORY_FLOOR_MB` | 2048 | 内存地板 |
| `VICTORY_ALLOCATOR_TRIM` | 1 | 分配器回收 |

运行目录类环境变量（`VICTORY_HOME` / `VICTORY_DATA_DIR` / `VICTORY_CACHE_DIR` / `VICTORY_STREAMLINE_DIR` / `VICTORY_FIDELITYFX_DIR` / `VICTORY_LOG_FILE` / `VICTORY_DISPLAY_MODE` / `VICTORY_DISPLAY_REFRESH`）由启动器按所选目录自动拼装。

## 编译

需要 Windows 自带的 .NET Framework 编译器，无需安装 SDK：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

产物：`.\bin\ChaomiLauncher.exe`。

## 发布

1. 更新 `Program.cs` 里的 `LauncherTag`（与 Release tag 一致，格式 `launcher-vX.Y.Z`）。
2. 跑 `build.ps1` 编译。
3. 在仓库创建 Release，tag 用 `launcher-vX.Y.Z`，上传 `bin\ChaomiLauncher.exe`。

## 文件

- `Program.cs` — 启动器全部源码（WinForms 单文件）。
- `build.ps1` — 调用系统 `csc.exe` 编译的脚本。
- `bin/` — 编译产物（已被 `.gitignore` 忽略）。
- `config.ini` — 运行后自动生成的本地配置（不入库）。
