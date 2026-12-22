# =====================================================================
# GapImporter 一键编译 + 部署脚本 (支持 Revit 2020-2026)
# 在装有 Revit 的 Windows 电脑上右键"用 PowerShell 运行"
# =====================================================================

$ErrorActionPreference = "Stop"

Write-Host "==================================================" -ForegroundColor Cyan
Write-Host "  GapImporter 编译部署脚本 v2.0" -ForegroundColor Cyan
Write-Host "  支持 Revit 2020 / 2021 / 2022 / 2023 / 2024 / 2025 / 2026" -ForegroundColor Cyan
Write-Host "==================================================" -ForegroundColor Cyan
Write-Host ""

# ---------- 1. 自动检测 Revit 安装路径 ----------
$revitVersions = @(2026, 2025, 2024, 2023, 2022, 2021, 2020)
$searchRoots = @(
    "C:\Program Files\Autodesk",
    "D:\Program Files\Autodesk",
    "E:\Program Files\Autodesk",
    "C:\Program Files (x86)\Autodesk"
)

$revitDir = $null
$detectedVersion = $null

foreach ($ver in $revitVersions) {
    foreach ($root in $searchRoots) {
        $candidate = "$root\Revit $ver"
        if (Test-Path "$candidate\RevitAPI.dll") {
            $revitDir = $candidate
            $detectedVersion = $ver
            break
        }
    }
    if ($revitDir) { break }
}

# 注册表兜底查找
if (-not $revitDir) {
    $regPaths = @(
        "HKLM:\SOFTWARE\Autodesk\Revit",
        "HKLM:\SOFTWARE\WOW6432Node\Autodesk\Revit"
    )
    foreach ($rp in $regPaths) {
        if (Test-Path $rp) {
            Get-ChildItem $rp -ErrorAction SilentlyContinue | ForEach-Object {
                $props = Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue
                if ($props.InstallLocation -and (Test-Path "$($props.InstallLocation)\RevitAPI.dll")) {
                    if (-not $revitDir) {
                        $revitDir = $props.InstallLocation
                        # 从路径提取版本号
                        if ($revitDir -match "Revit (\d{4})") {
                            $detectedVersion = $Matches[1]
                        }
                    }
                }
            }
        }
        if ($revitDir) { break }
    }
}

if (-not $revitDir) {
    Write-Host "[错误] 未找到任何 Revit 2020-2026 安装!" -ForegroundColor Red
    Write-Host "搜索过的路径:" -ForegroundColor Yellow
    foreach ($root in $searchRoots) {
        Write-Host "  $root\Revit <年份>" -ForegroundColor Yellow
    }
    Write-Host ""
    Write-Host "请手动指定 Revit 路径, 例如:" -ForegroundColor Yellow
    Write-Host '  powershell .\编译并部署.ps1 -RevitDir "D:\Your\Revit\Path"' -ForegroundColor Yellow
    pause
    exit 1
}

Write-Host "[OK] 找到 Revit $detectedVersion : $revitDir" -ForegroundColor Green

# ---------- 2. 检测 MSBuild ----------
$msbuildCandidates = @(
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2019\BuildTools\MSBuild\Current\Bin\MSBuild.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe",
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
)

$msbuild = $null
foreach ($m in $msbuildCandidates) {
    if (Test-Path $m) { $msbuild = $m; break }
}

if (-not $msbuild) {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $found = & $vswhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
        if ($found) { $msbuild = $found }
    }
}

if (-not $msbuild) {
    Write-Host "[错误] 未找到 MSBuild!" -ForegroundColor Red
    Write-Host "请安装 Visual Studio 2019/2022 Build Tools" -ForegroundColor Yellow
    pause
    exit 1
}

Write-Host "[OK] 找到 MSBuild: $msbuild" -ForegroundColor Green

# ---------- 3. 编译 (传入 RevitInstallDir) ----------
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$csprojPath = Join-Path $scriptDir "GapImporter.csproj"

