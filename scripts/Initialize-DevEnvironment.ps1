<#
.SYNOPSIS
    万象收银系统 - 开发环境初始化脚本（可重复执行）。
.DESCRIPTION
    配置三个 Windows 用户级环境变量，并创建独立的开发数据目录。
    行为准则：
      - 可重复执行（幂等），不会删除已有数据。
      - 仅在变量未设置时写入；若已设置为不同值，默认跳过，需显式 -Force 才覆盖。
      - 仅创建缺失的目录，不修改、不删除已有目录内任何内容。
.PARAMETER Force
    显式允许用本脚本中的预期值覆盖已存在的、值不同的用户级环境变量。
    不使用该参数时，任何与预期不符的已存在设置都会被保留并报告。
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Initialize-DevEnvironment.ps1
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Initialize-DevEnvironment.ps1 -Force
#>
[CmdletBinding()]
param(
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

# ---- 预期配置（本项目固定路径） ----
$Expected = [ordered]@{
    'WANXIANG_PROJECT_ROOT' = 'D:\20_Projects\wanxiang-pos\wanxiang-pos'
    'WANXIANG_LEGACY_ROOT'  = 'D:\20_Projects\wanxiang-pos\money-pos'
    'WANXIANG_DATA_ROOT'    = 'D:\30_Data\WanxiangPOS-Dev'
}

# ---- 数据子目录 ----
$DataSubDirs = @('dev', 'test', 'migration', 'backup', 'logs')

function Write-Step {
    param([string]$Status, [string]$Message)
    $color = switch ($Status) {
        'SET'    { 'Green' }
        'OK'     { 'DarkGreen' }
        'SKIP'   { 'Yellow' }
        'FORCE'  { 'Yellow' }
        'CREATE' { 'Green' }
        default  { 'Gray' }
    }
    Write-Host ("[{0,-6}] {1}" -f $Status, $Message) -ForegroundColor $color
}

Write-Host '=== 万象收银系统 开发环境初始化 ==='
Write-Host ("Force 覆盖模式: {0}" -f [bool]$Force)
Write-Host ''

# ---- 1. 用户级环境变量 ----
Write-Host '--- 用户级环境变量 ---'
foreach ($name in $Expected.Keys) {
    $target = $Expected[$name]
    $current = [Environment]::GetEnvironmentVariable($name, 'User')

    if ([string]::IsNullOrWhiteSpace($current)) {
        [Environment]::SetEnvironmentVariable($name, $target, 'User')
        Write-Step 'SET' "$name = $target"
    }
    elseif ($current -ieq $target) {
        Write-Step 'OK' "$name 已正确设置为 $current"
    }
    elseif ($Force) {
        [Environment]::SetEnvironmentVariable($name, $target, 'User')
        Write-Step 'FORCE' "$name 由 '$current' 覆盖为 '$target'"
    }
    else {
        Write-Step 'SKIP' "$name 当前为 '$current'，与预期 '$target' 不同；未覆盖（如需覆盖请加 -Force）"
    }
}
Write-Host ''

# ---- 2. 数据目录（仅创建，不删除） ----
Write-Host '--- 数据目录 ---'
$dataRoot = $Expected['WANXIANG_DATA_ROOT']
$allDirs = @($dataRoot) + @($DataSubDirs | ForEach-Object { Join-Path $dataRoot $_ })

foreach ($dir in $allDirs) {
    if (Test-Path -LiteralPath $dir -PathType Container) {
        Write-Step 'OK' "目录已存在: $dir"
    }
    else {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
        Write-Step 'CREATE' "已创建目录: $dir"
    }
}
Write-Host ''

Write-Host '=== 初始化完成 ==='
Write-Host '说明：用户级环境变量的变更需要重新打开终端（或注销后重新登录）才会在新进程中生效。'
Write-Host '可运行 scripts\Test-DevEnvironment.ps1 验证环境。'
