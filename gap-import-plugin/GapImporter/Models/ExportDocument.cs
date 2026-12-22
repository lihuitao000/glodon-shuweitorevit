using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace GapImporter.Models
{
    public class ExportDocument
    {
        public string Version { get; set; }
        public string SourceApp { get; set; }
        public string Unit { get; set; }
        public string ProjectName { get; set; }
        public List<ExportElement> Elements { get; set; }
        public List<ExportLevel> Levels { get; set; }
        public List<ExportGrid> Grids { get; set; }
    }

    public class ExportElement
    {
        public string Id { get; set; }
        public string Category { get; set; }
        public string ClassGuid { get; set; }
        public string TypeName { get; set; }
        public Dictionary<string, string> Parameters { get; set; }
        public ExportGeometry Geometry { get; set; }
        public string Level { get; set; }
        public ExportTransform Transform { get; set; }
    }

    public class ExportGeometry
    {
        public string Type { get; set; } // mesh | curve | outline
        public ExportMesh Mesh { get; set; }
        public List<ExportCurve> Curves { get; set; }
        public List<ExportPoint> Outline { get; set; }
    }

    public class ExportMesh
    {
        public List<ExportPoint> Vertices { get; set; }
        public List<int> Triangles { get; set; }
        public List<ExportVector> Normals { get; set; }
    }

    public class ExportCurve
    {
        public string Type { get; set; }
        public ExportPoint Start { get; set; }
        public ExportPoint End { get; set; }
        public ExportPoint Mid { get; set; }
    }

    public class ExportPoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
    }

    public class ExportVector
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
    }

    public class ExportTransform
    {
        public ExportPoint Origin { get; set; }
        public double RotationZ { get; set; }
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
