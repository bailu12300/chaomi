# =====================================================================
#  GTA6 Xbox 版 + VIctory 转译层：DLSS performance + 帧生成 3 倍
#  本机（Win10 19045 / RTX 5060 8GB）实测可用配置
#  换机器只需改下面 4 行路径
# =====================================================================

# ---------- 路径 ----------
$GameExe  = 'E:\迅雷下载\GTA6.Xbox.v1.0.2.1-CYBERLEEK\game_scarlett_master.exe'
$RepoDir  = 'E:\XXXXX\trus'                  # VIctory-NVIDIA 仓库根目录
$CacheDir = 'E:\victory-data-trus\cache'
$DataDir  = 'E:\victory-data-trus\data'      # 存档，别乱删

# ---------- 收尾：确保没有残留实例（重复实例会 3 秒内崩） ----------
$old = Get-Process victory -ErrorAction SilentlyContinue
if ($old) {
    Write-Host "发现 $($old.Count) 个残留 victory 进程，正在结束..." -ForegroundColor Yellow
    $old | Stop-Process -Force
    Start-Sleep -Seconds 3
}

# ---------- 关键：DLSS 运行库必须是环境变量 ----------
# 用 -More 传 VICTORY_STREAMLINE_DIR 无效，脚本会在 -More 生效前就判定"没有 NVIDIA 文件"
$env:VICTORY_STREAMLINE_DIR = Join-Path $env:LOCALAPPDATA 'victory\nvidia-sdk\Streamline\bin\x64'
if (-not (Test-Path (Join-Path $env:VICTORY_STREAMLINE_DIR 'sl.interposer.dll'))) {
    Write-Host '未找到 Streamline 运行库！' -ForegroundColor Red
    Write-Host "期望路径: $env:VICTORY_STREAMLINE_DIR" -ForegroundColor Red
    Write-Host '解决：在仓库根目录执行 .\Get-NVIDIA-DLSS.cmd（约 70MB，需联网）' -ForegroundColor Yellow
    return
}

New-Item -ItemType Directory -Force -Path $CacheDir, $DataDir | Out-Null

# ---------- 启动 ----------
# -Dlss performance      场景按 0.5 倍渲染后超分（8GB 卡唯一划算的档）
# -FrameGen -FrameGenX 3 帧生成 3 倍：显示帧 ≈ 渲染帧 × 3
# -Fps 45                渲染帧上限 45（不限制插帧输出）
& (Join-Path $RepoDir 'scripts\play-foxhound.ps1') `
    -Exe $GameExe `
    -Build release `
    -SeriesS `
    -Dlss performance `
    -FrameGen `
    -FrameGenX 3 `
    -Fps 45 `
    -More @{
        VICTORY_CACHE_DIR                = $CacheDir
        VICTORY_DATA_DIR                 = $DataDir
        VICTORY_CARD_ROOM_FOR_TARGETS_MB = '0'    # 关渲染目标预留，纹理队列才开闸
        VICTORY_PRELUDE_UPLOADS          = '0'
        VICTORY_MAP_THREADS              = '8'    # 页映射多线程（脚本默认按死成 1）
        VICTORY_THIN_THREADS             = '12'   # 列表翻译线程（默认 8）
        VICTORY_WIDE_REFRESH             = '1'    # 副本刷新并行
        VICTORY_TEXTURE_KEEP             = '0'    # 空闲副本 5 秒即放
    }

# =====================================================================
#  撕裂说明：本转译层的交换链固定 torn（日志 tearing=true），与插帧无关。
#  想消除只能外部处理：显示器开 G-Sync/FreeSync，或用 RTSS 的 Scanline Sync。
#
#  其他常用组合（换掉上面的 -Dlss / -FrameGen 参数即可）
#
#  只要 DLSS、不要插帧（显存更宽裕，远景贴图更完整）：
#      -Dlss performance -NoFrameGenReady
#
#  完全不开 DLSS，只做 CPU 侧优化（显卡不支持 DLSS 时用）：
#      -Dlss off
#
#  画质优先（8GB 卡实测会掉到 6-10 fps，不建议）：
#      -Dlss balanced
# =====================================================================
