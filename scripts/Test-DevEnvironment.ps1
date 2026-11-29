<#
.SYNOPSIS
    万象收银系统 - 开发环境检查脚本（只读，不修改环境）。
.DESCRIPTION
    检查 Windows、PowerShell、.NET SDK、WPF 模板、Git、NuGet、环境变量、
    路径及数据目录可写性。结果分为：通过 / 失败 / 警告 / 未验证。
    退出码：存在“失败”时为 1，否则为 0；“警告”与“未验证”不影响退出码。
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\Test-DevEnvironment.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Continue'

$ExpectedEnv = [ordered]@{
    'WANXIANG_PROJECT_ROOT' = 'D:\20_Projects\wanxiang-pos\wanxiang-pos'
    'WANXIANG_LEGACY_ROOT'  = 'D:\20_Projects\wanxiang-pos\money-pos'
    'WANXIANG_DATA_ROOT'    = 'D:\30_Data\WanxiangPOS-Dev'
}
$DataSubDirs = @('dev', 'test', 'migration', 'backup', 'logs')

$results = [System.Collections.Generic.List[object]]::new()
function Add-Result {
    param([string]$Name, [string]$Status, [string]$Detail)
    $results.Add([pscustomobject]@{
        '检查项' = $Name
        '状态'   = $Status
        '详情'   = $Detail
    })
}

function Get-CommandVersion {
    param([string]$CommandName, [string[]]$CommandArgs = @())
    try {
        $out = & $CommandName @CommandArgs 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) { return $null }
        return $out.Trim()
    }
    catch { return $null }
}

Write-Host '=== 万象收银系统 开发环境检查 ==='
Write-Host '（本脚本只读，不修改任何设置或数据）'
Write-Host ''

# ---- 1. 操作系统 ----
try {
    $os = Get-CimInstance Win32_OperatingSystem -ErrorAction Stop
    if ([System.Environment]::OSVersion.Platform -eq [System.PlatformID]::Win32NT) {
        Add-Result '操作系统' '通过' ("Windows: " + $os.Caption + " (Build " + $os.BuildNumber + ")")
    }
    else {
        Add-Result '操作系统' '失败' '当前平台不是 Windows'
    }
}
catch {
    Add-Result '操作系统' '未验证' ('无法读取操作系统信息: ' + $_.Exception.Message)
}

# ---- 2. PowerShell ----
try {
    $psv = $PSVersionTable.PSVersion
    if ($psv.Major -ge 5) {
        Add-Result 'PowerShell' '通过' ("$($psv) (Edition: $($PSEdition))")
    }
    else {
        Add-Result 'PowerShell' '失败' ("版本过低: $psv，要求 >= 5.1")
    }
}
catch {
    Add-Result 'PowerShell' '未验证' ('无法读取版本: ' + $_.Exception.Message)
}

# ---- 3. .NET SDK ----
$sdkRaw = Get-CommandVersion -CommandName 'dotnet' -CommandArgs @('--version')
if ($sdkRaw) {
    $sdks = (Get-CommandVersion -CommandName 'dotnet' -CommandArgs @('--list-sdks') 2>&1) -replace "`r?`n", '; '
    Add-Result '.NET SDK' '通过' ("dotnet $sdkRaw；已安装 SDK: $sdks")
}
else {
    Add-Result '.NET SDK' '失败' 'dotnet 命令不可用或执行失败'
}

# ---- 4. WPF 模板 ----
try {
    $wpfOut = & dotnet new list wpf 2>&1 | Out-String
    if ($LASTEXITCODE -eq 0 -and $wpfOut -match '(?i)wpf') {
        Add-Result 'WPF 模板' '通过' 'dotnet new list wpf 检测到 WPF 项目模板'
    }
    else {
        Add-Result 'WPF 模板' '警告' '未在 dotnet new list 中检测到 WPF 模板（详见手动检查）'
    }
}
catch {
    Add-Result 'WPF 模板' '未验证' ('检查失败: ' + $_.Exception.Message)
}

# ---- 5. Git ----
$gitRaw = Get-CommandVersion -CommandName 'git' -CommandArgs @('--version')
if ($gitRaw) {
    Add-Result 'Git' '通过' $gitRaw
}
else {
    Add-Result 'Git' '失败' 'git 命令不可用或执行失败'
}

# ---- 6. Git 用户身份（检查但不修改） ----
try {
    $gname = & git config --get user.name 2>$null
    $gmail = & git config --get user.email 2>$null
    if ($gname -and $gmail) {
        Add-Result 'Git 用户身份' '通过' "name=$gname, email=$gmail（全局配置，未修改）"
    }
    else {
        Add-Result 'Git 用户身份' '警告' '未检测到可用的 Git 用户身份，提交前需人工配置'
    }
}
catch {
    Add-Result 'Git 用户身份' '未验证' ('检查失败: ' + $_.Exception.Message)
}

