import json
import os
import sys
from collections import Counter

samples = [
    r'E:/shuwei-gnatorevit/sample/1208-李会涛-CLI-test_20261222_125118/model.json',
    r'E:/shuwei-gnatorevit/sample/李会涛-建筑-1117test_20261222_125420/model.json',
]

for sample in samples:
    print('=' * 60)
    print('模型:', os.path.basename(os.path.dirname(sample)))
    print('=' * 60)
    
    with open(sample, 'r', encoding='utf-8-sig') as f:
        d = json.load(f)
    
    # JavaScriptSerializer 用 PascalCase
    elements = d.get('Elements') or d.get('elements') or []
    levels = d.get('Levels') or d.get('levels') or []
    print('keys:', list(d.keys()))
    print('project:', d.get('ProjectName') or d.get('projectName'))
    print('elements:', len(elements))
    print('levels:', levels)
    
    # 类别统计
    cats = Counter((e.get('CategoryName') or e.get('categoryName') or 'Unknown') for e in elements)
    print('\n=== 类别分布 ===')
    for cat, cnt in cats.most_common(30):
        print(f'  {cat}: {cnt}')
    
    # 类别 UId 分布
    uids = Counter((e.get('CategoryUId') or e.get('categoryUId') or 'None') for e in elements)
    print('\n=== Category UId 分布 (Top 15) ===')
    for uid, cnt in uids.most_common(15):
        sample_e = next((e for e in elements if (e.get('CategoryUId') or e.get('categoryUId')) == uid), None)
        cat_name = (sample_e.get('CategoryName') if sample_e else '?')
        print(f'  {uid} -> {cat_name}: {cnt}')
    
    # 抽样一个元素
    print('\n=== 元素样本 (第一个建筑墙/柱/楼板/梁/门/窗) ===')
    for e in elements:
        cat = (e.get('CategoryName') or '')
        if any(k in cat for k in ['墙', '柱', '楼板', '梁', '门', '窗']):
            print(f'  [{cat}] id={e.get("Id") or e.get("id")} name={e.get("Name") or e.get("name")}')
            params = e.get('Parameters') or e.get('parameters') or {}
            print(f'  参数 ({len(params)} 个):')
            for k, v in list(params.items())[:15]:
                print(f'     {k} = {v}')
            print(f'  bbox: {e.get("BoundingBox") or e.get("boundingBox")}')
            mesh = e.get('Mesh') or e.get('mesh')
            if mesh:
                verts = mesh.get('Vertices') or mesh.get('vertices') or []
                tris = mesh.get('Triangles') or mesh.get('triangles') or []
                print(f'  mesh: verts={len(verts)}, tris={len(tris)}')
            break
    
    print()
