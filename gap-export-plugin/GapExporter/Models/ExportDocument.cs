using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace GapExporter.Models
{
    /// <summary>
    /// 导出的中间数据格式 - 与 Revit 端导入插件对应
    /// </summary>
    public class ExportDocument
    {
        public string Version { get; set; } = "1.0";
        public string SourceApp { get; set; } = "Glodon GNA";
        public string Unit { get; set; } = "millimeter";
        public string ProjectName { get; set; }
        public List<ExportElement> Elements { get; set; } = new List<ExportElement>();
        public List<ExportLevel> Levels { get; set; } = new List<ExportLevel>();
        public List<ExportGrid> Grids { get; set; } = new List<ExportGrid>();
    }

    public class ExportElement
    {
        /// <summary>元素唯一 ID</summary>
        public string Id { get; set; }

        /// <summary>GNA 类别名，如 "建筑墙" / "建筑柱" / "楼板"</summary>
        public string Category { get; set; }

        /// <summary>类别 GUID</summary>
        public string ClassGuid { get; set; }

        /// <summary>族/类型名</summary>
        public string TypeName { get; set; }

        /// <summary>元素参数 (名称-值对)</summary>
        public Dictionary<string, string> Parameters { get; set; } = new Dictionary<string, string>();

        /// <summary>几何数据</summary>
        public ExportGeometry Geometry { get; set; }

        /// <summary>所属标高</summary>
        public string Level { get; set; }

        /// <summary>变换矩阵 (位置、旋转)</summary>
        public ExportTransform Transform { get; set; }
    }

    public class ExportGeometry
    {
        /// <summary>brep = B-Rep 曲面, mesh = 三角网格, curve = 曲线 (用于轴网/梁定位)</summary>
        public string Type { get; set; } = "mesh";

        /// <summary>三角网格数据 (如果 Type == "mesh")</summary>
        public ExportMesh Mesh { get; set; }

        /// <summary>曲线轮廓 (如果 Type == "curve") - 用于墙的定位线、楼板边界</summary>
        public List<ExportCurve> Curves { get; set; }

        /// <summary>轮廓点 (如果 Type == "outline") - 简化的矩形/多边形</summary>
        public List<ExportPoint> Outline { get; set; }
    }

    public class ExportMesh
    {
        /// <summary>顶点坐标 (单位: 毫米)</summary>
        public List<ExportPoint> Vertices { get; set; } = new List<ExportPoint>();

        /// <summary>三角形索引 (每3个构成一个三角面)</summary>
        public List<int> Triangles { get; set; } = new List<int>();

        /// <summary>面法向 (可选，有助于提高精度)</summary>
        public List<ExportVector> Normals { get; set; }
    }

    public class ExportCurve
    {
        /// <summary>line / arc / polyline</summary>
        public string Type { get; set; } = "line";
        public ExportPoint Start { get; set; }
        public ExportPoint End { get; set; }
        public ExportPoint Mid { get; set; } // 圆弧中点
    }

    public class ExportPoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public ExportPoint() { }
        public ExportPoint(double x, double y, double z)
        {
            X = x; Y = y; Z = z;
        }
    }

    public class ExportVector
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
    }

    public class ExportTransform
    {
        public ExportPoint Origin { get; set; } = new ExportPoint(0, 0, 0);
        public double RotationZ { get; set; } = 0; // 绕Z轴旋转角度 (弧度)
    }

    public class ExportLevel
    {
        public string Name { get; set; }
        public double Elevation { get; set; } // 毫米
    }

    public class ExportGrid
    {
        public string Name { get; set; }
        public ExportCurve Line { get; set; }
    }
}
