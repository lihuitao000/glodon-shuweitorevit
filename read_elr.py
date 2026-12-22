import json, os

# 读取 main.elr (元素列表 JSON)
elr_path = r'e:\shuwei-gnatorevit\gap_parts\part_43\Model\main.elr'
with open(elr_path, 'rb') as fh:
    data = fh.read()

# 开头有 [{"i":...
text = data.decode('utf-8', errors='replace')
print('=== main.elr (first 3000 chars) ===')
print(text[:3000])

# 尝试解析JSON
try:
    # 它可能是数组
    obj = json.loads(text)
    print(f'\n\nParsed as JSON array, {len(obj)} elements')
    if obj:
        print(f'First element keys: {list(obj[0].keys()) if isinstance(obj[0], dict) else type(obj[0])}')
        print(json.dumps(obj[0], indent=2, ensure_ascii=False)[:2000])
except Exception as e:
    print(f'\nJSON parse error: {e}')

# 读取 objects.meta
meta_path = r'e:\shuwei-gnatorevit\gap_parts\part_43\Model\objects.meta'
if os.path.exists(meta_path):
    with open(meta_path, 'rb') as fh:
        meta_data = fh.read()
    print(f'\n\n=== objects.meta ({len(meta_data)} bytes) ===')
    print(meta_data[:500].hex())
    try:
        print(meta_data.decode('utf-8', errors='replace')[:2000])
    except:
        pass
