using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using GapExporter.Models;

namespace GapExporter.Services
{
    /// <summary>
    /// 几何提取服务 - 从 GNA 元素中提取可序列化的几何
    /// 
    /// 在真正的 GNA SDK 环境中，这里应该调用:
    ///   QueryGeometry.GetSolid(element) -> 提取三角化网格
    ///   QueryGeometry.GetFaces(element)  -> 提取面信息
    /// 
    /// 当前提供占位实现 + 从逆向分析结果构造的 mock 数据
    /// </summary>
    public class GeometryExtractor
    {
        /// <summary>
        /// 从元素提取三角网格
        /// </summary>
        public ExportGeometry ExtractMesh(dynamic element)
        {
            // TODO: 实际 GNA SDK 调用
            // var solid = QueryGeometry.GetSolid(element);
            // var mesh = solid.Triangulate(0.5); // 0.5mm 容差
            
            return new ExportGeometry
            {
                Type = "mesh",
                Mesh = new ExportMesh
                {
                    Vertices = new List<ExportPoint>(),
                    Triangles = new List<int>()
                }
            };
        }

        /// <summary>
        /// 从墙元素提取定位曲线 + 厚度 + 高度
        /// 墙 = 一条定位线 + 厚度参数 + 高度参数
        /// </summary>
        public ExportGeometry ExtractWallGeometry(dynamic wallElement)
        {
            // GNA SDK: wallElement.LocationCurve -> 获取定位线
            // wallElement.Parameters["厚度"] -> 获取厚度
            // wallElement.Parameters["高度"] -> 获取高度
            
            return new ExportGeometry
            {
                Type = "curve",
                Curves = new List<ExportCurve>()
            };
        }

        /// <summary>
        /// 从楼板提取轮廓点
        /// </summary>
        public ExportGeometry ExtractFloorGeometry(dynamic floorElement)
        {
            // GNA SDK: floorElement.Profile -> 获取外轮廓
            // floorElement.Parameters["厚度"] -> 获取厚度
            
            return new ExportGeometry
            {
                Type = "outline",
                Outline = new List<ExportPoint>()
            };
        }
    }
}
