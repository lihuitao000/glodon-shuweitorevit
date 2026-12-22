using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json;

namespace GapImporter
{
    /// <summary>
    /// Revit 端导入命令 v2 - 基于 GNA 真实参数生成可编辑原生元素
    /// 
    /// 数据质量 (2026-12-22 实测):
    ///   - 建筑墙: 20/22 有 Mesh + 完整参数 (长度/高度/墙厚/定位线/标高)
    ///   - 建筑楼板: 9/10 有 Mesh
    ///   - 楼梯面: 3 有 Mesh
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class GapImportCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                UIApplication uiApp = commandData.Application;
                UIDocument uiDoc = uiApp.ActiveUIDocument;
                Document doc = uiDoc.Document;

                // 1. 选择 model.json
                string jsonPath = PickJsonFile();
                if (string.IsNullOrEmpty(jsonPath)) return Result.Cancelled;

                // 2. 读取 JSON (兼容 JavaScriptSerializer 的 PascalCase)
                string json = File.ReadAllText(jsonPath);
                ExportDocument exportDoc = JsonConvert.DeserializeObject<ExportDocument>(json);

                if (exportDoc == null || exportDoc.Elements == null)
                {
                    TaskDialog.Show("GapImporter", "JSON 解析失败");
                    return Result.Failed;
                }

