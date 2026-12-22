# GAP → Revit 转换方案架构设计

## 1. GAP 文件格式逆向分析结果

### 1.1 容器结构
```
李会涛-建筑-1117test.gap (7-zip archive)
└── UUID/                              # 项目ID目录
    ├── meta.json                      # 版本信息 (gapVersion:0.52.0000.3000)
    ├── dataset.json                   # 数据集元信息
    ├── payload.json                   # 资源引用
    ├── rawdata.json                   # 原始数据索引
    └── asset/
        ├── asset.json                 # 资源指针
        ├── dbc6c4a0-...               # 177MB ZIP → 1476个文件
        │   ├── 0-99                   # PNG 材质贴图
        │   ├── 100-104                # JSON 配置
        │   ├── 42                     # XML 标注样式
        │   ├── 43,45,47,... (147个)   # 构件包 ZIP
        │   └── 105+                   # JPG 预览图
        └── f6461d8d-.../             # 嵌套 7z 几何数据
```

### 1.2 构件包结构 (Part ZIP)
```
Part_XX.zip
├── Model/
│   ├── main.gdb                       # GACM 头 (专有二进制格式)
│   ├── main.elr                       # JSON: [{"i": elementId, "s": [...]}, ...]
│   ├── GcmpObject.gdb                 # 4.3MB 几何对象库 (专有二进制)
│   ├── UserObject-0.gdb               # 用户对象库 (专有二进制)
│   ├── gcmp_skeleton_data_v02.db3     # ★ SQLite 3 骨架索引表
│   └── objects.meta                   # 元数据
├── Material/                          # 材质
└── CustomData/FamilyParameters.xml   # 族参数
```

### 1.3 SQLite 骨架表 (可直接读取)
```sql
-- 元素表
CREATE TABLE Element (
    Id INTEGER,                    -- 元素唯一ID (与 main.elr 中的 "i" 对应)
    ElementParameters BLOB,        -- 元素参数 (二进制)
    Status BLOB,                   -- 状态 (二进制)
    ClassGuid BLOB(16)             -- 类GUID，标识元素类别 (墙/柱/板等)
);

-- 模型几何引用
CREATE TABLE ElementModelShapeRef (
    Id INTEGER,                    -- 元素ID
    DataFileId INTEGER,            -- 0=GcmpObject.gdb, 1=UserObject-0.gdb
    Offset INTEGER,                -- 在GDB文件中的偏移
    Length INTEGER                 -- 数据长度
);

-- 基本信息引用
CREATE TABLE BasicInformationRef (
    Id INTEGER,
    DataFileId INTEGER,
    Offset INTEGER,
    Length INTEGER
);

-- 数据文件
CREATE TABLE DataFile (
    Id INTEGER,
    FileRelPath BLOB               -- "GcmpObject.gdb" 或 "UserObject-0.gdb"
);
```

### 1.4 元素类别识别 (ClassGuid → 类别映射)
| ClassGuid (前8字节, 小端) | 可能类别 | 验证方法 |
|---|---|---|
| d3e4ae715e2e0c4d | 建筑墙? | 在GNA中打开GAP确认 |
| 0b131faa2371ec4a | 建筑柱? | 同上 |
| a3269c72437e6e43 | 楼板? | 同上 |
| 8383361df340594b | 门/窗? | 同上 |

→ **完整映射表需在 GNA SDK 环境下通过 `FilterElement` + `Element.Category.Name` 获取**

---

## 2. GAP → Revit 转换策略对比

### 方案 A: 纯二进制逆向解析 (❌ 不推荐)
| 维度 | 评估 |
|---|---|
| 可行性 | GDB 格式专有且未公开，风险极高 |
| 工作量 | 估计 2-3 个月逆向 + 调优 |
| 稳定性 | 版本兼容性差 (gapVersion 变化可能失效) |
| 几何精度 | 未知 |

### 方案 B: GNA SDK → 插件导出 → Revit 导入 (✅ 推荐)
| 维度 | 评估 |
|---|---|
| 可行性 | ✅ 官方 SDK，有 FilterElement / QueryGeometry API |
| 工作量 | 2 周左右 |
| 稳定性 | 官方维护，版本升级有保障 |
| 几何精度 | 完整保留 GNA 原生几何 |

### 方案 C: GNA 导出 IFC → IfcOpenShell → Revit (备选)
| 维度 | 评估 |
|---|---|
| 可行性 | ✅ 间接路径，IFC 标准格式 |
| 工作量 | 3 周左右 |
| 稳定性 | 依赖 IFC 导出质量 |
| 几何精度 | 可能丢失部分参数化信息 |

---

## 3. 推荐方案: B 端插件架构

