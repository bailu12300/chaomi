# ChaomiLauncher — 图形启动器

GTA6 Xbox 版 · **mandy（Leonida Continued）移植层**的图形化启动器。单文件 WinForms 程序，依赖 Windows 自带的 .NET Framework 4.x 运行库，**免安装、不需要额外 SDK 或运行时**。

> 本目录只放启动器源码与编译/打包脚本；编译出的 `ChaomiLauncher.exe` 与便携 `mandy\` 运行时通过 GitHub Release 整包分发，不进 Git 仓库。

## 运行形态

- **便携绿色整包**：`ChaomiLauncher.exe` 同目录自带 `mandy\` 运行时（`leonida.exe`、启动脚本、Agility SDK、光追跳过清单等），解压即玩，不需要本机源码树或 Rust 工具链。
- **移植层目录解析**：配置里显式填了移植层绝对路径且该目录存在才覆盖；否则回退到 exe 旁的便携 `mandy\` 目录。
- 移植层已固化为 mandy（Leonida）线，界面不提供移植层类型切换、版本下拉替换或快照回滚。

## 功能

- **游戏目录定位**：游戏目录（含 `game_scarlett_master.exe`）可浏览选择；记忆目录失效时，启动器按包内特征文件（`game_scarlett_master.exe` + `gameos.xvd` / `MicrosoftGame.Config`）在各固定盘与用户下载目录限定深度扫描定位；找不到再手动浏览。存档目录、预热缓存留空即走默认（缓存优先落游戏所在盘，避免占系统盘），可手动改到其他盘。
- **分辨率四档**：`720`（Series S，1280×720，负载最低）/ `1080`（1k 原生，Series S 输出 1920×1080）/ `1440`（2k 原生，Series X 输出 2560×1440）/ `2160`（4k 原生，Series X 输出 3840×2160）。720/1080 配对 Series S，1440/2160 配对 Series X。
- **纹理显存占比**：`60%`（8GB 卡默认，最稳）/ `70%`（稳妥，留显存给插帧）/ `80%`（纹理更饱满）三档；非法值回退 60%。
- **光线追踪三态**：`off` 关闭 / `software` 软件 BVH 结构构建（`-RayTracing`）/ `hwrt` DXR1.1 硬件光追 trial（`-HardwareRT`）。光追与帧生成互斥，开启光追时运行时会关闭帧生成。
- **帧率上限**：写入 `LEONIDA_FPS_CAP`；界面 `1000` 档映射为 `0`（不限速），其余档位直接下发。
- **着色器/管线预编译（带缓存检测）**：预编译由启动器编排，拆成两段独立阶段——先翻译着色器（`shaders`），再编译管线（`warm`）；两段可一键全跑，也可分别点「仅编译着色器」「仅编译管线」单独触发/观察。打开即按层指纹判定缓存，命中已有缓存跳过，层变更则后台清旧缓存重编。开始游戏前若缓存未就绪，可选「先在后台预编译、完成后自动进入」；预编译期间开始按钮置灰、状态行显示进度。管线默认全量编译（覆盖不只已用到的历史管线），可在画质页切到 `--used` 仅编已用到的快速档。状态行与日志显示实际缓存目录路径。
- **运行准入（不满足直接拒绝启动）**：仅支持**台式机显卡**（笔记本/移动版 GPU 一律拒绝）；**显存 8GB 及以上**；**物理内存 32GB 及以上**。不满足时弹窗说明原因并退出启动，不拉起游戏。硬件检测区实时显示准入结论（达标绿色 / 不达标红色）。
- **系统与硬件检测**：自动读取操作系统版本/Build/位数、CPU 型号与核心线程数、物理内存总量与当前可用内存，连同显卡、HAGS 状态显示在硬件检测区；可用内存偏低时提示关闭后台程序。
- **手柄功能测试（XInput）**：枚举 4 个 XInput 手柄序号，实时反馈摇杆、左右扳机、A/B/X/Y、方向键、LB/RB、摇杆按压高亮，提供左/右/双马达振动测试与停止。10ms 轮询，仅在状态变化时刷新；运行库优先 `xinput1_4.dll`，缺失回退 `1_3` / `9_1_0`。PS 手柄需先用 DS4Windows 等工具转为 XInput。
- **配置记忆**：上次选择写入 exe 同目录 `config.ini`，下次打开自动回填。
- **版本号常驻显示**：硬件检测区右侧直接显示当前启动器版本号（日期规范 `vYY.MMDD.xxx`）；「检查更新」才联网比对最新版。
- **检查更新与自动下载替换**：直连 GitHub 公开 Release API（不依赖自建服务器）；发现新版下载到同目录 `ChaomiLauncher.new.exe`，随后由启动器自身在程序内完成覆盖与重启（临时副本载体，不写外部批处理脚本、不弹黑窗）。只认 `launcher-v` 前缀的 tag；网络不可达或查不到时静默跳过。
- **日志本地回收**：界面下方实时显示子进程输出；日志本地 50MB 回收滚动，启动器自身日志超 50MB 归档。
- **隐私与手动打包**：不自动上传日志、配置或任何本机数据；需要反馈时点「打包日志」导出到桌面 zip，由你自行决定是否提交。
- **非商业声明**：开源学习用途，仅供个人研究测试，禁止商业盈利、二次售卖或用于付费服务。

### 超分 / 帧生成运行时

便携包**不内置、不打包、也不首跑下载** DLSS / FSR 运行时 DLL：

- **帧生成**：移植层目录携带 Streamline → DLSS 帧生成（`-FrameGen <倍数>`）；否则携带 AMD FSR3 DLL → FSR3 插帧（`-FsrFrameGen`）；都没有 → `-NoFrameGen` 降级关闭。
- **超分**：本机有 DLSS 运行时文件才传 `-Dlss <预设>`；无运行时则忽略超分档，按原生 `-Resolution` 渲染。需超分请自行配齐运行时文件。

## 界面项 → 启动脚本参数 / 环境变量映射

启动器通过外层 `scripts\play-d3d12.ps1` 拉起移植层，界面配置按下表映射：

| 界面项 | 脚本参数 / 环境变量 |
| --- | --- |
| 游戏目录 | `-Game "<游戏目录>"`；环境变量 `LEONIDA_GAME_DIR` |
| 存档目录 | `-Data "<目录>"`；环境变量 `LEONIDA_DATA_DIR`（其下派生 `data`） |
| 预热缓存 | `-Cache "<目录>"`；环境变量 `LEONIDA_CACHE_DIR` |
| 主机档位 | 720/1080 → `-SeriesS`；1440/2160 → `-SeriesX` |
| 输出分辨率 | 无 DLSS 时 `-Resolution 720\|1080\|1440\|2160` |
| DLSS 超分 | 有运行时才传 `-Dlss <预设>`；否则不传 |
| 帧生成开关 | 有 Streamline → `-FrameGen <2\|3>`；有 FSR3 DLL → `-FsrFrameGen`；都无 → `-NoFrameGen` |
| 光线追踪 | `software` → `-RayTracing`；`hwrt` → `-HardwareRT`；`off` 不传 |
| 预热 | `-NoPrecompile`（预热由启动器编排，脚本不再内部预编译） |
| 日志 | `-Log`（runtime stderr 落 `%LOCALAPPDATA%\Leonida\logs\play-*.log`） |

写入 F1 持久化菜单文件（`leonida-settings`）的变量：

| 环境变量 | 含义 |
| --- | --- |
| `LEONIDA_PANEL` | 启动即显示 F3 统计面板 |
| `LEONIDA_FPS_LINE` | 顶部 FPS 行 |
| `LEONIDA_FPS_CAP` | 渲染帧上限；`0` 不限速，`n` 锁 n fps |
| `LEONIDA_DYNAMIC_WAIT` | 高 draws 场景槽位等待不持提交锁 |
| `LEONIDA_TEXTURE_ROOM_PERCENT` | 纹理占显存预算封顶（60/70/80，移植层 clamp 50–97） |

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
