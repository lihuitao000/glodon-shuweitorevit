using System;
using System.Collections.Generic;
using System.IO;
using Glodon.Gap.DB;
using Glodon.Gap.UI;

namespace GapExporter
{
    /// <summary>
    /// GNA 端导出命令 v2: 使用 CustomExporter + IExportContext 提取真实几何
    /// </summary>
    public class GapExportCommand : IExternalCommand
    {
        public Result Execute(UIDocument uiDocument)
        {
            try
            {
                if (uiDocument == null || uiDocument.Document == null)
                {
                    MessageBoard.Show("请先打开一个 GAP 文档", "GapExporter");
                    return Result.Failed;
                }

                Document doc = uiDocument.Document;
                string projectName = doc.Title;
                string projectPath = doc.PathName;

                string outputDir = PickOutputDirectory(projectName);
                if (string.IsNullOrEmpty(outputDir))
                {
                    return Result.Cancelled;
                }
                Directory.CreateDirectory(outputDir);

                ExportDocument exportDoc = new ExportDocument();
                exportDoc.ProjectName = projectName;
                exportDoc.ProjectPath = projectPath;

                // 1) 提取所有元素的元数据 (类别/参数/包围盒)
                ExtractElementMetadata(doc, exportDoc);

                // 2) 用 CustomExporter 提取几何
                GeometryExtractionContext ctx = new GeometryExtractionContext(exportDoc);
                CustomExporter exporter = CustomExporter.Create(doc, ctx);
                exporter.IncludeGeometry = true;

                // 找到当前模型视图, 或新建一个 3D 视图
                ModelView view = GetOrCreate3DView(doc);
                if (view != null)
                {
                    exporter.Export(view);
                }

                // 3) 写出 JSON
                string jsonPath = Path.Combine(outputDir, "model.json");
                JsonExporter.Write(exportDoc, jsonPath);

                string msg = "导出完成!\n\n"
                    + "项目: " + projectName + "\n"
                    + "元素数: " + exportDoc.Elements.Count + "\n"
                    + "含几何的元素: " + ctx.ElementWithGeometryCount + "\n"
                    + "标高数: " + exportDoc.Levels.Count + "\n"
                    + "输出: " + jsonPath;
                MessageBoard.Show(msg, "GapExporter");

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                MessageBoard.Show("导出失败: " + ex.Message + "\n" + ex.StackTrace, "GapExporter");
                return Result.Failed;
            }
        }

        private void ExtractElementMetadata(Document doc, ExportDocument exportDoc)
        {
            ElementCollector collector = new ElementCollector(doc);
            collector = collector.WhereElementIsNotElementType();

            IList<Element> elements = collector.ToElements();
            if (elements == null) return;

            foreach (Element elem in elements)
            {
                if (elem == null) continue;
                try
                {
                    ExportElement exportElem = new ExportElement();
                    exportElem.Id = elem.Id.Int64Value;
                    exportElem.Name = elem.Name;

                    Category cat = elem.Category;
                    if (cat != null)
                    {
                        exportElem.CategoryName = cat.Name;
                        if (cat.UId != null)
                        {
                            exportElem.CategoryUId = cat.UId.ToString();
                        }
                    }

                    UniIdentity uid = elem.UId;
                    if (uid != null)
                    {
                        exportElem.UId = uid.ToString();
                    }

                    // 提取参数
                    ExtractParameters(elem, exportElem);

                    // 包围盒 (用 GetBoundingBox(ElementId) 重载)
                    try
                    {
                        BoundingBox3d bb = elem.GetBoundingBox(elem.Id);
                        if (bb != null && !bb.IsEmpty)
                        {
                            exportElem.BoundingBox = new double[]
                            {
                                bb.Min.X, bb.Min.Y, bb.Min.Z,
                                bb.Max.X, bb.Max.Y, bb.Max.Z
                            };
                        }
                    }
                    catch { }

                    exportDoc.Elements.Add(exportElem);
                }
                catch (Exception exElem)
                {
                    System.Diagnostics.Debug.WriteLine("[GapExporter] 元素元数据提取失败: " + exElem.Message);
                }
            }
        }

