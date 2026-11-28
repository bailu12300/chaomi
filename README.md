# GTA6 Xbox 版 + VIctory：DLSS 超分 + 帧生成 实操方案

> 在 **8GB 显存的 RTX 5060** 上，把泄露的 Xbox Series 版 GTA6 通过 VIctory 转译层跑起来，并开上 **DLSS 超分 + 帧生成**。
>
> 实测成绩：1080p 输出 / 720p 内部渲染，重载场景 **渲染 16 fps → 显示 49 fps**，轻载场景 20 → 61 fps。

本仓库只记录**配置方法与实测数据**，不含游戏本体、不含任何 dump 文件。使用前提是你自己持有该版本的 dump。

---

## 为什么有这个仓库

网上能搜到的 VIctory 教程，几乎都卡在同一个地方：**照着开 DLSS，日志里却连 `VICTORY_DLSS` 这一项都不存在，游戏照跑，但画质和帧数没有任何变化。**

原因不是兼容性，也不是系统版本，而是一个相当隐蔽的环境变量问题。这个仓库把它挖出来并验证到底，同时给出 8GB 显卡上真正能用的参数组合。

---

## 核心发现：DLSS 被静默跳过的真因

`scripts/play-foxhound.ps1` 判断 DLSS 运行库时，**只读环境变量 `VICTORY_STREAMLINE_DIR`**：

```powershell
$sl = if ($env:VICTORY_STREAMLINE_DIR) { $env:VICTORY_STREAMLINE_DIR }
      else { Join-Path $repo 'nvidia-sdk\Streamline\bin\x64' }
if (Test-Path (Join-Path $sl 'sl.interposer.dll')) {
    $settings.VICTORY_DLSS = '1'; $settings.VICTORY_DLSS_MODE = $Dlss; ...
} else {
    Write-Host "No NVIDIA files in ${sl}: running without DLSS and frame generation."
}
```

三个事实叠在一起就成了坑：

1. 运行库实际在 `%LOCALAPPDATA%\victory\nvidia-sdk\Streamline\bin\x64`
2. 脚本默认去仓库内 `<repo>\nvidia-sdk\Streamline\bin\x64` 找，那里是空的
3. 用 `-More @{VICTORY_STREAMLINE_DIR = '...'}` 传进去**不算环境变量**——判断在 `-More` 生效之前就做完了

**正确写法（必须在调用脚本之前）：**

```powershell
$env:VICTORY_STREAMLINE_DIR = Join-Path $env:LOCALAPPDATA 'victory\nvidia-sdk\Streamline\bin\x64'
& .\scripts\play-foxhound.ps1 -Exe '<游戏目录>\game_scarlett_master.exe' -SeriesS -Dlss performance -FrameGen -FrameGenX 3 ...
```

**启动后三行日志验明真身：**

```
switches: ... VICTORY_DLSS=1 VICTORY_DLSS_MODE=performance VICTORY_FRAMEGEN=1 ...
Streamline loaded (manual hooking, no downloads) sdk="2.14.16" adapter="NVIDIA GeForce RTX 5060" dlss=true framegen=true mode="performance"
DLSS Frame Generation: 24 frames shown by it (status 0x0)
```

`status 0x0` 就是成功。窗口标题也会变成 `12 fps (frame gen 24 fps)` 的双数字形式。

---

## 前置条件

| 项目 | 要求 | 本机 |
|---|---|---|
| 操作系统 | Windows 10 2004+ 或 Windows 11 | 10.0.19045 ✅（日志自证 `needs 10.0.0`） |
| 显卡 | RTX 显卡；**帧生成需 RTX 40 系以上** | RTX 5060 |
| 硬件加速 GPU 计划 | **必须开启**（帧生成硬性要求） | `HwSchMode=2` |
| 内存 | 32 GB 起（转译层自身吃 19–20 GB） | 32 GB |
| 硬盘 | SSD | 是 |
| DLSS 运行库 | `sl.interposer.dll` + `nvngx_dlss.dll` + `nvngx_dlssg.dll` | 齐全，约 70 MB |

检查 HAGS：

```powershell
(Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers' -Name HwSchMode).HwSchMode
# 2 = 开启
```

缺运行库时，在仓库根目录执行一次：

```powershell
.\Get-NVIDIA-DLSS.cmd
```

> 顺便回答一个常见疑问：**升级 Windows 11 不会让 DLSS 能用。** 官方文档的门槛是 `Windows 10 2004 or later`，Win10 19045 完全满足；两版的差别只是 Win10 需要把 Agility SDK 的 `D3D12Core.dll` 放在 exe 旁边（新版已自带）。真正卡住的是显存和 CPU 侧拷贝，跟系统版本无关。

---

## 实际分辨率是多少

日志实证（Series S 档 + DLSS performance）：