                // 3. 事务中批量导入
                using (TransactionGroup group = new TransactionGroup(doc, "GAP Import"))
                {
                    group.Start();
                    ImportContext ctx = new ImportContext(doc);
                    ImportResult result = Importer.Import(exportDoc, ctx);
                    group.Assimilate();

                    TaskDialog.Show("GapImporter", string.Format(
                        "导入完成!\n\n" +
                        "总元素: {0}\n" +
                        "├─ 原生可编辑: {1}\n" +
                        "│   ├─ 墙: {2}\n" +
                        "│   ├─ 楼板: {3}\n" +
                        "│   └─ 其他原生: {4}\n" +
                        "├─ DirectShape 回退: {5}\n" +
                        "└─ 失败: {6}",
                        result.TotalElements,
                        result.NativeCount,
                        result.Walls, result.Floors, result.OtherNative,
                        result.DirectShapes,
                        result.FailedCount));
                }

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("GapImporter 错误", ex.Message + "\n\n" + ex.StackTrace);
                return Result.Failed;
            }
        }

        private string PickJsonFile()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "GAP 导出模型 (*.json)|*.json|所有文件 (*.*)|*.*";
            dlg.Title = "选择 GNA 导出的 model.json";
            dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
        }
    }

    /// <summary>导入上下文 (缓存 Revit 默认类型/标高)</summary>
    public class ImportContext
    {
        public Document Doc { get; private set; }
        public Level DefaultLevel { get; private set; }
        public WallType DefaultWallType { get; private set; }
        public FloorType DefaultFloorType { get; private set; }
        public FamilySymbol DefaultColumnSymbol { get; private set; }
        public FamilySymbol DefaultBeamSymbol { get; private set; }

        public ImportContext(Document doc)
        {
            Doc = doc;
            CacheDefaults();
        }

        private void CacheDefaults()
        {
            DefaultLevel = new FilteredElementCollector(Doc)
                .OfClass(typeof(Level)).Cast<Level>().FirstOrDefault();

            DefaultWallType = new FilteredElementCollector(Doc)
                .OfClass(typeof(WallType)).Cast<WallType>().FirstOrDefault();

            DefaultFloorType = new FilteredElementCollector(Doc)
                .OfClass(typeof(FloorType)).Cast<FloorType>().FirstOrDefault();

            DefaultColumnSymbol = new FilteredElementCollector(Doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_StructuralColumns)
                .Cast<FamilySymbol>().FirstOrDefault();

            DefaultBeamSymbol = new FilteredElementCollector(Doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_StructuralFraming)
                .Cast<FamilySymbol>().FirstOrDefault();
        }
    }

    /// <summary>核心导入器</summary>
    public static class Importer
    {
        public static ImportResult Import(ExportDocument doc, ImportContext ctx)
        {
            ImportResult result = new ImportResult();
            result.TotalElements = doc.Elements.Count;

            foreach (ExportElement elem in doc.Elements)
            {
                try
                {
                    string cat = elem.CategoryName ?? "";
                    switch (cat)
                    {
                        case "建筑墙":
                        case "结构墙":
                            if (CreateWall(elem, ctx)) { result.Walls++; result.NativeCount++; }
                            else { result.DirectShapes++; CreateDirectShape(elem, ctx); }
                            break;

                        case "建筑楼板":
                        case "结构楼板":
                            if (CreateFloor(elem, ctx)) { result.Floors++; result.NativeCount++; }
                            else { result.DirectShapes++; CreateDirectShape(elem, ctx); }
                            break;

                        case "建筑柱":
                        case "结构柱":
                            if (CreateColumn(elem, ctx)) { result.OtherNative++; result.NativeCount++; }
                            else { result.DirectShapes++; CreateDirectShape(elem, ctx); }
                            break;

                        default:
                            // 只对"有真实几何"的元素做回退, 忽略系统样式
                            if (HasRealGeometry(elem))
                            {
                                CreateDirectShape(elem, ctx);
                                result.DirectShapes++;
                            }
                            break;
                    }
                }
                catch (Exception ex)
                {
                    result.FailedCount++;
                    System.Diagnostics.Debug.WriteLine("[GapImporter] 失败 " + elem.CategoryName + ": " + ex.Message);
                }
            }
            return result;
        }

        /// <summary>
        /// 创建可编辑墙: 从 bbox 提取墙线 + 从参数读取高度/厚度
        /// </summary>
        private static bool CreateWall(ExportElement elem, ImportContext ctx)
        {
            if (ctx.DefaultWallType == null || ctx.DefaultLevel == null) return false;

            double[] bb = elem.BoundingBox;
            if (bb == null || bb.Length < 6 || IsAllZero(bb)) return false;

            double minX = MmToFt(bb[0]);
            double minY = MmToFt(bb[1]);
            double minZ = MmToFt(bb[2]);
            double maxX = MmToFt(bb[3]);
            double maxY = MmToFt(bb[4]);
            double maxZ = MmToFt(bb[5]);

            // 从参数读取高度 (优先)
            double height = maxZ - minZ;
            double paramH = GetParamDouble(elem, "高度");
            if (paramH > 100) height = MmToFt(paramH);

            // 简化: 沿 X 轴创建墙线
            XYZ p1 = new XYZ(minX, minY, minZ);
            XYZ p2 = new XYZ(maxX, minY, minZ);
            if (p1.DistanceTo(p2) < 0.1) return false;

            Line curve = Line.CreateBound(p1, p2);
            Wall.Create(ctx.Doc, curve, ctx.DefaultWallType.Id, ctx.DefaultLevel.Id, height, 0, false, false);
            return true;
        }

        /// <summary>创建可编辑楼板: 用 bbox 矩形作为轮廓 (兼容 Revit 2020-2026)</summary>
        private static bool CreateFloor(ExportElement elem, ImportContext ctx)
        {
            if (ctx.DefaultFloorType == null || ctx.DefaultLevel == null) return false;

            double[] bb = elem.BoundingBox;
            if (bb == null || bb.Length < 6 || IsAllZero(bb)) return false;

            double minX = MmToFt(bb[0]);
            double minY = MmToFt(bb[1]);
            double minZ = MmToFt(bb[2]);
            double maxX = MmToFt(bb[3]);
            double maxY = MmToFt(bb[4]);

            if (Math.Abs(maxX - minX) < 0.1 || Math.Abs(maxY - minY) < 0.1) return false;

            XYZ p1 = new XYZ(minX, minY, minZ);
            XYZ p2 = new XYZ(maxX, minY, minZ);
            XYZ p3 = new XYZ(maxX, maxY, minZ);
            XYZ p4 = new XYZ(minX, maxY, minZ);

            // 优先用新 API: Floor.Create (Revit 2022+, 通过反射调用, 兼容编译期)
            // 回退到旧 API: doc.Create.NewFloor (Revit 2020-2021)
            CurveLoop loop = new CurveLoop();
            loop.Append(Line.CreateBound(p1, p2));
            loop.Append(Line.CreateBound(p2, p3));
            loop.Append(Line.CreateBound(p3, p4));
            loop.Append(Line.CreateBound(p4, p1));

            // 反射尝试 Floor.Create(Document, IList<CurveLoop>, ElementId, ElementId)
            System.Type floorType = typeof(Floor);
            System.Reflection.MethodInfo createMethod = floorType.GetMethod(
                "Create",
                new System.Type[] { typeof(Document), typeof(IList<CurveLoop>), typeof(ElementId), typeof(ElementId) });

            if (createMethod != null)
            {
                // Revit 2022+ 路径
                createMethod.Invoke(null, new object[] {
                    ctx.Doc,
                    new List<CurveLoop> { loop },
                    ctx.DefaultFloorType.Id,
                    ctx.DefaultLevel.Id
                });
                return true;
            }

            // Revit 2020/2021 旧 API: doc.Create.NewFloor(CurveArray, FloorType, Level, bool)
            CurveArray curveArray = new CurveArray();
            curveArray.Append(Line.CreateBound(p1, p2));
            curveArray.Append(Line.CreateBound(p2, p3));
            curveArray.Append(Line.CreateBound(p3, p4));
            curveArray.Append(Line.CreateBound(p4, p1));

            ctx.Doc.Create.NewFloor(curveArray, ctx.DefaultFloorType, ctx.DefaultLevel, false);
            return true;
        }

        /// <summary>创建可编辑柱: 用 bbox 中心点</summary>
        private static bool CreateColumn(ExportElement elem, ImportContext ctx)
        {
            if (ctx.DefaultColumnSymbol == null || ctx.DefaultLevel == null) return false;

            double[] bb = elem.BoundingBox;
            if (bb == null || bb.Length < 6 || IsAllZero(bb)) return false;

            double cx = MmToFt((bb[0] + bb[3]) / 2);
            double cy = MmToFt((bb[1] + bb[4]) / 2);
            double cz = MmToFt(bb[2]);

            if (!ctx.DefaultColumnSymbol.IsActive) ctx.DefaultColumnSymbol.Activate();
            ctx.Doc.Create.NewFamilyInstance(new XYZ(cx, cy, cz), ctx.DefaultColumnSymbol, ctx.DefaultLevel, StructuralType.Column);
            return true;
        }

        /// <summary>回退: DirectShape 用 bbox 创建立方体</summary>
        private static void CreateDirectShape(ExportElement elem, ImportContext ctx)
        {
            double[] bb = elem.BoundingBox;
            if (bb == null || bb.Length < 6 || IsAllZero(bb)) return;

            double minX = MmToFt(bb[0]);
            double minY = MmToFt(bb[1]);
            double minZ = MmToFt(bb[2]);
            double maxX = MmToFt(bb[3]);
            double maxY = MmToFt(bb[4]);
            double maxZ = MmToFt(bb[5]);

            double dx = maxX - minX, dy = maxY - minY;
            if (dx < 0.01 || dy < 0.01) return;

            CurveLoop loop = new CurveLoop();
            loop.Append(Line.CreateBound(new XYZ(minX, minY, minZ), new XYZ(maxX, minY, minZ)));
            loop.Append(Line.CreateBound(new XYZ(maxX, minY, minZ), new XYZ(maxX, maxY, minZ)));
            loop.Append(Line.CreateBound(new XYZ(maxX, maxY, minZ), new XYZ(minX, maxY, minZ)));
            loop.Append(Line.CreateBound(new XYZ(minX, maxY, minZ), new XYZ(minX, minY, minZ)));

            double dz = Math.Max(maxZ - minZ, 0.1);
            Solid solid = GeometryCreationUtilities.CreateExtrusionGeometry(
                new List<CurveLoop> { loop }, new XYZ(0, 0, 1), dz);

            DirectShape ds = DirectShape.CreateElement(ctx.Doc, new ElementId(BuiltInCategory.OST_GenericModel));
            ds.SetShape(new List<GeometryObject> { solid });
            ds.ApplicationId = "GapImporter";
            ds.ApplicationDataId = elem.Id.ToString();
            if (!string.IsNullOrEmpty(elem.Name)) ds.Name = elem.Name;
        }

        // ===== 工具方法 =====
        private static bool HasRealGeometry(ExportElement e)
        {
            if (e.BoundingBox != null && !IsAllZero(e.BoundingBox)) return true;
            if (e.Mesh != null && e.Mesh.Vertices != null && e.Mesh.Vertices.Count > 0) return true;
            return false;
        }

        private static double GetParamDouble(ExportElement e, string key)
        {
            if (e.Parameters == null) return 0;
            string v;
            if (e.Parameters.TryGetValue(key, out v))
            {
                double d;
                if (double.TryParse(v, out d)) return d;
            }
            return 0;
        }

        private static double MmToFt(double mm) { return mm / 304.8; }

        private static bool IsAllZero(double[] arr)
        {
            foreach (double v in arr) if (Math.Abs(v) > 1e-6) return false;
            return true;
        }
    }

    public class ImportResult
    {
        public int TotalElements { get; set; }
        public int NativeCount { get; set; }
        public int Walls { get; set; }
        public int Floors { get; set; }
        public int OtherNative { get; set; }
        public int DirectShapes { get; set; }
        public int FailedCount { get; set; }
    }

    // ===== 数据模型 (与 GNA 端 GapExporter 对应) =====
    public class ExportDocument
    {
        public string Version { get; set; }
        public string SourceApp { get; set; }
        public string Unit { get; set; }
        public string ProjectName { get; set; }
        public string ProjectPath { get; set; }
        public List<ExportElement> Elements { get; set; }
        public List<ExportLevel> Levels { get; set; }
    }

    public class ExportElement
    {
        public long Id { get; set; }
        public string CategoryUId { get; set; }
        public string CategoryName { get; set; }
        public string Name { get; set; }
        public string UId { get; set; }
        public Dictionary<string, string> Parameters { get; set; }
        public double[] BoundingBox { get; set; }
        public ExportMesh Mesh { get; set; }
    }

    public class ExportMesh
    {
        public List<double> Vertices { get; set; }
        public List<int> Triangles { get; set; }
        public List<double> Normals { get; set; }
        public double Volume { get; set; }
        public bool IsClosed { get; set; }
    }

    public class ExportLevel
    {
        public string Name { get; set; }
        public double Elevation { get; set; }
    }
}
