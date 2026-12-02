# ChaomiLauncher-Darner — 图形启动器

GTA6 Xbox 版 · **Darner** 移植层的图形化启动器。单文件 WinForms 程序，依赖 Windows 自带的 .NET Framework 4.x 运行库，**免安装、不需要额外 SDK 或运行时**。

> 本目录只放启动器源码与编译/打包脚本；编译出的 `ChaomiLauncher-Darner.exe` 与便携 `darner\` 运行时通过 GitHub Release 整包分发，不进 Git 仓库。

## 运行形态

- **便携绿色整包**：`ChaomiLauncher-Darner.exe` 同目录自带 `darner\` 运行时（`darner-heap-twin-reflections.exe`、启动脚本、Agility SDK 614 的 `D3D12Core.dll`、LICENSE 等），解压即玩，不需要本机源码树或编译环境。
- **移植层目录解析**：配置里显式填了移植层绝对路径且该目录存在才覆盖；否则回退到 exe 旁的便携 `darner\` 目录。
- 主机档位固定 **Series X**，界面不提供 Series S 模式切换。

## 运行准入（不满足直接拒绝启动）

仅放行 **NVIDIA 台式机显卡**：

- **显存 8GB 及以上**（低于 7600 MiB 拒绝）；
- **物理内存 32GB 及以上**；
- **AMD / Radeon / ATI** 显卡一律拒绝；**笔记本 / 移动版**（Laptop / Mobile / Notebook / MAX-Q 等）一律拒绝。

不满足时弹窗说明原因并倒计时退出，不拉起游戏。硬件检测区实时显示准入结论（达标绿色 / 不达标红色）。

## 功能

- **游戏目录定位**：游戏目录（含 `game_scarlett_master.exe`）可浏览选择；记忆目录失效时，启动器按包内特征文件在各固定盘与用户下载目录限定深度扫描定位；找不到再手动浏览。存档目录、预热缓存留空即走默认（缓存优先落游戏所在盘，避免占系统盘），可手动改到其他盘。
- **输出分辨率（Series X 三档）**：`1080to1440`（场景 1920×1080，标题放大到 1440，显存 7–8GB）/ `1440`（原生 2560×1440，显存 10–12GB）/ `4k`（原生 3840×2160，显存 12GB+）。档位直接对齐 Darner `--res` 枚举，不再自造 720 / 1080 / 2160 档。
- **纹理显存占比**：`60%`（8GB 卡默认，最稳）/ `70%`（稳妥，留显存给插帧）/ `80%`（纹理更饱满）三档；非法值回退 60%。
- **帧率上限**：界面 `20 / 25 / 30 / 60 / 1000`（1000=不限速）；写入 Darner 菜单设置 `DARNER_MENU_FPS`。
- **着色器 / 管线预编译（带缓存检测）**：预编译由启动器编排，拆成两段独立阶段——先翻译着色器，再编译管线；两段可一键全跑，也可分别点「仅编译着色器」「仅编译管线」单独触发/观察。开始游戏前若缓存未就绪，可选「先在后台预编译、完成后自动进入」；预编译期间开始按钮置灰、状态行显示进度。管线默认全量编译，可在画质页切到 `--used` 仅编已用到的快速档。状态行与日志显示实际缓存目录路径。
- **系统与硬件检测**：自动读取操作系统版本/Build/位数、CPU 型号与核心线程数、物理内存总量与当前可用内存，连同显卡、HAGS 状态显示在硬件检测区；可用内存偏低时提示关闭后台程序。
- **手柄功能测试（XInput）**：枚举 4 个 XInput 手柄序号，实时反馈摇杆、左右扳机、A/B/X/Y、方向键、LB/RB、摇杆按压高亮，提供左/右/双马达振动测试与停止。10ms 轮询，仅在状态变化时刷新；运行库优先 `xinput1_4.dll`，缺失回退 `1_3` / `9_1_0`。PS 手柄需先用 DS4Windows 等工具转为 XInput。
- **配置记忆**：上次选择写入 exe 同目录 `config.ini`，下次打开自动回填。
- **版本号常驻显示**：硬件检测区右侧直接显示当前启动器版本号（日期规范 `vYY.MMDD.xxx`）；「检查更新」才联网比对最新版。
- **检查更新与自动下载替换**：直连 GitHub 公开 Release API（不依赖自建服务器）；发现新版下载到同目录 `.new.exe`，随后由启动器自身在程序内完成覆盖与重启（临时副本载体，不写外部批处理脚本、不弹黑窗）。只认 `launcher-v` 前缀的 tag；网络不可达或查不到时静默跳过。
- **日志本地回收**：界面下方实时显示子进程输出；日志本地 50MB 回收滚动，启动器自身日志超 50MB 归档。
- **隐私与手动打包**：不自动上传日志、配置或任何本机数据；需要反馈时点「打包日志」导出到桌面 zip，由你自行决定是否提交。
- **非商业声明**：开源学习用途，仅供个人研究测试，禁止商业盈利、二次售卖或用于付费服务。

### 超分 / 帧生成运行时

便携包**不内置、不打包、也不首跑下载** DLSS / FSR 运行时 DLL：

- **超分**：本机有 DLSS 运行时文件才传 `--dlss <预设>`；无运行时则降级 `off`，按原生分辨率渲染。需超分请自行配齐运行时文件。
- **帧生成**：开启后下发 `--framegen <2|3>` 与 `--fg-type auto`，后端由移植层按本机运行时自动选择（DLSS 优先，回落 FSR3）。

## 界面项 → 命令行参数 / 环境变量映射

启动器直接拉起 `darner-heap-twin-reflections.exe`，界面配置按下表映射：

| 界面项 | 命令行参数 / 环境变量 |
| --- | --- |
| 游戏目录 | 环境变量 `DARNER_GAME_DIR` |
| 存档目录 | 环境变量 `DARNER_DATA_DIR`（其下派生 `data`） |
| 预热缓存 | 环境变量 `DARNER_CACHE_DIR` |
| 主机档位 | 固定 Series X，不下发 `--series-s` |
| 输出分辨率 | `--res 1080to1440 \| 1440 \| 4k` |
| DLSS 超分 | `--dlss off \| performance \| balanced \| quality \| ultraperformance \| dlaa`；无运行时降级 `off` |
| 帧生成开关 | 开启 → `--framegen <2\|3>` + `--fg-type auto`；关闭不下发 |
| 帧率上限 | `--fps <20\|25\|30\|60\|1000>`；菜单设置 `DARNER_MENU_FPS` |
| 光线追踪 | 暂未接下发，按关闭处理（基线 `--set DARNER_HW_RT=0`） |
| 管线 book | 环境变量 `DARNER_PIPELINE_BOOK=1` |

写入 F1 持久化菜单文件（`darner-settings.txt`）的变量：

| 环境变量 | 含义 |
| --- | --- |
| `DARNER_PANEL` | 启动即显示 F3 统计面板 |
| `DARNER_FPS_LINE` | 顶部 FPS 行 |
| `DARNER_MENU_FPS` | 渲染帧上限；`1000` 不限速，`n` 锁 n fps |

## 已知限制

- **显存压力**：8GB 显卡跑原生 `1440` / `4k` 档可能爆显存、走共享内存导致掉帧；显存紧张时优先选 `1080to1440` 档。
- **光追键位未接**：界面光追档位暂不下发，一律按关闭处理。
- **纹理质量档**：Darner 走 `DARNER_TEXTURE_QUALITY` 质量档，与本启动器的纹理占比口径不同，UI 尚未映射；显存占用由运行时默认档与 `--set` 基线控制。
- 上游源码更新监听面板仍指向旧仓地址，后续随 Darner 上游仓确认后再校正。

## 编译

需要 Windows 自带的 .NET Framework 编译器，无需安装 SDK：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

产物：`.\bin\ChaomiLauncher-Darner.exe`。

## 发布

1. 更新 `Program.cs` 里的 `LauncherTag`（与 Release tag 一致，日期规范 `launcher-vYY.MMDD.xxx`，如 `launcher-v26.1203.001`；同日首个构建可省略序号段）。
2. 跑 `build.ps1` 编译启动器。
3. 把 Darner 运行必需文件放到 `bin\darner\`（`darner-heap-twin-reflections.exe`、`Run.ps1`、`Play.cmd`、`Prewarm.cmd`、`Get-DLSS.cmd`、`LICENSE`、`D3D12\D3D12Core.dll`）；`package-runtime.ps1` 可从 Darner 解包 payload 抽取，诊断日志与个人存档不进包。
4. 跑 `make-release-zip.ps1` 生成绿色整包 `bin\ChaomiLauncher-Darner-<tag>.zip`（内含 `ChaomiLauncher-Darner.exe` + `darner\` 运行时），并在 `bin\artifacts\` 产出供自更新下载的裸 `ChaomiLauncher-Darner.exe`。
5. 在仓库创建 Release，tag 用 `launcher-vYY.MMDD.xxx`，上传整包 zip 与裸 exe。

## 文件

- `Program.cs` — 启动器全部源码（WinForms 单文件）。
- `build.ps1` — 调用系统 `csc.exe` 编译的脚本；嵌入 `chaomi.ico` 作为 exe 文件图标与窗口图标。
- `package-runtime.ps1` — 从 Darner 解包 payload 抽取运行必需文件，组装便携 `bin\darner\` 目录。
- `make-release-zip.ps1` — 把 exe 与 `darner\` 打成发布用绿色整包 zip，并产出裸 exe 附件。
- `chaomi.ico` — 多尺寸（16/32/48/256）启动器图标，编译时打入 exe。
- `make-icon.ps1` — 从 `chaomi-src.png` 源大图重新生成 `chaomi.ico`（源大图不入库）。
- `bin/` — 编译产物与打包中间件（已被 `.gitignore` 忽略）。
- `config.ini` — 运行后自动生成的本地配置（不入库）。
