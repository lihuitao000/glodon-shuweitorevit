using System;
using System.Collections.Generic;
using System.IO;
using GapImporter.Models;
using Newtonsoft.Json;

namespace GapImporter.Services
{
    /// <summary>
    /// DirectShape 构建服务 - 将 ImportGeometry 转换为 Revit DirectShape
    /// 
    /// 在 Revit API 2026 中:
    ///   TessellatedShapeBuilder builder = new TessellatedShapeBuilder();
    ///   builder.OpenConnectedFaceSet(isSolid: true);
    ///   builder.AddFace(new TessellatedFaceArgs(vertices, normal, ElementId.InvalidElementId));
    ///   builder.CloseConnectedFaceSet();
    ///   TessellatedShapeBuilderResult result = builder.Build(...);
    ///   DirectShape ds = DirectShape.CreateElement(doc, categoryId);
    ///   ds.SetShape(result.GetGeometries());
    /// </summary>
    public static class DirectShapeBuilder
    {
        /// <summary>
        /// 从 ExportGeometry 构建 DirectShape
        /// </summary>
        /// <param name="geometry">几何数据</param>
        /// <returns>Revit 需要的三角化几何对象列表 (占位)</returns>
        public static List<object> BuildFromMesh(ExportGeometry geometry)
        {
            var result = new List<object>();
            
            if (geometry?.Mesh?.Vertices == null || geometry.Mesh.Triangles.Count < 3)
                return result;

            // TODO: 实际 Revit 调用
            // var builder = new TessellatedShapeBuilder();
            // builder.OpenConnectedFaceSet(isSolid: true);
            // 
            // var verts = geometry.Mesh.Vertices;
            // var tris = geometry.Mesh.Triangles;
            // 
            // for (int i = 0; i < tris.Count; i += 3)
            // {
            //     var v0 = verts[tris[i]];
            //     var v1 = verts[tris[i + 1]];
            //     var v2 = verts[tris[i + 2]];
            //     
            //     var vertices = new[]
            //     {
            //         new XYZ(mm_to_ft(v0.X), mm_to_ft(v0.Y), mm_to_ft(v0.Z)),
            //         new XYZ(mm_to_ft(v1.X), mm_to_ft(v1.Y), mm_to_ft(v1.Z)),
            //         new XYZ(mm_to_ft(v2.X), mm_to_ft(v2.Y), mm_to_ft(v2.Z)),
            //     };
            //     
            //     var normal = CalculateNormal(vertices);
            //     builder.AddFace(new TessellatedFaceArgs(vertices, normal, ElementId.InvalidElementId));
            // }
            // 
            // builder.CloseConnectedFaceSet();
            // var buildResult = builder.Build(
            //     TessellatedShapeBuilderTarget.AnyGeometry,
            //     TessellatedShapeBuilderFallback.Mesh,
            //     ElementId.InvalidElementId);
            // 
            // result.AddRange(buildResult.GetGeometries());
            
            return result;
        }

        /// <summary>
        /// 毫米转英尺 (Revit 内部单位)
        /// </summary>
        public static double MmToFt(double mm) => mm / 304.8;
    }
}
