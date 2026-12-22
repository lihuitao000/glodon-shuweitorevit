"""
端到端测试脚本 - 验证 GAP 解析 -> Revit 导入流程

不依赖 GNA SDK 或 Revit API，可在任意 Python 环境运行
用于验证插件的可用性和数据完整性
"""

import json
import os
import sys
import importlib.util

# 添加 tools 目录到路径
sys.path.insert(0, os.path.join(os.path.dirname(__file__), 'tools'))

def run_gap_parser(gap_file, output_dir):
    """步骤1: 解析 GAP"""
    print("=" * 60)
    print("步骤 1: 解析 GAP 文件")
    print("=" * 60)
    
    # 动态导入 gap_parser
    parser_dir = os.path.dirname(__file__)
    if parser_dir not in sys.path:
        sys.path.insert(0, parser_dir)
    import gap_parser
    parser = gap_parser.GapParser(gap_file)
    result = parser.parse()
    
    os.makedirs(output_dir, exist_ok=True)
    with open(os.path.join(output_dir, "model_overview.json"), "w", encoding="utf-8") as f:
        json.dump(result, f, indent=2, ensure_ascii=False)
    
    parser.cleanup()
    return result


def validate_revit_import_prep(result):
    """步骤2: 验证 Revit 导入准备度"""
    print("\n" + "=" * 60)
    print("步骤 2: 验证 Revit 导入准备度")
    print("=" * 60)
    
    issues = []
    warnings = []
    success = True
    
    # 检查总元素数
    elem_count = len(result.get("elements", []))
    if elem_count == 0:
        issues.append("❌ 未提取到任何元素!")
        success = False
    else:
        print(f"✅ 提取元素数: {elem_count}")
    
    # 检查 ClassGuid 覆盖率
    from collections import Counter
    guids = Counter(e.get("classGuid", "") for e in result.get("elements", []))
    print(f"✅ 唯一 ClassGuid 数: {len(guids)}")
    for guid, count in guids.most_common(10):
        category = result['elements'][0].get('category', 'Unknown') if result['elements'] else 'Unknown'
        print(f"   {guid[:36]}: {count} 个元素 (需要在 GNA 中验证类别)")
    
    # 检查 category 覆盖率
    cats = Counter(e.get("category", "Unknown") for e in result.get("elements", []))
    unknown_ratio = cats.get("Unknown", 0) / max(elem_count, 1)
    if unknown_ratio > 0.5:
        warnings.append(f"⚠️  {unknown_ratio:.0%} 元素类别为 Unknown，建议在 GNA SDK 环境下补充映射")
    
    print(f"\n类别分布:")
    for cat, count in cats.most_common(15):
        marker = "⚠️" if cat == "Unknown" else "  "
        print(f"   {marker} {cat}: {count}")
    
    # 检查 part 数量
    parts = result.get("parts", [])
    print(f"\n✅ 构件部分数: {len(parts)}")
    
    # 汇总
    print("\n" + "-" * 60)
    if success:
        print("✅ 基础解析验证通过!")
        print("\n📋 后续步骤:")
        print("   1. 在 GNA SDK 环境中运行 GapExporter 导出完整数据 (几何+参数)")
        print("   2. 安装 Revit 2026 + GapImporter 插件")
        print("   3. 在 Revit 中导入 JSON，验证元素创建质量")
    else:
        print("❌ 验证失败!")
        for issue in issues:
            print(f"   {issue}")
    
    if warnings:
        print("\n⚠️  警告:")
        for w in warnings:
            print(f"   {w}")
    
    return success


def generate_revit_mapping_template(result, output_dir):
    """步骤3: 生成 ClassGuid → Category 映射模板 (用于在 GNA SDK 中验证)"""
    print("\n" + "=" * 60)
    print("步骤 3: 生成 ClassGuid 映射模板")
    print("=" * 60)
    
    from collections import Counter
    guids = Counter(e.get("classGuid", "") for e in result.get("elements", []))
    
    mapping = {}
    for guid, count in guids.most_common():
        mapping[guid] = {
            "elementCount": count,
            "gnaCategory": None,  # 需要在 GNA 中验证
            "revitBuiltInCategory": None,  # 映射到 Revit
            "notes": ""
        }
    
    mapping_path = os.path.join(output_dir, "classguid_to_category_mapping.json")
    with open(mapping_path, "w", encoding="utf-8") as f:
        json.dump(mapping, f, indent=2, ensure_ascii=False)
    
    print(f"✅ 已生成映射模板: {mapping_path}")
    print(f"   包含 {len(mapping)} 个唯一 ClassGuid")
    print(f"\n   在 GNA SDK 中验证方法:")
    print(f"   foreach (var elem in FilterElement.All(doc))")
    print(f"   {{")
    print(f"       var guid = elem.ClassGuid.ToString();")
    print(f"       var cat = elem.Category.Name;")
    print(f"       // 记录 guid -> cat 映射")
    print(f"   }}")


def main():
    gap_file = sys.argv[1] if len(sys.argv) > 1 else "李会涛-建筑-1117test.gap"
    output_dir = sys.argv[2] if len(sys.argv) > 2 else "gap_output"
    
    result = run_gap_parser(gap_file, output_dir)
    ok = validate_revit_import_prep(result)
    generate_revit_mapping_template(result, output_dir)
    
    print("\n" + "=" * 60)
    print("验证完成!")
    print(f"输出目录: {os.path.abspath(output_dir)}")
    print("=" * 60)
    
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