```
display mode reported to the title  width=1920 height=1080
FidelityFX: asked_render=[960, 540] asked_output=[1920, 1080]
            made_render=[1280, 720]  made_output=[1920, 1080]
```

- **输出 1920×1080**
- **内部渲染 1280×720**（DLSS 申请 960×540，被标题自带 FSR4 的最小尺寸顶回 720p）

所以不是 540p。

---

## 档位怎么选（最值钱的一张表）

`VICTORY_DLSS_MODE` 不只是"开不开 DLSS"，它直接决定**场景渲染分辨率**：

| 档位 | 场景比例 | 1080p 输出时实际渲染 | 实测 GPU 时间 | 实测帧率 | 结论 |
|---|---|---|---|---|---|
| `off` | 1.0 | 1920×1080 | 20–60 ms | 11–13 | 基准 |
| `dlaa` | 1.0 | 1920×1080 + DLAA | — | — | 画质向，卡不动 |
| `quality` | 0.667 | ≈1280×720 | **74–124 ms** | **6.5–9.8** | ❌ 8GB 卡翻车 |
| `balanced` | 0.58 | ≈1114×626 | 未测 | 预计 12–15 | 可试 |
| **`performance`** | **0.5** | **960×540 → 实际 1280×720** | **8–17 ms** | **11–13** | ✅ 推荐 |
| `ultraperformance` | 0.333 | 640×360 | 未测 | 更高 | 画质糊 |

关键反差：`quality` 只多了 1.78 倍像素，GPU 时间却从 10 ms 涨到 75 ms 以上——Series S 档下它把场景拉到接近原生 1080p，DLSS 的收益被全吐回去。**8GB 卡只有 `performance` 是正收益。**

---

## 插帧倍数怎么选

显示帧率 ≈ **渲染帧率 × 倍数**，所以倍数不能凭空拉，先要有渲染帧打底。

| 倍数 | 渲染 16 fps 时显示 | 实测日志 |
|---|---|---|
| 2× | 24 fps | `24 frames shown by it` |
| **3×** | **49–51 fps** | `51 frames shown by it (status 0x0)` |
| 4× | 未稳定测 | — |
| 6× | — | 官方上限，8GB 卡不现实 |

**注意**：`-Fps 45` 这类限帧只作用于**渲染帧**（写进 `VICTORY_FRAME_INTERVAL_US`），插帧输出仍按「渲染 × 倍数」往外推，限 45 不等于显示 45。

---

## 帧生成的代价（必须知道）

1. **吃显存**：插帧需要预留约 1/5 显存预算，脚本会自动把 `VICTORY_TEXTURE_ROOM_PERCENT` 从 97 降到 80：

   ```
   the texture queue's room: 5601 MB in use - 371 free + 144 kept = 5374 against a line of 4904 (80.0%) → no room
   ```

   代价是纹理排队、远景贴图延迟加载甚至黑模，比纯 DLSS 时明显。

2. **只在窗口有焦点时生成帧**，切出去就停。
3. **不改善手感**：显示 49 fps 是"补"出来的，输入延迟仍是渲染帧的水平。
4. **快速转视角可能有边缘伪影**。

---

## 屏幕撕裂是固有行为

对比同一天全部日志，**只要开游戏就是 `tearing=true`**，与插帧、DLSS、分辨率都无关：

```
swap chain: frames shown as soon as presented (VICTORY_TEARING=0: at the next refresh) tearing=true
```

| 日志 | 插帧 | 交换链 |
|---|---|---|
| 18:29 | 2× | `tearing=true` |
| 18:39 | 关 | `tearing=true` |
| 18:52 | 3× | `tearing=true` |

`VICTORY_TEARING` 这个环境变量在运行中的二进制里**不生效**——设为 `=1` 后该行输出完全不变。

外部解法，按效果排序：

1. **开 VRR**：显示器支持 G-Sync/FreeSync 时在 NVIDIA 控制面板启用，撕裂从物理上消失且不加延迟
2. **RTSS Scanline Sync**：没有 VRR 时的最佳替代，Scanline sync 设 `-30` 左右，延迟可控
3. **帧率挑整除关系**：60Hz 屏上 45 不是整除值，会有 3:4 节拍感；30 或 60 更稳

---

## 2K 是假 2K（实测证伪）

`-Res 1440` 只改了交换链和报告给游戏的显示模式，DLSS 那一段没跟着走：

```
display mode reported to the title  width=2560 height=1440
asked_render=[1280, 720]  asked_output=[2560, 1440]
made_render=[1280, 720]   made_output=[1920, 1080]   ← 上采样仍只到 1080p
```

结果是 1080p 拉伸铺到 2K 窗口，画面更软，还多一次缩放。代价倒是真的：显存 7105 → 7847 MB，纹理闸门 90% 就关（`5657 against 5526 → no room`）。

**结论：不要碰 2K，等上游松开这条链路。**

---

## 快速开始

