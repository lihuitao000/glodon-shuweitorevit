using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using GapImporter.Models;
using GapImporter.Services;

namespace GapImporter.Commands
{
    /// <summary>
    /// Revit 端导入命令
    /// 
    /// 在 Revit API 中的入口点:
    /// [Transaction(TransactionMode.Manual)]
    /// public class GapImportCommand : IExternalCommand
    /// {
    ///     public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    ///     {
    ///         var uiDoc = commandData.Application.ActiveUIDocument;
    ///         var doc = uiDoc.Document;
    ///         
    ///         // 选择 JSON 文件
    ///         var jsonPath = SelectJsonFile();
    ///         var exportDoc = JsonConvert.DeserializeObject<ExportDocument>(File.ReadAllText(jsonPath));
    ///         
    ///         using (TransactionGroup group = new TransactionGroup(doc, "Import GAP Model"))
    ///         {
    ///             group.Start();
    ///             
    ///             using (Transaction tx = new Transaction(doc, "Create Elements"))
    ///             {
    ///                 tx.Start();
    ///                 var result = NativeElementCreator.CreateElements(exportDoc.Elements, doc);
    ///                 tx.Commit();
    ///                 
    ///                 TaskDialog.Show("Import Complete", 
    ///                     $"成功: {result.SuccessCount}\n失败: {result.FailedCount}\n" +
    ///                     $"墙:{result.Walls} 楼板:{result.Floors} 柱:{result.Columns} 梁:{result.Beams}\n" +
    ///                     $"DirectShape:{result.DirectShapes}");
    ///             }
    ///             
    ///             group.Assimilate();
    ///         }
    ///         
    ///         return Result.Succeeded;
    ///     }
    /// }
    /// </summary>
    public static class GapImportRunner
    {
        /// <summary>
        /// 独立运行入口 (测试用)
        /// 在 Revit 中由 IExternalCommand.Execute 调用
        /// </summary>
        public static ImportResult Run(string jsonPath, dynamic doc = null)
        {
            var result = new ImportResult();
            
            try
            {
                if (!File.Exists(jsonPath))
                {
                    result.Success = false;
                    result.ErrorMessage = $"文件不存在: {jsonPath}";
                    return result;
                }

                // 1. 加载 JSON
                var json = File.ReadAllText(jsonPath);
                var exportDoc = JsonConvert.DeserializeObject<ExportDocument>(json);
                
                if (exportDoc == null || exportDoc.Elements == null)
                {
                    result.Success = false;
                    result.ErrorMessage = "JSON 解析失败或无元素";
                    return result;
                }

                result.ElementCount = exportDoc.Elements.Count;
                result.Success = true;
                
                // 2. 统计各类别
                var categories = exportDoc.Elements
                    .GroupBy(e => e.Category ?? "Unknown")
                    .OrderByDescending(g => g.Count())
                    .Select(g => $"{g.Key}: {g.Count()}");
                
                result.CategorySummary = string.Join(", ", categories);
                
                // 3. 如果有 doc (Revit 文档)，实际创建
                if (doc != null)
                {
                    var creation = NativeElementCreator.CreateElements(exportDoc.Elements, doc);
                    result.CreationResult = creation;
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }

            return result;
        }
    }

    public class ImportResult
    {
        public bool Success { get; set; }
        public int ElementCount { get; set; }
        public string CategorySummary { get; set; }
        public string ErrorMessage { get; set; }
        public CreationResult CreationResult { get; set; }
    }
}
