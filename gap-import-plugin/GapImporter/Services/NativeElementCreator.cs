using System;
using System.Collections.Generic;
using System.Linq;
using GapImporter.Models;
using GapImporter.Services;

namespace GapImporter.Services
{
    /// <summary>
    /// Revit 原生元素创建服务
    /// 
    /// 关键 API:
    ///   Wall.Create(doc, curve, wallTypeId, levelId, heightFt, offsetFt, flip, structural)
    ///   Floor.Create(doc, curveLoops, floorTypeId, levelId)
    ///   doc.Create.NewFamilyInstance(point/line, symbol, level, structuralType)
    ///   Line.CreateBound(XYZ p1, XYZ p2)
    ///   UnitUtils.ConvertToInternalUnits(mm, UnitTypeId.Millimeters)
    /// </summary>
    public static class NativeElementCreator
    {
        /// <summary>
        /// 批量创建元素
        /// </summary>
        /// <param name="elements">要创建的元素列表</param>
        /// <param name="doc">Revit Document (动态类型避免编译依赖)</param>
        /// <returns>创建结果统计</returns>
        public static CreationResult CreateElements(IEnumerable<ExportElement> elements, dynamic doc)
        {
            var result = new CreationResult();
            var elementsList = elements.ToList();
            
            foreach (var elem in elementsList)
            {
                try
                {
                    var strategy = ElementMapper.GetStrategy(elem.Category);
                    
                    if (strategy == CreateStrategy.NativeElement)
                    {
                        switch (elem.Category)
                        {
                            case "建筑墙":
                            CreateWall(elem, doc);
                            result.Walls++;
                            break;
                            
                            case "楼板":
                            case "现浇板":
                                CreateFloor(elem, doc);
                                result.Floors++;
                                break;
                                
                            case "建筑柱":
                            case "结构柱":
                                CreateColumn(elem, doc);
                                result.Columns++;
                                break;
                                
                            case "梁":
                            case "连梁":
                                CreateBeam(elem, doc);
                                result.Beams++;
                                break;
                                
                            case "门":
                            case "防火门":
                                CreateDoor(elem, doc);
                                result.Doors++;
                                break;
                                
                            case "窗":
                            case "防火窗":
                                CreateWindow(elem, doc);
                                result.Windows++;
                                break;
                            
                            default:
                                // 其他暂时用 DirectShape 回退
                                CreateAsDirectShape(elem, doc);
                                result.DirectShapes++;
                                break;
                        }
                    }
                    else
                    {
                        CreateAsDirectShape(elem, doc);
                        result.DirectShapes++;
                    }
                    
                    result.SuccessCount++;
                }
                catch (Exception ex)
                {
                    result.FailedCount++;
                    result.Errors.Add($"{elem.Id}: {ex.Message}");
                }
            }
            
            return result;
        }

        private static void CreateWall(ExportElement elem, dynamic doc)
        {
            // 墙 = 定位线 + 厚度 + 高度
            // 从 elem.Geometry.Curves 或 elem.Parameters 获取
            // var curve = Line.CreateBound(
            //     new XYZ(MmToFt(x1), MmToFt(y1), MmToFt(z1)),
            //     new XYZ(MmToFt(x2), MmToFt(y2), MmToFt(z2)));
            // 
            // var heightFt = DirectShapeBuilder.MmToFt(height_mm);
            // var levelId = FindOrCreateLevel(doc, elem.Level);
            // var wallTypeId = FindWallType(doc, thickness_mm);
            // 
            // doc.Create.NewWall(curve, wallTypeId, level, heightFt, flip, structural);
        }

        private static void CreateFloor(ExportElement elem, dynamic doc)
        {
            // 楼板 = 外轮廓 Loop + 厚度
            // var loop = new CurveLoop();
            // loop.Append(Line.CreateBound(p1, p2));
            // loop.Append(Line.CreateBound(p2, p3));
            // loop.Append(Line.CreateBound(p3, p4));
            // loop.Append(Line.CreateBound(p4, p1));
            // 
            // Floor.Create(doc, new List<CurveLoop> { loop }, floorTypeId, levelId);
        }

        private static void CreateColumn(ExportElement elem, dynamic doc)
        {
            // 柱 = 位置点 + 截面
            // var point = new XYZ(MmToFt(x), MmToFt(y), MmToFt(base_z));
            // doc.Create.NewFamilyInstance(point, columnSymbol, level, StructuralType.Column);
        }

        private static void CreateBeam(ExportElement elem, dynamic doc)
        {
            // 梁 = 定位线 + 截面
            // var beamLine = Line.CreateBound(startXYZ, endXYZ);
            // doc.Create.NewFamilyInstance(beamLine, beamSymbol, level, StructuralType.Beam);
        }

        private static void CreateDoor(ExportElement elem, dynamic doc)
        {
            // 门 = 基于墙的族实例
        }

        private static void CreateWindow(ExportElement elem, dynamic doc)
        {
            // 窗 = 基于墙的族实例
        }

        private static void CreateAsDirectShape(ExportElement elem, dynamic doc)
        {
            // 回退方案: DirectShape
            // var categoryStr = ElementMapper.ToRevitBuiltInCategory(elem.Category);
            // var categoryId = new ElementId((int)Enum.Parse(typeof(BuiltInCategory), categoryStr));
            // 
            // var geometries = DirectShapeBuilder.BuildFromMesh(elem.Geometry);
            // if (geometries.Count > 0)
            // {
            //     var ds = DirectShape.CreateElement(doc, categoryId);
            //     ds.SetShape(geometries);
            //     ds.ApplicationId = "GAP-Importer";
            //     ds.ApplicationDataId = elem.Id;
            // }
        }
    }

    public class CreationResult
    {
        public int SuccessCount { get; set; }
        public int FailedCount { get; set; }
        public int Walls { get; set; }
        public int Floors { get; set; }
        public int Columns { get; set; }
        public int Beams { get; set; }
        public int Doors { get; set; }
        public int Windows { get; set; }
        public int DirectShapes { get; set; }
        public List<string> Errors { get; set; } = new List<string>();
    }
}