### 3.1 整体架构图
```
┌─────────────────────────────────────────────────────────────────┐
│                    转换管道 Pipeline                             │
│                                                                 │
│  ┌──────────┐    ┌─────────────┐    ┌──────────┐               │
│  │ GAP 文件  │───▶│ GNA 插件     │───▶│ JSON 中间 │               │
│  │          │    │ (GNA SDK)   │    │ + STEP    │               │
│  └──────────┘    └─────────────┘    └─────┬────┘               │
│                                            │                    │
│                    ┌───────────────────────┘                    │
│                    ▼                                            │
│            ┌──────────────┐    ┌──────────────┐                │
│            │ Revit 插件    │───▶│ Revit 原生   │                │
│            │ (Revit API)  │    │ 元素         │                │
│            └──────────────┘    └──────────────┘                │
└─────────────────────────────────────────────────────────────────┘
```

### 3.2 GNA 端插件 (输出端)

**功能**: 在 GNA 中加载 GAP 模型，遍历所有元素，导出为中间格式

```csharp
// 伪代码 - GNA SDK 插件
public class GapExportCommand : ICommand
{
    public void Execute()
    {
        // 1. 获取当前文档
        var doc = Document.Current;
        
        // 2. 过滤所有可导出元素
        var elements = FilterElement.All(
            Category.All.Except(new[] { Category.Grid, Category.Level })
        );
        
        // 3. 遍历导出
        var exportList = new List<ExportElement>();
        foreach (var elem in elements)
        {
            // 3.1 获取基本属性
            var info = new ExportElement
            {
                Id = elem.Id,
                Category = elem.Category.Name,      // "建筑墙" / "建筑柱" / ...
                ClassGuid = elem.ClassGuid,
                Parameters = elem.GetAllParameters()  // 字典
            };
            
            // 3.2 获取几何 (关键!)
            var geometry = QueryGeometry.GetSolid(elem);
            info.Geometry = geometry.ToStep();   // 或序列化三角网格
            
            exportList.Add(info);
        }
        
        // 4. 输出中间文件
        JsonSerializer.SerializeToFile("output.json", exportList);
    }
}
```

**输出格式 (中间 JSON)**:
```json
{
    "version": "1.0",
    "sourceApp": "Glodon GNA 0.52.0000.3000",
    "unit": "millimeter",
    "elements": [
        {
            "id": "18014123631576005",
            "category": "建筑墙",
            "classGuid": "d3e4ae715e2e0c4db66977d86f5ff364",
            "parameters": {
                "厚度": "200",
                "高度": "3000",
                "材质": "加气混凝土砌块"
            },
            "geometry": {
                "type": "brep",           // brep | mesh | curve
                "stepFile": "geometries/element_1.step"
            }
        }
    ]
}
```

### 3.3 Revit 端插件 (导入端)

**功能**: 读取中间格式，创建 Revit 原生元素

#### 策略分层:
```
优先级 1: 识别参数化轮廓 → 创建 Revit 原生 Wall/Floor/Column
优先级 2: 导入三角网格 → TessellatedShapeBuilder → DirectShape (OST_GenericModel)
优先级 3: 导入 STEP B-Rep → BRepBuilder → DirectShape
```

#### 核心转换映射表:

| GNA Category | Revit BuiltInCategory | Revit API | 可编辑? |
|---|---|---|---|
| 建筑墙 | OST_Walls | Wall.Create | ✅ |
| 建筑柱 | OST_Columns | FamilyInstance | ✅ |
| 结构柱 | OST_StructuralColumns | FamilyInstance | ✅ |
| 梁 | OST_StructuralFraming | FamilyInstance | ✅ |
| 楼板 | OST_Floors | Floor.Create | ✅ |
| 屋顶 | OST_Roofs | FootPrintRoof | ✅ |
| 门 | OST_Doors | FamilyInstance | ✅ |
| 窗 | OST_Windows | FamilyInstance | ✅ |
| 楼梯 | OST_Stairs | Stairs.Create | ✅ |
| 轴网 | OST_Grids | Grid.Create | ✅ |
| 标高 | OST_Levels | Level.Create | ✅ |
| 栏杆 | OST_Railings | Railing.Create | ✅ |
| 散水/雨棚/沟槽 | OST_GenericModel | DirectShape | ❌ |
| 自定义构件 | OST_GenericModel | DirectShape | ❌ |

#### Revit 插件核心代码架构:
```csharp
public class GapImportCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData cmdData, ref string msg, ElementSet elems)
    {
        var doc = cmdData.Application.ActiveUIDocument.Document;
        
        // 选择中间 JSON 文件
        var path = PathSelector.PickFile("选择导出的 JSON 文件");
        var data = JsonSerializer.Deserialize<ExportData>(File.ReadAllText(path));
        
        using (TransactionGroup group = new TransactionGroup(doc, "GAP Import"))
        {
            group.Start();
            
            // 按类别分组
            var byCategory = data.Elements.GroupBy(e => e.Category);
            
            foreach (var group in byCategory)
            {
                using (Transaction tx = new Transaction(doc, $"Create {group.Key}"))
                {
                    tx.Start();
                    
                    switch (group.Key)
                    {
                        case "建筑墙":
                            CreateWalls(doc, group);
                            break;
                        case "楼板":
                            CreateFloors(doc, group);
                            break;
                        case "建筑柱":
                        case "结构柱":
                            CreateColumns(doc, group);
                            break;
                        default:
                            CreateDirectShapes(doc, group);  // Fallback
                            break;
                    }
                    
                    tx.Commit();
                }
            }
            
            group.Assimilate();
        }
        
        return Result.Succeeded;
    }
}
```

