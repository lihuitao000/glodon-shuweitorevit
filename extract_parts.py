import json, os, zipfile

base = r'e:\shuwei-gnatorevit\gap_extracted\817f680f-5e9e-4d77-8877-a06b35f4a041\asset\container'
out_base = r'e:\shuwei-gnatorevit\gap_parts'

os.makedirs(out_base, exist_ok=True)

# 找到所有ZIP文件
files = os.listdir(base)
zip_files = []
for f in sorted(files, key=lambda x: int(x) if x.isdigit() else 99999999):
    path = os.path.join(base, f)
    with open(path, 'rb') as fh:
        head = fh.read(4)
    if head == b'PK\x03\x04':
        zip_files.append(f)

print(f'Found {len(zip_files)} ZIP part files: {zip_files}')

# 解压前3个看看结构
for zf in zip_files[:5]:
    out_dir = os.path.join(out_base, f'part_{zf}')
    os.makedirs(out_dir, exist_ok=True)
    with zipfile.ZipFile(os.path.join(base, zf), 'r') as z:
        names = z.namelist()
        print(f'\n=== Part {zf}: {len(names)} files ===')
        for n in names[:15]:
            info = z.getinfo(n)
            print(f'  {n} ({info.file_size} bytes)')
        if len(names) > 15:
            print(f'  ... and {len(names)-15} more')
        
        # 解压
        z.extractall(out_dir)
        
        # 分析解压后的文件类型
        extracted = os.listdir(out_dir)
        print(f'\nExtracted file types:')
        exts = {}
        for fn in extracted:
            ext = os.path.splitext(fn)[1] or '(no ext)'
            exts[ext] = exts.get(ext, 0) + 1
        for ext, cnt in sorted(exts.items()):
            print(f'  {ext}: {cnt} files')