# ---- 7. NuGet ----
try {
    $nugetSrc = & dotnet nuget list source 2>&1 | Out-String
    if ($LASTEXITCODE -eq 0 -and $nugetSrc -match 'nuget\.org') {
        Add-Result 'NuGet' '通过' 'dotnet nuget 检测到 nuget.org 源（已启用）'
    }
    else {
        Add-Result 'NuGet' '警告' '未检测到 nuget.org 源，还原包可能失败'
    }
}
catch {
    Add-Result 'NuGet' '未验证' ('检查失败: ' + $_.Exception.Message)
}

# ---- 8. 环境变量（读取用户级作用域） ----
foreach ($name in $ExpectedEnv.Keys) {
    $value = [Environment]::GetEnvironmentVariable($name, 'User')
    if ([string]::IsNullOrWhiteSpace($value)) {
        Add-Result "环境变量 $name" '失败' '用户级环境变量未设置'
    }
    elseif ($value -ieq $ExpectedEnv[$name]) {
        Add-Result "环境变量 $name" '通过' $value
    }
    else {
        Add-Result "环境变量 $name" '警告' "当前值 '$value' 与预期 '$($ExpectedEnv[$name])' 不同（未覆盖，需人工确认）"
    }
}

# ---- 9. 路径存在性 ----
foreach ($name in $ExpectedEnv.Keys) {
    $value = [Environment]::GetEnvironmentVariable($name, 'User')
    if ([string]::IsNullOrWhiteSpace($value)) {
        Add-Result "路径 $name" '未验证' '变量未设置，无法检查路径'
    }
    elseif (Test-Path -LiteralPath $value -PathType Container) {
        $note = if ($name -eq 'WANXIANG_LEGACY_ROOT') { '（旧版目录，只读，不检查内容）' } else { '' }
        Add-Result "路径 $name" '通过' ("目录存在: $value " + $note)
    }
    else {
        Add-Result "路径 $name" '失败' ("目录不存在: $value")
    }
}

# ---- 10. 源码与数据目录隔离 ----
$proj = [Environment]::GetEnvironmentVariable('WANXIANG_PROJECT_ROOT', 'User')
$data = [Environment]::GetEnvironmentVariable('WANXIANG_DATA_ROOT', 'User')
if ($proj -and $data) {
    $p = [System.IO.Path]::GetFullPath($proj).TrimEnd('\') + '\'
    $d = [System.IO.Path]::GetFullPath($data).TrimEnd('\') + '\'
    if ($d.StartsWith($p, [System.StringComparison]::OrdinalIgnoreCase) -or
        $p.StartsWith($d, [System.StringComparison]::OrdinalIgnoreCase)) {
        Add-Result '源码/数据隔离' '失败' "数据目录与项目目录存在包含关系: $proj / $data"
    }
    else {
        Add-Result '源码/数据隔离' '通过' '数据目录位于项目目录之外'
    }
}
else {
    Add-Result '源码/数据隔离' '未验证' '相关环境变量未设置'
}

# ---- 11. 数据目录可写性 ----
if (-not [string]::IsNullOrWhiteSpace($data) -and (Test-Path -LiteralPath $data -PathType Container)) {
    $allDirs = @($data) + @($DataSubDirs | ForEach-Object { Join-Path $data $_ })
    foreach ($dir in $allDirs) {
        if (-not (Test-Path -LiteralPath $dir -PathType Container)) {
            Add-Result "可写性 $(Split-Path $dir -Leaf)" '失败' "目录不存在: $dir"
            continue
        }
        $probe = Join-Path $dir ("write-probe-" + [guid]::NewGuid().ToString('N') + ".tmp")
        try {
            [System.IO.File]::WriteAllText($probe, 'probe', [System.Text.Encoding]::ASCII)
            if (Test-Path -LiteralPath $probe) {
                Add-Result "可写性 $(Split-Path $dir -Leaf)" '通过' $dir
            }
            else {
                Add-Result "可写性 $(Split-Path $dir -Leaf)" '失败' "写入未生成文件: $dir"
            }
        }
        catch {
            Add-Result "可写性 $(Split-Path $dir -Leaf)" '失败' ("写入失败: " + $_.Exception.Message)
        }
        finally {
            if (Test-Path -LiteralPath $probe) {
                Remove-Item -LiteralPath $probe -Force -ErrorAction SilentlyContinue
            }
        }
    }
}
else {
    Add-Result '数据目录可写性' '未验证' 'WANXIANG_DATA_ROOT 未设置或目录不存在'
}

# ---- 汇总 ----
Write-Host ''
$results | Format-Table -AutoSize -Wrap
Write-Host ''
$pass   = @($results | Where-Object { $_.'状态' -eq '通过' }).Count
$fail   = @($results | Where-Object { $_.'状态' -eq '失败' }).Count
$warn   = @($results | Where-Object { $_.'状态' -eq '警告' }).Count
$unver  = @($results | Where-Object { $_.'状态' -eq '未验证' }).Count
Write-Host ("汇总: 通过 {0} / 失败 {1} / 警告 {2} / 未验证 {3}" -f $pass, $fail, $warn, $unver)

if ($fail -gt 0) { exit 1 }
exit 0