```powershell
# 1. 准备（一次性）
git clone https://github.com/trustno1-coder/VIctory-NVIDIA
cd VIctory-NVIDIA
.\Get-NVIDIA-DLSS.cmd                    # 取 NVIDIA DLSS/插帧运行库，约 70 MB

# 2. 改 scripts\启动-通用模板.ps1 顶部三个变量
$GameDir  = 'D:\Games\MyDump'            # 含 game_scarlett_master.exe
$RepoDir  = 'D:\VIctory-NVIDIA'          # 上一步克隆的仓库
$DataRoot = 'D:\victory-data'            # 缓存与存档

# 3. 跑
.\scripts\启动-通用模板.ps1
```

本机实测参数（完整版见 `scripts/启动-最优配置.ps1`）：

```powershell
-Build release -SeriesS -Dlss performance -FrameGen -FrameGenX 3 -Fps 45
-More @{
  VICTORY_CARD_ROOM_FOR_TARGETS_MB = '0'   # 关渲染目标预留，纹理队列才开闸
  VICTORY_PRELUDE_UPLOADS          = '0'
  VICTORY_MAP_THREADS              = '8'   # 页映射多线程（脚本默认按死成 1）
  VICTORY_THIN_THREADS             = '12'  # 列表翻译线程（默认 8）
  VICTORY_WIDE_REFRESH             = '1'   # 副本刷新并行
  VICTORY_TEXTURE_KEEP             = '0'   # 空闲副本 5 秒即放
}
```

后四项是 CPU 侧优化，实测把提交线程耗时从 **88.8 ms 压到 45.3 ms**、每帧副本量从约 100 MB 降到 60–70 MB。**即使不开 DLSS 也建议保留。**

---

## 排错对照表

| 现象 | 原因 | 处理 |
|---|---|---|
| 日志里没有 `VICTORY_DLSS` | `VICTORY_STREAMLINE_DIR` 没设成环境变量 | 见「核心发现」，在调用脚本前 `$env:` 赋值 |
| 提示 `No NVIDIA files in ...` | 同上，或没跑过 `.cmd` | 跑 `.\Get-NVIDIA-DLSS.cmd` |
| 开了插帧但无双帧率，日志 `0 presents` | 显存不够，插帧缓冲分配不到 | 关掉其他吃显存的程序；把 `ROOM` 降到 80 以下 |
| 帧数正常但模型/服装周期性变黑 | 纹理队列 `no room` | 确认 `CARD_ROOM_FOR_TARGETS_MB=0` |
| 画面全是彩色噪点碎屑 | DLSS 内部异常或显存溢出花屏 | 降回 `performance`；仍不行退回 `-Dlss off` |
| 启动 3 秒内崩在 `victory-image-*.dll` | 上一局进程没退干净 | 重启前确认 `Get-Process victory` 为空 |
| 帧数长期低于 10 | 走到了 `quality`/原生渲染 | 改回 `performance` |

更多原始日志与测量方法见 [`docs/实测数据.md`](docs/实测数据.md)。

---

## 相关项目与延伸阅读

本方案的每一处结论都建立在这些项目之上，一并致谢：

| 项目 | 说明 |
|---|---|
| [trustno1-coder/VIctory-NVIDIA](https://github.com/trustno1-coder/VIctory-NVIDIA) | 上游转译层本体，本方案全部基于它的官方 release 调参 |
| [codec-d/cool_fox](https://github.com/codec-d/cool_fox) | CGBJ 的渲染器，上游光线追踪结构构建器的出处 |
| [bailu12300/VIctory](https://github.com/bailu12300/VIctory) | 本人的仓库：VIctory 早期尝试与踩坑记录 |
| [bailu12300/portwatch-vi](https://github.com/bailu12300/portwatch-vi) | 本人的仓库：GTA6 PC 版社区进展实时追踪 |

其他方案备注：

- **NVIDIA Streamline / DLSS 官方文档**：插帧的显存预留、HAGS 依赖等硬性条件均以其为准
- **RTSS（RivaTuner Statistics Server）**：无 VRR 时消除撕裂的首选工具，Scanline Sync 模式对翻转模型有效
- **本仓库的 2K 死路记录**：`-Res 1440` 只改交换链不改上采样尺寸，属已知限制，非配置问题

---

## 实测环境

```
Windows 10 19045  |  i5-14490F  |  32 GB RAM  |  RTX 5060 8 GB
VIctory-NVIDIA v2026.11.28.01  |  Streamline 2.14.16  |  NVIDIA 621.24
Series S 档 / 1080p 输出 / DLSS performance / 帧生成 3×
```

## 免责

仅记录转译层的配置方法，不含游戏本体与任何 dump 文件。8GB 显存是这套方案的硬天花板：1080p 输出要装约 7GB 纹理，开插帧还要再让出 1/5 预算，远景贴图必然有取舍。
