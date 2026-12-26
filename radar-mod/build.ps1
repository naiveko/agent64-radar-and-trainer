param(
    [string]$GameDir = 'G:\Agent 64 - Spies Never Die',
    [string]$CscPath = 'C:\Users\GUGU\AppData\Local\Doubao\User Data\Default\.doubao\agent_mode\workspace\tools\roslyn\tasks\net472\csc.exe',
    [string]$Source = (Join-Path $PSScriptRoot 'src\Agent64Radar.cs'),
    [string]$OutDir = (Join-Path $PSScriptRoot 'bin'),
    [switch]$Install
)

# 重新编译 Agent64Radar.dll（需要游戏目录已安装 BepInEx 6 且已至少运行过一次，生成 BepInEx\interop）
$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $CscPath)) { throw "找不到 Roslyn 编译器：$CscPath（可用 -CscPath 指定 csc.exe）" }
if (-not (Test-Path -LiteralPath $Source)) { throw "找不到源文件：$Source" }

$interop = Join-Path $GameDir 'BepInEx\interop\Assembly-CSharp.dll'
if (-not (Test-Path -LiteralPath $interop)) {
    throw "找不到 $interop —— 请先启动一次游戏，让 BepInEx 生成 interop 程序集。"
}

$refFiles = @(
    'BepInEx\core\BepInEx.Core.dll',
    'BepInEx\core\BepInEx.Unity.IL2CPP.dll',
    'BepInEx\core\BepInEx.Unity.Common.dll',
    'BepInEx\core\Il2CppInterop.Runtime.dll',
    'BepInEx\core\Il2CppInterop.Common.dll',
    'BepInEx\core\0Harmony.dll',
    'BepInEx\interop\Il2Cppmscorlib.dll',
    'BepInEx\interop\Assembly-CSharp.dll',
    'BepInEx\interop\UnityEngine.CoreModule.dll',
    'BepInEx\interop\UnityEngine.IMGUIModule.dll',
    'BepInEx\interop\UnityEngine.InputLegacyModule.dll',
    'BepInEx\interop\UnityEngine.TextRenderingModule.dll',
    'BepInEx\interop\UnityEngine.UIModule.dll',
    'BepInEx\interop\UnityEngine.UI.dll',
    'BepInEx\interop\UnityEngine.PhysicsModule.dll',
    'BepInEx\interop\Unity.TextMeshPro.dll',
    'dotnet\System.Runtime.dll',
    'dotnet\System.Private.CoreLib.dll',
    'dotnet\System.Collections.dll',
    'dotnet\System.Linq.dll',
    'dotnet\netstandard.dll',
    'dotnet\System.Console.dll',
    'dotnet\System.Runtime.Extensions.dll'
)

# csc 对带空格/中文的路径有缺陷：统一复制到无空格的工作目录再编译
$work = Join-Path $env:TEMP 'agent64radar_build'
New-Item -ItemType Directory -Force -Path $work, $OutDir | Out-Null
Copy-Item -LiteralPath $Source -Destination (Join-Path $work 'Agent64Radar.cs') -Force

$rsp = Join-Path $work 'build.rsp'
$outDll = Join-Path $work 'Agent64Radar.dll'
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('-nostdlib+')
$lines.Add('-nologo')
$lines.Add('-target:library')
$lines.Add('-langversion:latest')
$lines.Add('-unsafe')
$lines.Add('-optimize+')
$lines.Add("-out:`"$outDll`"")
foreach ($f in $refFiles) {
    $p = Join-Path $GameDir $f
    if (-not (Test-Path -LiteralPath $p)) { throw "找不到引用程序集：$p" }
    $lines.Add("-r:`"$p`"")
}
$lines.Add("`"$(Join-Path $work 'Agent64Radar.cs')`"")
Set-Content -LiteralPath $rsp -Value $lines -Encoding UTF8

& $CscPath "@$rsp"
if ($LASTEXITCODE -ne 0) { throw "csc 编译失败（exit $LASTEXITCODE）" }

$final = Join-Path $OutDir 'Agent64Radar.dll'
Copy-Item -LiteralPath $outDll -Destination $final -Force
Write-Host "已编译：$final ($((Get-Item $final).Length) bytes)"

if ($Install) {
    $plugins = Join-Path $GameDir 'BepInEx\plugins'
    New-Item -ItemType Directory -Force -Path $plugins | Out-Null
    Copy-Item -LiteralPath $final -Destination (Join-Path $plugins 'Agent64Radar.dll') -Force
    Write-Host "已安装到 $plugins\Agent64Radar.dll"
}