#### DirectShape 回退路径 (最通用):
```csharp
// 从 JSON 中读取三角网格 → TessellatedShapeBuilder → DirectShape
Solid solid = BuildSolidFromMesh(data.Geometry.Mesh);
DirectShape ds = DirectShape.CreateElement(doc, BuiltInCategory.OST_GenericModel);
ds.SetShape(new List<GeometryObject> { solid });
ds.ApplicationId = "GAP-Importer-1.0";
ds.ApplicationDataId = data.SourcePath;
```

---

## 4. 技术实现清单

### 4.1 依赖项
| 组件 | 版本 | 用途 |
|---|---|---|
| GNA SDK | 260630 | 插件开发 |
| Revit API | 2026 (26.4.0.0) | 插件开发 |
| .NET Framework | 4.7+ | 目标框架 |
| IfcOpenShell (备选) | 0.7.0 | IFC 解析 |

### 4.2 开发环境
```
Windows 10/11
Visual Studio 2022
广联达数维 GNA (安装 + SDK)
Autodesk Revit 2026
```

### 4.3 关键 API 参考

**GNA SDK**:
- `Document.Current` - 获取当前文档
- `FilterElement.All(category)` - 按类别过滤元素
- `element.Id`, `element.Category`, `element.Parameters` - 元素属性
- `QueryGeometry.GetSolid(element)` - 获取实体几何
- `QueryGeometry.GetFaces(element)` - 获取面

**Revit API 2026**:
- `Transaction` / `TransactionGroup` - 事务管理
- `UnitUtils.ConvertToInternalUnits(meters, UnitTypeId.Meters)` - 单位转换
- `Wall.Create(doc, curve, typeId, levelId, height, offset, flip, structural)`
- `Floor.Create(doc, curveLoops, typeId, levelId)`
- `DirectShape.CreateElement(doc, categoryId)` + `SetShape()`
- `TessellatedShapeBuilder` - 网格 → Solid/Mesh 转换

### 4.4 交付物清单
```
gap-export-plugin/          # GNA 端插件
├── GapExport.sln
├── src/GapExport.csproj
├── src/Commands/GapExportCommand.cs
├── src/Services/GeometryExtractor.cs
├── src/Services/ParameterExtractor.cs
└── manifest/GapExport.addin

gap-import-plugin/          # Revit 端插件
├── GapImport.sln
├── src/GapImport.csproj
├── src/Commands/GapImportCommand.cs
├── src/Services/ElementMapper.cs
├── src/Services/DirectShapeBuilder.cs
├── src/Services/NativeElementCreator.cs
└── manifest/GapImport.addin

test/
├── 样例模型验证说明.md
└── 转换质量评估清单.md
```

---

## 5. 验证计划

### 5.1 测试用例 (基于 李会涛-建筑-1117test.gap)
1. **完整性测试**: GNA 中元素数量 == 转换后 Revit 中元素数量
2. **几何精度测试**: 墙体尺寸、楼板厚度、柱截面尺寸误差 < 1mm
3. **类别映射测试**: 所有 ClassGuid 都能映射到正确的 Revit Category
4. **参数保留测试**: 主要参数 (厚度、高度、材质) 完整保留
5. **可编辑性测试**: 创建的 Wall/Floor/Column 能否在 Revit 中编辑

### 5.2 质量度量
| 指标 | 目标值 |
|---|---|
| 元素转换成功率 | ≥ 95% |
| 几何尺寸误差 | ≤ 1 mm |
| 参数保留率 | ≥ 80% |
| 可编辑元素占比 | ≥ 50% |

---

## 6. 风险与降级方案

| 风险 | 概率 | 影响 | 降级方案 |
|---|---|---|---|
| GNA SDK 版本不兼容 | 中 | 无法加载插件 | 锁定 SDK 版本，版本检测 |
| GDB 二进制几何无法序列化 | 低 | 丢失几何 | 改用 IFC 导出路径 (方案C) |
| Revit 原生元素创建失败 | 中 | 元素不可编辑 | 回退 DirectShape 路径 |
| 大模型性能问题 | 中 | 卡顿/崩溃 | 分批处理 + 进度条 |
| 单位/坐标系差异 | 中 | 位置偏移 | 严格坐标变换 + 校验 |