        private void ExtractParameters(Element elem, ExportElement exportElem)
        {
            try
            {
                IList<Parameter> pars = elem.GetParameters();
                if (pars == null) return;

                foreach (Parameter p in pars)
                {
                    if (p == null) continue;
                    string name = p.Name;  // Parameter.Name 是直接属性
                    if (string.IsNullOrEmpty(name)) continue;

                    string valueStr = ParameterValueToString(p);
                    if (!string.IsNullOrEmpty(valueStr))
                    {
                        exportElem.Parameters[name] = valueStr;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[GapExporter] 参数提取失败: " + ex.Message);
            }
        }

        private string ParameterValueToString(Parameter p)
        {
            try
            {
                switch (p.StorageType)
                {
                    case StorageType.Double:
                        return p.AsDouble().ToString("0.###");
                    case StorageType.Integer:
                        return p.AsInteger().ToString();
                    case StorageType.String:
                        return p.AsString();
                    case StorageType.ElementId:
                        ElementId eid = p.AsElementId();
                        if (eid != null) return eid.Int64Value.ToString();
                        return null;
                    case StorageType.Bool:
                        return p.AsBool().ToString();
                    default:
                        return null;
                }
            }
            catch
            {
                return null;
            }
        }

        private ModelView GetOrCreate3DView(Document doc)
        {
            try
            {
                // 先找一个现有的 3D 视图
                ElementCollector viewCollector = new ElementCollector(doc);
                viewCollector = viewCollector.OfClass(typeof(View3D));
                IList<Element> views = viewCollector.ToElements();
                if (views != null && views.Count > 0)
                {
                    return views[0] as ModelView;
                }

                // 没有就新建一个等轴测视图
                return View3D.CreateIsometric(doc);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[GapExporter] 创建视图失败: " + ex.Message);
                return null;
            }
        }

        private string PickOutputDirectory(string projectName)
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string safeName = string.IsNullOrEmpty(projectName) ? "export" : projectName;
            char[] invalidChars = Path.GetInvalidFileNameChars();
            foreach (char c in invalidChars)
            {
                safeName = safeName.Replace(c, '_');
            }
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            return Path.Combine(desktop, "GapExports", safeName + "_" + timestamp);
        }
    }

    /// <summary>
    /// CustomExporter 上下文 - 遍历模型几何节点, 提取三角网格
    /// </summary>
    public class GeometryExtractionContext : IExportContext
    {
        private readonly ExportDocument _doc;
        private readonly Dictionary<long, ExportElement> _elemLookup;
        private long _currentElementId;
        private ExportElement _currentExportElem;
        private ExportMesh _currentMesh;

        public int ElementWithGeometryCount { get; private set; }

        public GeometryExtractionContext(ExportDocument doc)
        {
            _doc = doc;
            _elemLookup = new Dictionary<long, ExportElement>();
            foreach (ExportElement e in doc.Elements)
            {
                _elemLookup[e.Id] = e;
            }
            _currentElementId = -1;
        }

        public bool Start()
        {
            return true;
        }

        public void Finish()
        {
        }

        public ExportAction OnElementBegin(ElementId elementId)
        {
            long id = elementId.Int64Value;
            _currentElementId = id;
            _elemLookup.TryGetValue(id, out _currentExportElem);
            _currentMesh = null;
            return ExportAction.Proceed;
        }

        public void OnElementEnd(ElementId elementId)
        {
            // 保存当前元素的 mesh
            if (_currentExportElem != null && _currentMesh != null)
            {
                _currentExportElem.Mesh = _currentMesh;
                ElementWithGeometryCount++;
            }
            _currentElementId = -1;
            _currentExportElem = null;
            _currentMesh = null;
        }

        public ExportAction OnModelViewBegin(ModelViewNode node)
        {
            return ExportAction.Proceed;
        }

        public void OnModelViewEnd(ModelViewNode node)
        {
        }

