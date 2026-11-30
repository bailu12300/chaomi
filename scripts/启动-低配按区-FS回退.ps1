# =====================================================================
#  GTA6 Xbox 版 + VIctory：低配 Series S / 按区内存 / DLSS 超分 + 插帧自动回退 FSR3
#  本机（Win10 19045 / RTX 5060 8GB / i5-14490F / 32GB）实测可出帧。
#  换机器只改下面四个路径变量。
#
#  链路：
#   · 超分 DLSS quality（0.667 渲染比例，Series S 内部 720 → 面板 1080）
#   · 插帧 --fg-type auto：DLSS FG 能用就用 DLSS FG；跑不了时层内自动回落 FSR3
#   · 2x 插帧；插帧必需 VICTORY_THIN=1
#   · 纹理占显存预算封顶 70%，其余显存留给插帧与其他 GPU 工作
#
#  限制：FSR3 插帧必须搭配 DLSS 超分（上游硬约束），不要在 DLSS off 时单独请求 FSR 插帧。
# =====================================================================

# ---------- 路径（只改这里） ----------
$DumpDir  = 'E:\迅雷下载\GTA6.Xbox.v1.0.2.1-CYBERLEEK'   # 含 game_scarlett_master.exe
$ExeDir   = 'E:\gta6-line-upstream'                       # 含 victory.exe 与 D3D12/Streamline/fidelityfx
$DataRoot = 'E:\gta6-line-upstream'                       # 缓存与存档根目录
$CacheDir = Join-Path $DataRoot 'cache'
$DataDir  = Join-Path $DataRoot 'data'

# ---------- 清上一局残留（重复实例会 3 秒内崩） ----------
Get-Process victory, game_scarlett_master -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

New-Item -ItemType Directory -Force -Path $CacheDir, $DataDir | Out-Null

# ---------- 目录与运行库 ----------
$env:VICTORY_HOME           = $ExeDir
$env:VICTORY_DATA_DIR       = $DataDir
$env:VICTORY_CACHE_DIR      = $CacheDir
$env:VICTORY_STREAMLINE_DIR = Join-Path $ExeDir 'Streamline\bin\x64'
$env:VICTORY_FIDELITYFX_DIR = Join-Path $ExeDir 'fidelityfx'
$env:VICTORY_LOG            = 'warn'

if (-not (Test-Path (Join-Path $env:VICTORY_STREAMLINE_DIR 'sl.interposer.dll'))) {
    Write-Host '未找到 Streamline 运行库（sl.interposer.dll），DLSS 与插帧会被静默跳过。' -ForegroundColor Red
    Write-Host "期望路径: $env:VICTORY_STREAMLINE_DIR" -ForegroundColor Red
    return
}

# ---------- 统一内存两段容量（MiB）；Series S 总量 7776 ----------
$env:VICTORY_FAST_MB     = '2048'
$env:VICTORY_STANDARD_MB = '5728'

Set-Location $DumpDir
& (Join-Path $ExeDir 'victory.exe') play --series-s --dlss quality --fg-type auto --framegen 2 --fps 30 `
  --set VICTORY_FAST_MB=2048 `
  --set VICTORY_STANDARD_MB=5728 `
  --set VICTORY_DISPLAY_MODE=1920x1080 `
  --set VICTORY_DISPLAY_REFRESH=60 `
  --set VICTORY_TEXTURE_ROOM_PERCENT=70 `
  --set VICTORY_MEMORY_CARD_MB=1536 `
  --set VICTORY_CARD_BUFFERS_MB=1536 `
  --set VICTORY_LEVELS_ON_DEMAND=0 `
  --set VICTORY_CARD_ROOM_FOR_TARGETS_MB=1536 `
  --set VICTORY_CARD_ROOM_FOR_TARGETS_SETTLE_MS=8000 `
  --set VICTORY_THIN=1 `
  --set VICTORY_JOIN_PARTS=1 `
  --set VICTORY_TEXTURE_SOFT_MB=3000 `
  --set VICTORY_COMPILE_MEMORY=0 `
  --set VICTORY_SLOT_EVICT=1 `
  --set VICTORY_SAMPLED_MARKS=1 `
  --set VICTORY_BUDGET_PACK=1 `
  --set VICTORY_SAMPLED_EVICT=0 `
  --set VICTORY_GPU_DETILE=1 `
  --set VICTORY_INDIRECT_MERGE=1 `
  --set VICTORY_EFFICIENCY_MODE=1 `
  --set VICTORY_WIDE_MERGE=1 `
  --set VICTORY_LAZY_VIEWS=1 `
  --set VICTORY_PIPELINE_WORKERS=2 `
  --set VICTORY_MEMORY_FLOOR_MB=2048 `
  --set VICTORY_COMMIT_FLOOR_MB=4096 `
  --set VICTORY_ALLOCATOR_TRIM=1

# ---------- 启动后确认 ----------
# 1. 窗口标题出现 "11 fps (frame gen 22 fps)" 双数字 → 2x 插帧生效
# 2. 日志应出现：
#      FRAME GEN: DLSS, SUPPORTED HERE（DLSS FG 在用；不可用时自动落 FSR3）
#      upscaling  DLSS on, frame generation on, scene at the quality scale (0.6667)
#      switches: ... VICTORY_DLSS=1 VICTORY_FRAMEGEN=1 VICTORY_FSR_FRAMEGEN=1 ...
# 3. 显存贴顶（≈98%）、内存 ≈99% 是 8GB 卡开超分+插帧的正常压力；出现远景贴图延迟/
#    白块，先确认纹理是否还在驻留，不要盲目再压 TEXTURE_ROOM_PERCENT。
