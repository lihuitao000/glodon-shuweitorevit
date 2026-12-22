import sqlite3, struct, os, json

# 1. 详细分析 SQLite 中的 Element 表
db_path = r'e:\shuwei-gnatorevit\gap_parts\part_43\Model\gcmp_skeleton_data_v02.db3'
conn = sqlite3.connect(db_path)
conn.row_factory = sqlite3.Row
cursor = conn.cursor()

# 读取 Element 表前几行
print('=== Element table sample ===')
cursor.execute('SELECT * FROM Element LIMIT 5')
rows = cursor.fetchall()
for row in rows:
    print(f'\nId: {row["Id"]}')
    params_blob = row['ElementParameters']
    status_blob = row['Status']
    class_guid = row['ClassGuid']
    print(f'  ElementParameters ({len(params_blob)} bytes): {params_blob[:40].hex()}')
    print(f'  Status ({len(status_blob)} bytes): {status_blob[:40].hex()}')
    print(f'  ClassGuid ({len(class_guid)} bytes): {class_guid.hex()}')

# 读取 ElementModelShapeRef
print('\n\n=== ElementModelShapeRef sample ===')
cursor.execute('SELECT * FROM ElementModelShapeRef LIMIT 10')
for row in cursor.fetchall():
    print(f'  Id={row["Id"]}, DataFileId={row["DataFileId"]}, Offset={row["Offset"]}, Length={row["Length"]}')

# 读取 BasicInformationRef
print('\n\n=== BasicInformationRef sample ===')
cursor.execute('SELECT * FROM BasicInformationRef LIMIT 10')
for row in cursor.fetchall():
    print(f'  Id={row["Id"]}, DataFileId={row["DataFileId"]}, Offset={row["Offset"]}, Length={row["Length"]}')

conn.close()

# 2. 读取 GcmpObject.gdb 的结构
print('\n\n=== GcmpObject.gdb header analysis ===')
gdb_path = r'e:\shuwei-gnatorevit\gap_parts\part_43\Model\GcmpObject.gdb'
with open(gdb_path, 'rb') as fh:
    # 读取前256字节
    head = fh.read(256)
    print(f'First 256 bytes hex:')
    for i in range(0, 256, 16):
        hex_str = ' '.join(f'{b:02x}' for b in head[i:i+16])
        ascii_str = ''.join(chr(b) if 32 <= b < 127 else '.' for b in head[i:i+16])
        print(f'  {i:04x}: {hex_str:<48} | {ascii_str}')

# 尝试解析第一个 int (可能是对象数量)
import struct
first_int = struct.unpack('<Q', head[:8])[0]
print(f'\nFirst uint64 (little endian): {first_int}')

# 3. 读取 main.gdb (GACM 格式)
print('\n\n=== main.gdb (GACM) header ===')
main_gdb = r'e:\shuwei-gnatorevit\gap_parts\part_43\Model\main.gdb'
with open(main_gdb, 'rb') as fh:
    head = fh.read(256)
    print(f'First 256 bytes:')
    for i in range(0, 256, 16):
        hex_str = ' '.join(f'{b:02x}' for b in head[i:i+16])
        ascii_str = ''.join(chr(b) if 32 <= b < 127 else '.' for b in head[i:i+16])
        print(f'  {i:04x}: {hex_str:<48} | {ascii_str}')
