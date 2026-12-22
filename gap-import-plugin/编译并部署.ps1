# =====================================================================
# GapImporter 一键编译 + 部署脚本
# 在装有 Revit 2026 的 Windows 电脑上右键"用 PowerShell 运行"
# =====================================================================

$ErrorActionPreference = "Stop"

Write-Host "==================================================" -ForegroundColor Cyan
Write-Host "  GapImporter 编译部署脚本 v1.0" -ForegroundColor Cyan
Write-Host "==================================================" -ForegroundColor Cyan
Write-Host ""

# ---------- 1. 自动检测 Revit 2026 安装路径 ----------
$revitPaths = @(
    "C:\Program Files\Autodesk\Revit 2026",
    "D:\Program Files\Autodesk\Revit 2026",
    "E:\Program Files\Autodesk\Revit 2026",
    "C:\Program Files\Autodesk\Revit 2025",
    "D:\Program Files\Autodesk\Revit 2025"
)

$revitDir = $null
foreach ($p in $revitPaths) {
    if (Test-Path "$p\RevitAPI.dll") {
        $revitDir = $p
        break
    }
}

if (-not $revitDir) {
    # 注册表查找
    $reg = Get-ChildItem "HKLM:\SOFTWARE\Autodesk\Revit" -ErrorAction SilentlyContinue |
           ForEach-Object { Get-ItemProperty "$($_.PSPath)" -ErrorAction SilentlyContinue } |
           Where-Object { $_.InstallLocation -and (Test-Path "$($_.InstallLocation)\RevitAPI.dll") } |
           Select-Object -First 1
    if ($reg) { $revitDir = $reg.InstallLocation }
}

if (-not $revitDir) {
    Write-Host "[错误] 未找到 Revit 2025/2026 安装路径!" -ForegroundColor Red
    Write-Host "请手动修改本脚本顶部的 `$revitPaths 数组" -ForegroundColor Yellow
    pause
    exit 1
}

Write-Host "[OK] 找到 Revit: $revitDir" -ForegroundColor Green

# ---------- 2. 检测 MSBuild ----------
$msbuildCandidates = @(
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe",
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
)

$msbuild = $null
foreach ($m in $msbuildCandidates) {
    if (Test-Path $m) { $msbuild = $m; break }
}

if (-not $msbuild) {
    # 用 vswhere 查找
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $found = & $vswhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
        if ($found) { $msbuild = $found }
    }
}

if (-not $msbuild) {
    Write-Host "[错误] 未找到 MSBuild!" -ForegroundColor Red
    Write-Host "请安装 Visual Studio 2022 Build Tools" -ForegroundColor Yellow
    pause
    exit 1
}

Write-Host "[OK] 找到 MSBuild: $msbuild" -ForegroundColor Green

# ---------- 3. 修改 csproj 中的 RevitAPI.dll 路径 ----------
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$csprojPath = Join-Path $scriptDir "GapImporter.csproj"

if (-not (Test-Path $csprojPath)) {
    Write-Host "[错误] 找不到 $csprojPath" -ForegroundColor Red
    pause
    exit 1
}

# 备份原 csproj
Copy-Item $csprojPath "$csprojPath.bak" -Force

# 替换 HintPath
$csprojContent = Get-Content $csprojPath -Raw
$csprojContent = $csprojContent -replace 'C:\\Program Files\\Autodesk\\Revit 2026', ($revitDir -replace '\\', '\\')
Set-Content $csprojPath $csprojContent -Encoding UTF8

Write-Host "[OK] 已更新 csproj 的 RevitAPI 路径" -ForegroundColor Green

# ---------- 4. 编译 ----------
Write-Host ""
Write-Host ">>> 开始编译..." -ForegroundColor Cyan
& $msbuild $csprojPath /p:Configuration=Release /p:Platform=x64 /v:minimal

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

# ---------- 5. 部署到 Revit Addins 目录 ----------
$revitVersion = if ($revitDir -match "2026") { "2026" } else { "2025" }
$addinsDir = "$env:AppData\Autodesk\Revit\Addins\$revitVersion"

if (-not (Test-Path $addinsDir)) {
    New-Item -ItemType Directory -Path $addinsDir -Force | Out-Null
}

Copy-Item $dllPath "$addinsDir\GapImporter.dll" -Force
$pdbPath = Join-Path $scriptDir "bin\Release\GapImporter.pdb"
if (Test-Path $pdbPath) {
    Copy-Item $pdbPath "$addinsDir\GapImporter.pdb" -Force
}

# 生成 .addin 清单
$addinManifest = @"
<?xml version="1.0" encoding="utf-8"?>
<RevitAddIns>
  <AddIn Type="Command">
    <Name>GapImporter - 导入 GAP 模型为可编辑 Revit 元素</Name>
    <Assembly>$addinsDir\GapImporter.dll</Assembly>
    <AddInId>C3D4E5F6-A7B8-9012-CDEF-345678901234</AddInId>
    <FullClassName>GapImporter.GapImportCommand</FullClassName>
    <VendorId>GAP2REVIT</VendorId>
    <VendorDescription>GAP to Revit Importer</VendorDescription>
    <Text>导入 GAP 模型</Text>
    <VisibilityMode>AlwaysVisible</VisibilityMode>
  </AddIn>
</RevitAddIns>
"@

$addinManifest | Out-File -Encoding UTF8 "$addinsDir\GapImporter.addin"

Write-Host "[OK] 已部署到: $addinsDir" -ForegroundColor Green
Write-Host "  - GapImporter.dll"
Write-Host "  - GapImporter.addin"

# ---------- 6. 完成 ----------
Write-Host ""
Write-Host "==================================================" -ForegroundColor Green
Write-Host "  全部完成!" -ForegroundColor Green
Write-Host "==================================================" -ForegroundColor Green
Write-Host ""
Write-Host "下一步:" -ForegroundColor Yellow
Write-Host "  1. 启动 Revit $revitVersion"
Write-Host "  2. 打开任意项目 (或新建)"
Write-Host "  3. 在外部命令 (或附加模块) 找到 '导入 GAP 模型'"
Write-Host "  4. 选择 GNA 导出的 model.json"
Write-Host ""
pause
