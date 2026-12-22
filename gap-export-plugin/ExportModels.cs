using System;
using System.Collections.Generic;

namespace GapExporter
{
    public class ExportDocument
    {
        public string Version { get; set; }
        public string SourceApp { get; set; }
        public string Unit { get; set; }
        public string ProjectName { get; set; }
        public string ProjectPath { get; set; }
        public List<ExportElement> Elements { get; set; }
        public List<ExportLevel> Levels { get; set; }

        public ExportDocument()
        {
            Version = "1.0";
            SourceApp = "Glodon GNA";
            Unit = "millimeter";
            Elements = new List<ExportElement>();
            Levels = new List<ExportLevel>();
        }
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

        public ExportElement()
        {
            Parameters = new Dictionary<string, string>();
            BoundingBox = new double[6];
        }
    }

    public class ExportMesh
    {
        public List<double> Vertices { get; set; }
        public List<int> Triangles { get; set; }
        public List<double> Normals { get; set; }
        public double Volume { get; set; }
        public bool IsClosed { get; set; }

        public ExportMesh()
        {
            Vertices = new List<double>();
            Triangles = new List<int>();
            Normals = new List<double>();
        }
    }

    public class ExportLevel
    {
        public string Name { get; set; }
        public double Elevation { get; set; }
    }
}
