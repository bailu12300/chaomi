# ChaomiLauncher — 图形启动器

GTA6 Xbox 版 · VIctory 转译层的图形化启动器。单文件 WinForms 程序，依赖 Windows 自带的 .NET Framework 4.x 运行库，**免安装、不需要额外 SDK 或运行时**。

> 本目录只放启动器源码与编译脚本；编译出的 `ChaomiLauncher.exe` 通过 GitHub Release 分发，不进 Git 仓库。

## 功能

- **目录选择与自动定位**：游戏目录（含 `game_scarlett_master.exe`）、移植层目录（含 `victory.exe`）均可浏览选择；移植层程序自动扫描目录下 `*.exe` 下拉切换。记忆目录失效时，启动器自动按包内特征文件（`game_scarlett_master.exe` + `gameos.xvd` / `MicrosoftGame.Config`）在各固定盘与用户下载目录限定深度扫描定位游戏目录；找不到再由用户手动浏览。数据目录留空默认移植层 `data`；**预热缓存留空优先复用本机已有 GTA6 缓存根 `E:\gta\shaders`，否则取游戏目录同盘的 `gta6-victory-cache`**，避免重复编译与占用系统盘，可手动改到其他盘。
- **显卡识别与 DLSS 资格**：自动读取显卡型号。**仅 RTX 40 / 50 / 60 系及更新的 N 卡开放 DLSS**；其余显卡（AMD、Intel、RTX 20/30 系等）启动器自动把超分置 `off`、插帧后端强制 `fsr`（FSR3），界面同步锁定并给出提示。
- **分辨率选择**：`720`（Series S，1280×720 内部，负载最低，低配首选）/ `1k`（1080p 原生，Series S 输出 1920×1080）/ `2k`（1440p 原生，Series X 输出 2560×1440）/ `4k`（2160p 原生，Series X 输出 3840×2160）。
- **超分档位**：`off` / `performance`(0.5×) / `balanced`(0.58×) / `quality`(0.667×) / `ultraperformance`(0.333×) / `dlaa`。
- **帧生成（插帧）**：可开关；后端 `auto`（DLSS FG 优先，回落 FSR3）/ `dlss` / `fsr`；倍数 **2× / 3×（上限 3×）**。
- **运行准入（不满足直接拒绝启动）**：仅支持**台式机显卡**（笔记本 / 移动版 GPU 一律拒绝）；**显存 8GB 及以上**；**物理内存 32GB 及以上**。不满足时弹窗说明原因并退出启动，不拉起游戏。硬件检测区实时显示准入结论（达标绿色 / 不达标红色）。
- **纹理显存占比**：`60%`（8GB 卡默认，最稳）/ `70%`（稳妥，留显存给插帧）/ `80%`（纹理更饱满）三档。
- **着色器预热（带缓存检测）**：启动前勾选 `--preload`；也可点「预热着色器」单独跑 `victory preload <游戏目录>`，不进入游戏。预热进程显式带上解析后的缓存目录（`VICTORY_CACHE_DIR`），状态行与预热日志都显示实际缓存目录路径。打开启动器即自动检测缓存目录 `shaders\pipelines` 下是否已有 `host-pipelines.bin` 或非空 `warm-done.txt`，硬件检测区实时显示「已就绪 / 未预热 · 目录路径」状态；**命中已有缓存就自动跳过预热**，避免重复编译；换驱动 / 换显卡 / 清缓存后缓存失效才会重新预热。
- **移植层版本（独立入口）**：清单由 Actions 按评测站榜单顺序生成并提交仓库，启动器读静态清单绕开匿名 API 限流。候选只收公开可达且有正式 Release 的仓库，先取榜单前三、不足 3 个向后递归补齐；**带 NVIDIA 标签**的版本可切换：单 exe 直接替换 `victory.exe`；zip 覆盖包先把当前目录打成快照（排除 `cache`/`logs`/`warmed`/`versions`）再解压覆盖（自动剥离套层顶层目录），面板提供「回滚上一版」还原快照；**AMD 主导整包**（AMD 报告数高于 N 报告）在 N 卡机器置灰注明，避免误切不适配构建；榜单凑不齐可切换版本时提示「暂无可切换版本」。现有上游镜像仓的单 exe 走本人仓直链。下载件与快照存到移植层 `versions\`（`victory-<tag>.exe` / `portable-<tag>.zip` / `backup.zip`），exe 与留档 zip **本机只保留最新 3 个**，回滚快照保留。不自动更新版本，纯手动触发。
- **DLSS / FSR 运行时（独立入口）**：点「DLSS/FSR」打开独立面板，逐项检查 Streamline（`nvngx_dlss.dll` 超分、`nvngx_dlssg.dll` 帧生成、`sl.*` 运行时与 Reflex）、fidelityfx（FSR 帧生成）、`D3D12Core.dll` 是否存在且体积有效；缺失时从本仓库 `runtime-*` 远端包一键补齐解压到移植层目录。运行时 DLL **不内置在启动器 exe 内**，按需从远端拉取。
- **非商业声明**：主界面底部标注本项目为开源学习用途，仅供个人研究测试，禁止商业盈利、二次售卖或用于任何付费服务。
- **右上角抖音号（可复制）**：主界面右上角显示抖音号，点按即复制到剪贴板；另保留打开启动器自动弹出的二维码名片窗。
- **系统与硬件检测**：自动读取操作系统版本 / Build / 位数、CPU 型号与核心线程数、物理内存总量与**当前可用内存**，连同显卡、HAGS 状态一并显示在「硬件检测」区；可用内存低于 6GB 时橙色提示关闭后台程序再启动（缓解运行时内存压力、纹理预取受限）。
- **手柄功能测试（XInput）**：点「手柄测试」打开独立面板，枚举 4 个 XInput 手柄序号；实时反馈摇杆 X/Y、左右扳机行程、A/B/X/Y、方向键、LB/RB、Back/Start、左右摇杆按压的按下高亮，并提供左 / 右 / 双马达振动测试与停止。轮询 10ms 一轮并缓存上一轮状态，仅在连接状态、按键位、扳机、摇杆数值发生变化时刷新界面，降低反馈迟滞与无效重绘。XInput 运行库优先加载 `xinput1_4.dll`，缺失再回退 `1_3` / `9_1_0`；当前槽掉线时自动回扫其余槽位，重连换槽后迁回在线设备并同步序号；掉线带约 150ms 迟滞抗蓝牙瞬断误判，离线时清空按键高亮与摇杆/扳机残留。状态栏显示实际加载的运行库与在线槽号。仅识别 XInput 兼容设备（Xbox 手柄、走 XInput 转换器的设备）；PS 手柄需先用 DS4Windows 等工具转为 XInput。
- **配置记忆**：上次选择写入 exe 同目录 `config.ini`，下次打开自动回填。
- **HAGS 检测**：读取注册表判断硬件加速 GPU 计划是否开启；未开启时提示（帧生成要求 HAGS）。
- **版本号常驻显示**：硬件检测区右侧直接显示当前启动器版本号（日期规范 `vYY.MMDD.xxx`，如 `v26.1201`、同日第 2 个构建 `v26.1201.001`），无需点检查更新；「检查更新」才联网比对最新版。
- **检查更新与自动下载替换**：点「检查更新」联网直连 GitHub 公开 Release API（**不依赖自建服务器**）；发现新版后直接下载 Release 资产到同目录 `ChaomiLauncher.new.exe`，退出启动器后由 `update.cmd` 覆盖当前 exe 并自动重启。下载失败回退到浏览器打开 Release 页面手动下载。只认 `launcher-v` 前缀的 tag，避免把仓库里其他旧 Release 误判为启动器更新；网络不可达或查不到发布时静默跳过，不阻塞启动。
- **抖音名片弹窗**：每次打开启动器自动弹出名片窗，二维码以嵌入资源打进 exe；窗内显示昵称与抖音号，「前往抖音主页」按钮用默认浏览器打开主页。右上角抖音号也可直接点按复制。
- **日志本地回收**：界面下方实时显示子进程输出；启动游戏 / 预热前自动回收 `logs` 目录下 `.log` / `.txt`，**总量上限 50MB**，超出按最旧删除；启动器自身日志 `launcher.log` 超 50MB 滚动归档为 `launcher.1.log`。「打开日志目录」直达移植层 `logs` 目录。
- **隐私与手动打包**：**启动器不自动上传日志、配置或任何本机数据**；「检查更新」仅向 GitHub 公开 Release 接口请求版本号，不发送显卡、路径等信息。需要反馈问题时，点「打包日志」把日志与诊断截图导出到桌面 zip，**由你自行决定是否提交**，程序不会自动上传。
- **不使用远端日志容器**：GitHub 仓库 / Release / Packages 均不适合做日志存储（仓库单文件 100MB 上限、Packages 免费额度 500MB 共享、Release 用于版本二进制），因此本方案**不建远端日志容器、不设上报后端**；日志只在本机留存与回收。

## 界面项 → 命令行 / 环境变量映射

| 界面项 | 命令行参数 / 环境变量 |
| --- | --- |
| Series S 档 | `--series-s`（不勾为 Series X） |
| 输出分辨率 | `--res 1440 \| 1080to1440 \| 4k`；选 `720` 时以 `--res 1440` 占位并加 `--set VICTORY_NATIVE_SIZE=1280x720`，显示模式同步 `1280x720` |
| DLSS 超分 | `--dlss off\|dlaa\|quality\|balanced\|performance\|ultraperformance` |
| 帧生成开关 | 开：`--framegen <2\|3>`；关：`--no-framegen-ready` |
| 插帧后端 | `--fg-type auto\|dlss\|fsr` |
| 渲染帧上限 | `--fps 30\|60\|1000` |
| 启动前预热 | `--preload`（检测到已有 `shaders\pipelines` 缓存则不带该参数） |
| 独立预热 | `victory preload "<游戏目录>"`（已有缓存则跳过） |
| 纹理显存占比 | `--set VICTORY_TEXTURE_ROOM_PERCENT=60\|70\|80` |

启动器同时内置一套 8GB 低配准入 + CPU 侧合并开关（见下表），通过 `--set` 传给移植层；插帧开启时 `VICTORY_THIN=1`，关闭时 `0`。

| 环境变量 | 值 | 作用 |
| --- | --- | --- |
| `VICTORY_MEMORY_CARD_MB` | 2048 | arena 拷贝留显存上限（上游默认 4096，8G 卡折中） |
| `VICTORY_CARD_BUFFERS_MB` | 1024 | 缓冲留显存上限（上游 ≤12G 预算默认 512，折中） |
| `VICTORY_LEVELS_ON_DEMAND` | 0 | 关卡资源按需 |
| `VICTORY_CARD_ROOM_FOR_TARGETS_MB` | 2560 | 渲染目标留量（上游 8G 卡默认 2560） |
| `VICTORY_CARD_ROOM_FOR_TARGETS_SETTLE_MS` | 8000 | 留量收敛时间 |
| `VICTORY_JOIN_PARTS` | 8 | 相邻提交合并（上游基线 8） |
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
| `VICTORY_PIPELINE_WORKERS` | 不写死 | 管线编译并发交层按物理内存自动取（≤32G clamp 2~8） |
| `VICTORY_MEMORY_FLOOR_MB` | 2048 | 内存地板 |
| `VICTORY_ALLOCATOR_TRIM` | 1 | 分配器回收 |

> 720p（1280×720）下选 `ultraperformance` 内部 0.33× 低于 DLSS 最小渲染尺寸（层内返回 0×0），启动器会自动降到 `performance`（0.5×）。

运行目录类环境变量（`VICTORY_HOME` / `VICTORY_DATA_DIR` / `VICTORY_CACHE_DIR` / `VICTORY_STREAMLINE_DIR` / `VICTORY_FIDELITYFX_DIR` / `VICTORY_LOG_FILE` / `VICTORY_DISPLAY_MODE` / `VICTORY_DISPLAY_REFRESH`）由启动器按所选目录自动拼装。

## 编译

需要 Windows 自带的 .NET Framework 编译器，无需安装 SDK：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

产物：`.\bin\ChaomiLauncher.exe`。

## 发布

1. 更新 `Program.cs` 里的 `LauncherTag`（与 Release tag 一致，日期规范 `launcher-vYY.MMDD.xxx`，如 `launcher-v26.1201.001`；同日首个构建可省略序号段）。
2. 跑 `build.ps1` 编译启动器。
3. 跑 `package-runtime.ps1` 把 Leonida 运行必需文件（`leonida.exe`、启动脚本、Agility SDK、光追跳过清单）复制到 `bin\mandy\`；不携带 cargo 中间产物、源码与未打包的 DLSS/Streamline SDK。
4. 跑 `make-release-zip.ps1` 生成绿色整包 `bin\ChaomiLauncher-<tag>.zip`（内含 `ChaomiLauncher.exe` + `mandy\` 运行时，解压即玩，无需本机源码树或 Rust 工具链）。
5. 在仓库创建 Release，tag 用 `launcher-vYY.MMDD.xxx`，上传该整包 zip。

## 文件

- `Program.cs` — 启动器全部源码（WinForms 单文件）。
- `build.ps1` — 调用系统 `csc.exe` 编译的脚本；嵌入 `chaomi.ico` 作为 exe 文件图标与窗口图标。
- `package-runtime.ps1` — 从本机 mandy 源码树抽取运行必需文件，组装便携 `bin\mandy\` 目录。
- `make-release-zip.ps1` — 把 exe 与 `mandy\` 打成发布用绿色整包 zip。
- `chaomi.ico` — 多尺寸（16/32/48/256）启动器图标，编译时打入 exe。
- `make-icon.ps1` — 从 `chaomi-src.png` 源大图重新生成 `chaomi.ico`（源大图不入库）。
- `bin/` — 编译产物与打包中间件（已被 `.gitignore` 忽略）。
- `config.ini` — 运行后自动生成的本地配置（不入库）。
