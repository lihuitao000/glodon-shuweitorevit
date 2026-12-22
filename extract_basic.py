import sqlite3, struct, os, json

db_path = r'e:\shuwei-gnatorevit\gap_parts\part_43\Model\gcmp_skeleton_data_v02.db3'
gdb_path = r'e:\shuwei-gnatorevit\gap_parts\part_43\Model\UserObject-0.gdb'

conn = sqlite3.connect(db_path)
conn.row_factory = sqlite3.Row
cursor = conn.cursor()

# 读取前3个元素的 BasicInformation
cursor.execute('''
    SELECT e.Id, e.ClassGuid, b.DataFileId, b.Offset, b.Length
    FROM Element e
    JOIN BasicInformationRef b ON e.Id = b.Id
    LIMIT 3
''')
rows = cursor.fetchall()

with open(gdb_path, 'rb') as fh:
    for row in rows:
        print(f'\n=== Element {row["Id"]} ===')
        class_guid = row['ClassGuid']
        print(f'ClassGuid: {class_guid.hex()}')
        
        offset = row['Offset']
        length = row['Length']
        fh.seek(offset)
        data = fh.read(length)
        
        print(f'BasicInformation (offset={offset}, len={length}):')
        print(f'  Hex: {data[:80].hex()}')
        
        # 尝试 UTF-8 解码
        try:
            text = data.decode('utf-8', errors='replace')
            # 如果看起来像有意义的文本
            printable = sum(1 for c in text[:100] if 32 <= ord(c) < 127)
            if printable > 50:
                print(f'  Text: {text[:200]}')
        except:
            pass
        
        # 尝试小端整数解析
        if length >= 8:
            first_ints = struct.unpack(f'<{length//4}I', data[:(length//4)*4])
            print(f'  First ints: {first_ints[:10]}')
        
        # 尝试 double
        if length >= 8:
            doubles = struct.unpack(f'<{length//8}d', data[:(length//8)*8])
            valid_doubles = [d for d in doubles if -1e9 < d < 1e9]
            if valid_doubles:
                print(f'  Doubles: {valid_doubles[:10]}')

conn.close()

# 也试试读取 GcmpObject.gdb 中引用的数据
print('\n\n=== From GcmpObject.gdb ===')
gdb2_path = r'e:\shuwei-gnatorevit\gap_parts\part_43\Model\GcmpObject.gdb'

conn2 = sqlite3.connect(db_path)
conn2.row_factory = sqlite3.Row
cursor2 = conn2.cursor()

cursor2.execute('''
    SELECT e.Id, e.ClassGuid, s.DataFileId, s.Offset, s.Length
    FROM Element e
    JOIN ElementModelShapeRef s ON e.Id = s.Id
    LIMIT 3
''')
rows2 = cursor2.fetchall()

with open(gdb2_path, 'rb') as fh:
    for row in rows2:
        print(f'\n=== Element {row["Id"]} Shape ===')
        class_guid = row['ClassGuid']
        print(f'ClassGuid: {class_guid.hex()}')
        
        offset = row['Offset']
        length = row['Length']
        fh.seek(offset)
        data = fh.read(length)
        
        print(f'Shape data (offset={offset}, len={length}):')
        print(f'  Hex: {data[:60].hex()}')
        # 尝试 float
        if length >= 4:
            floats = struct.unpack(f'<{length//4}f', data[:(length//4)*4])
            print(f'  Floats: {floats}')

conn2.close()
