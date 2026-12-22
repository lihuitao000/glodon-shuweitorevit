using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using GapExporter.Models;

namespace GapExporter.Services
{
    /// <summary>
    /// 参数提取服务 - 从 GNA 元素中提取所有参数值
    /// </summary>
    public class ParameterExtractor
    {
        /// <summary>
        /// 提取元素所有参数
        /// </summary>
        public Dictionary<string, string> ExtractParameters(dynamic element)
        {
            // GNA SDK: element.GetAllParameters() 返回参数字典
            // 当前返回空字典，实际使用时接入 SDK
            
            var parameters = new Dictionary<string, string>();
            
            // TODO: 实际接入 GNA SDK
            // foreach (var param in element.Parameters)
            // {
            //     parameters[param.Name] = param.ValueAsString;
            // }
            
            return parameters;
        }

        /// <summary>
        /// 提取元素类别名
        /// </summary>
        public string ExtractCategoryName(dynamic element)
        {
            // GNA SDK: element.Category.Name
            return "Unknown";
        }

        /// <summary>
        /// 提取元素族/类型名
        /// </summary>
        public string ExtractTypeName(dynamic element)
        {
            // GNA SDK: element.Type.Name
            return "Standard";
        }
    }
}