if (-not (Test-Path $csprojPath)) {
    Write-Host "[错误] 找不到 $csprojPath" -ForegroundColor Red
    pause
    exit 1
}

Write-Host ""
Write-Host ">>> 开始编译 (Revit $detectedVersion)..." -ForegroundColor Cyan

# 注意: MSBuild -p:RevitInstallDir=... 传入 Revit 路径
$revitDirEscaped = $revitDir -replace '\\', '\\'
& $msbuild $csprojPath /p:Configuration=Release /p:Platform=x64 "/p:RevitInstallDir=$revitDir" /v:minimal

if ($LASTEXITCODE -ne 0) {
    Write-Host "[错误] 编译失败! 请查看上方错误信息" -ForegroundColor Red
    pause
    exit 1
}

$dllPath = Join-Path $scriptDir "bin\Release\GapImporter.dll"
if (-not (Test-Path $dllPath)) {
    Write-Host "[错误] 编译成功但找不到输出: $dllPath" -ForegroundColor Red
    pause
    exit 1
}

Write-Host "[OK] 编译成功: $dllPath" -ForegroundColor Green

# ---------- 4. 部署到对应版本的 Addins 目录 ----------
$addinsDir = "$env:AppData\Autodesk\Revit\Addins\$detectedVersion"

if (-not (Test-Path $addinsDir)) {
    New-Item -ItemType Directory -Path $addinsDir -Force | Out-Null
}

Copy-Item $dllPath "$addinsDir\GapImporter.dll" -Force
$pdbPath = Join-Path $scriptDir "bin\Release\GapImporter.pdb"
if (Test-Path $pdbPath) {
    Copy-Item $pdbPath "$addinsDir\GapImporter.pdb" -Force
}

# 生成 .addin 清单 (Assembly 用绝对路径)
$addinManifest = @"
<?xml version="1.0" encoding="utf-8"?>
<RevitAddIns>
  <AddIn Type="Command">
    <Name>GapImporter - 导入 GAP 模型为可编辑 Revit 元素</Name>
    <Assembly>$addinsDir\GapImporter.dll</Assembly>
    <AddInId>C3D4E5F6-A7B8-9012-CDEF-345678901234</AddInId>
    <FullClassName>GapImporter.GapImportCommand</FullClassName>
    <VendorId>GAP2REVIT</VendorId>
    <VendorDescription>GAP to Revit Importer (兼容 Revit 2020-2026)</VendorDescription>
    <Text>导入 GAP 模型</Text>
    <VisibilityMode>AlwaysVisible</VisibilityMode>
  </AddIn>
</RevitAddIns>
"@

$addinManifest | Out-File -Encoding UTF8 "$addinsDir\GapImporter.addin"

Write-Host "[OK] 已部署到: $addinsDir" -ForegroundColor Green
Write-Host "  - GapImporter.dll"
Write-Host "  - GapImporter.pdb"
Write-Host "  - GapImporter.addin"

# ---------- 5. 完成 ----------
Write-Host ""
Write-Host "==================================================" -ForegroundColor Green
Write-Host "  全部完成!" -ForegroundColor Green
Write-Host "==================================================" -ForegroundColor Green
Write-Host ""
Write-Host "下一步:" -ForegroundColor Yellow
Write-Host "  1. 启动 Revit $detectedVersion"
Write-Host "  2. 打开任意项目 (或新建)"
Write-Host "  3. 附加模块 → 外部命令 → '导入 GAP 模型'"
Write-Host "  4. 选择 GNA 导出的 model.json"
Write-Host ""
Write-Host "如果 Revit 中看不到命令, 检查:" -ForegroundColor Yellow
Write-Host "  - Revit 是否以管理员身份运行 (加载插件权限)"
Write-Host "  - $addinsDir\GapImporter.addin 是否存在"
Write-Host ""
pause
