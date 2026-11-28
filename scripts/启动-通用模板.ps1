# =====================================================================
#  通用模板：改顶部三个变量即可用
#  适用于任何 "VIctory-NVIDIA + 自带 Xbox dump" 的机器
# =====================================================================

# ================= 只改这三处 =================
$GameDir  = 'D:\Games\MyDump'        # 含 game_scarlett_master.exe 的目录
$RepoDir  = 'D:\VIctory-NVIDIA'      # 仓库根目录（含 scripts\play-foxhound.ps1）
$DataRoot = 'D:\victory-data'        # 缓存与存档的存放根目录
# =============================================

$GameExe  = Join-Path $GameDir 'game_scarlett_master.exe'
$CacheDir = Join-Path $DataRoot 'cache'
$DataDir  = Join-Path $DataRoot 'data'

# ---------- 前置检查 ----------
if (-not (Test-Path $GameExe)) {
    Write-Host "找不到游戏: $GameExe" -ForegroundColor Red
    Write-Host '请把 $GameDir 改成含 game_scarlett_master.exe 的目录（注意不是仓库目录）' -ForegroundColor Yellow
    return
}
if (-not (Test-Path (Join-Path $RepoDir 'scripts\play-foxhound.ps1'))) {
    Write-Host "找不到启动脚本: $RepoDir\scripts\play-foxhound.ps1" -ForegroundColor Red
    return
}

# 硬件加速 GPU 计划（帧生成硬性要求）
$hags = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers' -Name HwSchMode -ErrorAction SilentlyContinue).HwSchMode
if ($hags -ne 2) {
    Write-Host '警告：硬件加速 GPU 计划未开启，帧生成会失败。' -ForegroundColor Yellow
    Write-Host '设置 → 系统 → 屏幕 → 显示卡 → 更改默认图形设置 → 硬件加速 GPU 计划 打开，然后重启' -ForegroundColor Yellow
}

# 上一局残留进程会撞车，先清
Get-Process victory -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 3

# ---------- DLSS 运行库：必须是环境变量 ----------
$env:VICTORY_STREAMLINE_DIR = Join-Path $env:LOCALAPPDATA 'victory\nvidia-sdk\Streamline\bin\x64'
if (-not (Test-Path (Join-Path $env:VICTORY_STREAMLINE_DIR 'sl.interposer.dll'))) {
    Write-Host '未找到 Streamline 运行库，DLSS 与帧生成会被静默跳过。' -ForegroundColor Red
    Write-Host "期望路径: $env:VICTORY_STREAMLINE_DIR" -ForegroundColor Red
    Write-Host "解决：cd `"$RepoDir`"; .\Get-NVIDIA-DLSS.cmd" -ForegroundColor Yellow
    return
}

New-Item -ItemType Directory -Force -Path $CacheDir, $DataDir | Out-Null

# ---------- 启动 ----------
& (Join-Path $RepoDir 'scripts\play-foxhound.ps1') `
    -Exe $GameExe `
    -Build release `
    -SeriesS `
    -Dlss performance `
    -FrameGen `
    -FrameGenX 2 `
    -More @{
        VICTORY_CACHE_DIR                = $CacheDir
        VICTORY_DATA_DIR                 = $DataDir
        VICTORY_CARD_ROOM_FOR_TARGETS_MB = '0'
        VICTORY_PRELUDE_UPLOADS          = '0'
        VICTORY_MAP_THREADS              = '8'
        VICTORY_THIN_THREADS             = '12'
        VICTORY_WIDE_REFRESH             = '1'
        VICTORY_TEXTURE_KEEP             = '0'
    }

# ---------- 启动后怎么确认成功 ----------
# 1. 窗口标题出现 "12 fps (frame gen 24 fps)" 这种双数字 → 帧生成生效
# 2. 日志（%LOCALAPPDATA%\victory\logs\ 最新文件）里应出现：
#      switches: ... VICTORY_DLSS=1 VICTORY_DLSS_MODE=performance VICTORY_FRAMEGEN=1 ...
#      Streamline loaded (...) dlss=true framegen=true mode="performance"
#      DLSS Frame Generation: N frames shown by it (status 0x0)
# 3. 只有 "upscaling DLSS on" 没有 "frame generation on" → 插帧没起来，多半是 HAGS 没开或显存不够
