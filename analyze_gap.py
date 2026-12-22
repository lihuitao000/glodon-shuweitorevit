import json, os, zipfile, sys

base = r'e:\shuwei-gnatorevit\gap_extracted\817f680f-5e9e-4d77-8877-a06b35f4a041\asset\container'

# 读取核心小文件
for f in ['100', '101', '102', '103']:
    print(f'\n=== File {f} ===')
    with open(os.path.join(base, f), 'rb') as fh:
        data = fh.read()
    try:
        text = data.decode('utf-8')
        if text[:1] in '[{"':
            obj = json.loads(text)
            print(json.dumps(obj, indent=2, ensure_ascii=False)[:2000])
        else:
            print(text[:500])
    except:
        print(data[:200].hex())

# 读取一个较大的JSON文件看看结构
print('\n\n=== File 104 (big JSON, first 3000 chars) ===')
with open(os.path.join(base, '104'), 'rb') as fh:
    text = fh.read().decode('utf-8', errors='replace')
    try:
        obj = json.loads(text)
        print(json.dumps(obj, indent=2, ensure_ascii=False)[:3000])
    except:
        print(text[:3000])

# 读取XML文件42
print('\n\n=== File 42 (XML, first 2000 chars) ===')
with open(os.path.join(base, '42'), 'rb') as fh:
    print(fh.read().decode('utf-8', errors='replace')[:2000])