        public ExportAction OnBodyBegin(BodyNode node)
        {
            // 从 BodyNode 获取 GraphicsBody, 用 ToMesh() 直接转 Mesh
            try
            {
                GraphicsBody gBody = node.GraphicsBody;
                if (gBody != null)
                {
                    // GraphicsBody.ToMesh(distanceTolerance毫米, angleTolerance弧度, includeUV)
                    Mesh mesh = gBody.ToMesh(0.5, 0.5, false);
                    if (mesh != null)
                    {
                        AppendMesh(mesh);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[GapExporter] OnBodyBegin 失败: " + ex.Message);
            }
            return ExportAction.Proceed;
        }

        public void OnBodyEnd(BodyNode node)
        {
        }

        public void OnBodyPolyMesh(BodyPolyMesh node)
        {
            // 已经有三角网格的形体, 直接提取
            try
            {
                Mesh mesh = node.Mesh;
                if (mesh != null)
                {
                    AppendMesh(mesh);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[GapExporter] OnBodyPolyMesh 失败: " + ex.Message);
            }
        }

        public ExportAction OnFaceBegin(FaceNode node)
        {
            return ExportAction.Proceed;
        }

        public void OnFaceEnd(FaceNode node)
        {
        }

        public void OnFacePolyMesh(FacePolyMesh node)
        {
            // 单个面的三角化
            try
            {
                Mesh mesh = node.Mesh;
                if (mesh != null)
                {
                    AppendMesh(mesh);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[GapExporter] OnFacePolyMesh 失败: " + ex.Message);
            }
        }

        public ExportAction OnEdgeBegin(EdgeNode node)
        {
            return ExportAction.Skip;
        }

        public void OnEdgeEnd(EdgeNode node)
        {
        }

        public ExportAction OnCurveBegin(CurveNode node)
        {
            return ExportAction.Skip;
        }

        public void OnCurveEnd(CurveNode node)
        {
        }

        public ExportAction OnPolyCurveBegin(PolyCurveNode node)
        {
            return ExportAction.Skip;
        }

        public void OnPolyCurveEnd(PolyCurveNode node)
        {
        }

        public ExportAction OnLinkBegin(LinkNode node)
        {
            return ExportAction.Proceed;
        }

        public void OnLinkEnd(LinkNode node)
        {
        }

        public ExportAction OnLinkReferenceBegin(LinkReferenceNode node)
        {
            return ExportAction.Proceed;
        }

        public void OnLinkReferenceEnd(LinkReferenceNode node)
        {
        }

        public ExportAction OnReferenceBegin(ReferenceNode node)
        {
            return ExportAction.Skip;
        }

        public void OnReferenceEnd(ReferenceNode node)
        {
        }

        public ExportAction OnRichTextBegin(RichTextNode node)
        {
            return ExportAction.Skip;
        }

        public void OnRichTextEnd(RichTextNode node)
        {
        }

        public ExportAction OnTextBegin(TextNode node)
        {
            return ExportAction.Skip;
        }

        public void OnTextEnd(TextNode node)
        {
        }

        /// <summary>
        /// 把 GNA Mesh 数据追加到当前 ExportMesh
        /// </summary>
        private void AppendMesh(Mesh mesh)
        {
            if (_currentExportElem == null) return;

            if (_currentMesh == null)
            {
                _currentMesh = new ExportMesh();
            }

            try
            {
                IList<Vector3d> verts = mesh.GetVertices();
                if (verts == null || verts.Count == 0) return;

                int offset = _currentMesh.Vertices.Count / 3; // 当前已有的顶点数 (因为每个顶点3个double)

                // 顶点 (毫米)
                foreach (Vector3d v in verts)
                {
                    _currentMesh.Vertices.Add(v.X);
                    _currentMesh.Vertices.Add(v.Y);
                    _currentMesh.Vertices.Add(v.Z);
                }

                // 三角形索引
                TriangleIndices tri = mesh.GetTriangleIndices();
                if (tri != null && tri.VertexIndices != null)
                {
                    foreach (int idx in tri.VertexIndices)
                    {
                        _currentMesh.Triangles.Add(idx + offset);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[GapExporter] AppendMesh 失败: " + ex.Message);
            }
        }
    }
}
