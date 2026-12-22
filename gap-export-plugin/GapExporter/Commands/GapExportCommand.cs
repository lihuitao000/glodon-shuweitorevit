using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using GapExporter.Models;
using GapExporter.Services;

namespace GapExporter.Commands
{
    /// <summary>
    /// GNA 端导出命令 - 将 GAP 模型导出为 Revit 可导入的 JSON + 几何文件
    /// 
    /// 在 GNA SDK 中的入口点 (伪代码):
    /// [ExportCommand(DisplayName = "导出为 Revit 格式")]
    /// public class GapExportCommand : ICommand
    /// {
    ///     public Result Execute(CommandData data)
    ///     {
    ///         // 选择导出路径
    ///         var path = SelectFolder("选择导出目录");
    ///         Exporter.Export(data.Document, path);
    ///         return Result.Succeeded;
    ///     }
    /// }
    /// </summary>
    public static class GapExporter
    {
        /// <summary>
        /// 执行导出主流程
        /// </summary>
        /// <param name="document">GNA 文档对象 (动态类型，避免编译依赖)</param>
        /// <param name="outputDir">输出目录</param>
        public static ExportResult Export(dynamic document, string outputDir)
        {
            var result = new ExportResult();
            var geometryExtractor = new GeometryExtractor();
            var parameterExtractor = new ParameterExtractor();

            try
            {
                Directory.CreateDirectory(outputDir);
                Directory.CreateDirectory(Path.Combine(outputDir, "geometries"));

                // 1. 构建导出文档
                var exportDoc = new ExportDocument
                {
                    ProjectName = "Exported from GNA",
                    SourceApp = "Glodon GNA"
                };

                // 2. 提取标高
                // var levels = FilterElement.ByCategory(document, Category.Level);
                // exportDoc.Levels = levels.Select(l => new ExportLevel
                // {
                //     Name = l.Name,
                //     Elevation = Convert.ToDouble(l.Parameters["标高"].Value)
                // }).ToList();

                // 3. 提取轴网
                // var grids = FilterElement.ByCategory(document, Category.Grid);
                // exportDoc.Grids = grids.Select(g => new ExportGrid
                // {
                //     Name = g.Name,
                //     Line = geometryExtractor.ExtractCurve(g)
                // }).ToList();

                // 4. 提取所有建筑元素
                // var elements = FilterElement.All(document);
                // foreach (var elem in elements)
                // {
                //     var exportElem = new ExportElement
                //     {
                //         Id = elem.Id.ToString(),
                //         Category = parameterExtractor.ExtractCategoryName(elem),
                //         TypeName = parameterExtractor.ExtractTypeName(elem),
                //         Parameters = parameterExtractor.ExtractParameters(elem),
                //         Geometry = geometryExtractor.ExtractMesh(elem)
                //     };
                //     exportDoc.Elements.Add(exportElem);
                // }

                // 5. 序列化为 JSON
                var jsonPath = Path.Combine(outputDir, "model.json");
                var settings = new JsonSerializerSettings
                {
                    Formatting = Formatting.Indented,
                    ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                    NullValueHandling = NullValueHandling.Ignore
                };
                File.WriteAllText(jsonPath, JsonConvert.SerializeObject(exportDoc, settings));

                result.Success = true;
                result.OutputPath = outputDir;
                result.ElementCount = exportDoc.Elements.Count;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }

            return result;
        }
    }

    public class ExportResult
    {
        public bool Success { get; set; }
        public string OutputPath { get; set; }
        public int ElementCount { get; set; }
        public string ErrorMessage { get; set; }
    }
}
