import sqlite3, os, json

# 测试所有part中的db3文件
gap_parts = r'e:\shuwei-gnatorevit\gap_parts'

for part_dir in sorted(os.listdir(gap_parts)):
    part_path = os.path.join(gap_parts, part_dir, 'Model')
    if not os.path.isdir(part_path):
        continue
    for f in os.listdir(part_path):
        if f.endswith('.db3'):
            db_path = os.path.join(part_path, f)
            print(f'\n===== {part_dir}/{f} =====')
            
            conn = sqlite3.connect(db_path)
            cursor = conn.cursor()
            
            # 列出所有表
            cursor.execute("SELECT name FROM sqlite_master WHERE type='table'")
            tables = [r[0] for r in cursor.fetchall()]
            print(f'Tables ({len(tables)}): {tables}')
            
            # 显示每个表的结构和行数
            for t in tables:
                cursor.execute(f'PRAGMA table_info({t})')
                cols = cursor.fetchall()
                cursor.execute(f'SELECT COUNT(*) FROM {t}')
                count = cursor.fetchone()[0]
                print(f'\n  Table: {t} ({count} rows)')
                for c in cols:
                    print(f'    {c[1]}: {c[2]}')
                
                # 显示前几行
                if count > 0 and count < 100:
                    cursor.execute(f'SELECT * FROM {t} LIMIT 5')
                    rows = cursor.fetchall()
                    col_names = [desc[0] for desc in cursor.description]
                    for row in rows[:2]:
                        print(f'    Sample: {dict(zip(col_names, [str(v)[:100] for v in row]))}')
            
            conn.close()
            break  # 只处理第一个db3
    break  # 只处理第一个part
