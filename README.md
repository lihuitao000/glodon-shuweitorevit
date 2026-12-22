# GNA → Revit 可编辑模型转换工具

广联达数维 GAP 模型 → Autodesk Revit 原生可编辑元素 的完整工具链。

**支持 Revit 2020 / 2021 / 2022 / 2023 / 2024 / 2025 / 2026 全系列**

## 架构

```
┌─────────────┐    GAP.json     ┌──────────────┐   Wall.Create   ┌─────────┐
│  GNA 端插件  │ ───────────────▶│  Revit 端插件  │ ──────────────▶ │ Revit   │
│ GapExporter  │  (含几何+参数)   │ GapImporter   │  Floor.Create  │ 可编辑   │
└─────────────┘                  └──────────────┘                 └─────────┘
```

## 目录结构

```
shuwei-gnatorevit/
├── gap-export-plugin/          # GNA 端导出插件 (已部署到 GNA)
│   ├── GapExporter.csproj
│   ├── GapExportCommand.cs     # 主命令 (CustomExporter 提取真实几何)
│   ├── ExportModels.cs         # 数据模型
│   └── JsonExporter.cs
│
├── gap-import-plugin/          # Revit 端导入插件 (需在 Revit 机器编译)
│   ├── GapImporter.csproj
│   ├── GapImportCommand.cs     # 主命令 (Wall.Create / Floor.Create)
│   ├── 编译并部署.ps1           # 一键编译+部署脚本
│   └── GapImporter.addin       # 插件清单模板
│
├── sample/                     # 用户用 GNA 导出的真实模型 JSON
└── docs/                       # 架构设计文档
```

## 使用流程

### 第 1 步：在 GNA 中导出模型（已完成）
- GapExporter 已部署到 `E:\Program Files\Glodon\GARCH\ExternalAddins\`
- 在 GNA 中运行"导出 GAP 模型"命令
- 输出到桌面 `GapExports\<项目名>_<时间戳>\model.json`

**实测数据质量（2026-12-22）：**
| 元素 | 有几何 | 有完整参数 |
|---|---|---|
| 建筑墙 | 20/22 | ✅ 长度/高度/墙厚/定位线 |
| 建筑楼板 | 9/10 | ✅ |
| 楼梯面 | 3/3 | ✅ |

### 第 2 步：在装有 Revit 2026 的电脑上编译部署

1. 把整个 `gap-import-plugin/` 目录复制到 Revit 电脑
2. 右键 `编译并部署.ps1` → "用 PowerShell 运行"
3. 脚本自动：
   - 检测 Revit 安装路径
   - 检测 MSBuild
   - 编译 GapImporter.dll
   - 部署到 `%AppData%\Autodesk\Revit\Addins\2026\`

### 第 3 步：在 Revit 中导入

1. 启动 Revit 2026，打开任意项目
2. 附加模块 → 外部命令 → "导入 GAP 模型"
3. 选择 GNA 导出的 model.json
4. 自动生成：
   - 建筑墙 → `Wall.Create`（可编辑）
   - 建筑楼板 → `Floor.Create`（可编辑）
   - 柱 → `NewFamilyInstance`（可编辑）
   - 其他 → `DirectShape`（回退，显示但不可编辑）

## 手动安装（如果脚本失败）

```
1. 修改 GapImporter.csproj 中的 RevitAPI.dll HintPath 指向你的 Revit 安装目录
2. 用 MSBuild 编译:
   MSBuild GapImporter.csproj /p:Configuration=Release /p:Platform=x64
3. 把以下文件复制到 %AppData%\Autodesk\Revit\Addins\2026\
   - GapImporter.dll
   - GapImporter.pdb (可选)
   - GapImporter.addin (清单, 修改 Assembly 路径为绝对路径)
```

## 技术要点

- **GNA 几何提取**: 用 `CustomExporter + IExportContext` 遍历 `GraphicsBody.ToMesh(0.5mm, 0.5rad, false)`
- **Revit 原生元素**: 用 `Wall.Create(doc, curve, wallTypeId, levelId, height, offset, flip, structural)`
- **跨版本兼容**: 编译时引用 Revit 2020 API, 运行时通过反射检测 `Floor.Create` 新 API (2022+) 自动回退到 `doc.Create.NewFloor` (2020-2021)
- **单位转换**: GNA 毫米 → Revit 英尺 (`/ 304.8`)
- **C# 版本**: net472 + C# 5 兼容代码（GNA 自带编译器版本低）

## 已知限制

1. **门/窗**：当前用 DirectShape 回退，需要宿主墙才能生成原生 FamilyInstance
2. **标高提取**：Levels 数组仍为空，需后续从标高元素单独提取
3. **栏杆/楼梯**：几何未提取，需补充 CustomExporter 的节点处理

## 版本

- v1.0 (2026-12-22): 首次发布，支持墙/楼板/柱的可编辑导入
