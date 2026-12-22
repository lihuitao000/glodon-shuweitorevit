using System;
using System.Collections.Generic;
using GapImporter.Models;

namespace GapImporter.Services
{
    /// <summary>
    /// 类别映射服务 - 将 GNA Category 映射到 Revit BuiltInCategory
    /// 
    /// 映射优先级:
    /// 1. 参数化元素 (墙/楼板/柱/门/窗) -> 创建 Revit 原生可编辑元素
    /// 2. 非参数化元素 -> DirectShape (GenericModel)
    /// </summary>
    public static class ElementMapper
    {
        /// <summary>
        /// 判断是否可以创建为 Revit 原生元素
        /// </summary>
        public static bool IsNativeElement(string category)
        {
            switch (category)
            {
                case "建筑墙":
                case "结构墙":
                case "剪力墙":
                case "楼板":
                case "建筑柱":
                case "结构柱":
                case "梁":
                case "连梁":
                case "门":
                case "窗":
                case "防火门":
                case "防火窗":
                case "楼梯":
                case "直跑楼梯":
                case "双跑楼梯":
                case "U型楼梯":
                case "剪刀梯":
                case "轴网":
                case "标高":
                case "栏杆":
                case "扶手":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 映射到 Revit BuiltInCategory 字符串 (供 Revit API 反射查找)
        /// </summary>
        public static string ToRevitBuiltInCategory(string category)
        {
            switch (category)
            {
                case "建筑墙":
                case "结构墙":
                case "剪力墙":
                    return "OST_Walls";

                case "楼板":
                    return "OST_Floors";

                case "建筑柱":
                    return "OST_Columns";

                case "结构柱":
                    return "OST_StructuralColumns";

                case "梁":
                case "连梁":
                    return "OST_StructuralFraming";

                case "门":
                case "防火门":
                    return "OST_Doors";

                case "窗":
                case "防火窗":
                    return "OST_Windows";

                case "楼梯":
                case "直跑楼梯":
                case "双跑楼梯":
                case "U型楼梯":
                case "剪刀梯":
                    return "OST_Stairs";

                case "轴网":
                    return "OST_Grids";

                case "标高":
                    return "OST_Levels";

                case "栏杆":
                case "扶手":
                    return "OST_Railings";

                default:
                    return "OST_GenericModel";
            }
        }

        /// <summary>
        /// 获取创建策略
        /// </summary>
        public static CreateStrategy GetStrategy(string category)
        {
            if (IsNativeElement(category))
            {
                return CreateStrategy.NativeElement;
            }
            return CreateStrategy.DirectShape;
        }
    }

    public enum CreateStrategy
    {
        /// <summary>创建 Revit 原生元素 (可编辑)</summary>
        NativeElement,
        /// <summary>创建 DirectShape 通用模型 (不可编辑但可准确显示)</summary>
        DirectShape
    }
}
