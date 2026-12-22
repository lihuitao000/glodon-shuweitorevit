using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace GapExporter
{
    /// <summary>
    /// JSON 序列化 (使用 .NET 3.5+ 自带的 JavaScriptSerializer, 避免新框架依赖)
    /// </summary>
    public static class JsonExporter
    {
        public static void Write(ExportDocument doc, string outputPath)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = Int32.MaxValue;
            string json = ser.Serialize(doc);
            File.WriteAllText(outputPath, json, Encoding.UTF8);

            System.Diagnostics.Debug.WriteLine("[GapExporter] 写入完成: " + outputPath);
            System.Diagnostics.Debug.WriteLine("[GapExporter] 元素数: " + doc.Elements.Count);
        }
    }
}
