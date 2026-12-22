"""
GAP Direct Parser - 独立的 GAP 文件解析器
不依赖 GNA SDK，直接从 7z + ZIP + SQLite + 二进制中提取数据

用法: python gap_parser.py <gap_file> <output_dir>

逆向分析依据:
  GAP = 7z archive -> JSON metadata + ZIP container -> 147 parts (构件包)
  每个 part ZIP 包含:
    - gcmp_skeleton_data_v02.db3 : SQLite 索引 (Element + ElementModelShapeRef + BasicInformationRef)
    - GcmpObject.gdb : 4.3MB 几何对象库 (专有二进制)
    - UserObject-0.gdb : 用户对象库 (专有二进制)
    - main.elr : JSON 元素列表
    - FamilyParameters.xml : 族参数
"""

import sys
import os
import json
import struct
import sqlite3
import zipfile
import py7zr
import tempfile
from pathlib import Path
from io import BytesIO


class GapParser:
    def __init__(self, gap_path: str):
        self.gap_path = gap_path
        self.work_dir = tempfile.mkdtemp(prefix="gap_parse_")
        self.container_path = None
        self.parts = []  # [(part_id, element_count), ...]
        
    def parse(self) -> dict:
        """主解析入口"""
        print(f"[GAP Parser] 解析: {self.gap_path}")
        print(f"[GAP Parser] 临时目录: {self.work_dir}")
        
        # Step 1: 解压 7z
        self._extract_7z()
        
        # Step 2: 定位 container
        self._find_container()
        
        # Step 3: 解压 container (大 ZIP)
        self._extract_container()
        
        # Step 4: 遍历所有 part ZIP，提取每个构件的元数据
        all_elements = []
        all_levels = []
        
        for part_file in self._find_part_files():
            part_elements = self._parse_part(part_file)
            all_elements.extend(part_elements)
        
        print(f"\n[GAP Parser] 解析完成:")
        print(f"  - 找到 {len(self.parts)} 个构件部分")
        print(f"  - 共提取 {len(all_elements)} 个元素")
        
        return {
            "version": "1.0",
            "sourceApp": "Glodon GNA",
            "sourceGap": os.path.basename(self.gap_path),
            "unit": "millimeter",
            "parts": self.parts,
            "elements": all_elements,
            "levels": all_levels,
        }
    
    def _extract_7z(self):
        """解压最外层 7z"""
        print("[1/4] 解压 GAP (7z)...")
        out_dir = os.path.join(self.work_dir, "gap_root")
        os.makedirs(out_dir, exist_ok=True)
        with py7zr.SevenZipFile(self.gap_path, mode='r') as z:
            z.extractall(path=out_dir)
        
        # 找到顶层 UUID 目录
        entries = os.listdir(out_dir)
        uuid_dir = None
        for e in entries:
            full = os.path.join(out_dir, e)
            if os.path.isdir(full) and len(e) == 36:  # UUID 长度
                uuid_dir = full
                break
        
        if uuid_dir:
            # 移动文件到 work_dir
            for f in os.listdir(uuid_dir):
                src = os.path.join(uuid_dir, f)
                dst = os.path.join(self.work_dir, f)
                if os.path.isdir(src):
                    # shutil move
                    import shutil
                    shutil.move(src, dst)
                else:
                    os.rename(src, dst)
        
        print(f"  解压完成")
    
    def _find_container(self):
        """找到 177MB 的主 ZIP container"""
        print("[2/4] 定位 container ZIP...")
        asset_dir = os.path.join(self.work_dir, "asset")
        with open(os.path.join(asset_dir, "asset.json"), "r", encoding="utf-8") as f:
            asset_meta = json.load(f)
        
        # projectContainerFile 指向实际文件名
        container_file = asset_meta.get("projectContainerFile", "")
        if container_file:
            self.container_path = os.path.join(asset_dir, container_file.split("/")[-1])
            size_mb = os.path.getsize(self.container_path) / 1024 / 1024
            print(f"  Container: {container_file} ({size_mb:.1f} MB)")
    
    def _extract_container(self):
        """解压 container ZIP"""
        print("[3/4] 解压 container...")
        out_dir = os.path.join(self.work_dir, "container")
        os.makedirs(out_dir, exist_ok=True)
        with zipfile.ZipFile(self.container_path, 'r') as z:
            z.extractall(out_dir)
        
        files = os.listdir(out_dir)
        zip_count = sum(1 for f in files if self._is_zip(os.path.join(out_dir, f)))
        print(f"  解压完成: {len(files)} 个文件, 其中 {zip_count} 个 ZIP part")
    
    def _find_part_files(self):
        """找到所有构件包 ZIP"""
        container_dir = os.path.join(self.work_dir, "container")
        files = os.listdir(container_dir)
        numeric_files = [f for f in files if f.isdigit()]
        numeric_files.sort(key=lambda x: int(x))
        
        part_paths = []
        for f in numeric_files:
            full = os.path.join(container_dir, f)
            if self._is_zip(full):
                part_paths.append(full)
        
        return part_paths
    
    def _is_zip(self, path: str) -> bool:
        try:
            with open(path, 'rb') as f:
                return f.read(4) == b'PK\x03\x04'
        except:
            return False
    
    def _parse_part(self, part_path: str) -> list:
        """解析单个 part ZIP"""
        part_id = os.path.basename(part_path)
        out_dir = os.path.join(self.work_dir, f"part_{part_id}")
        os.makedirs(out_dir, exist_ok=True)
        
        try:
            with zipfile.ZipFile(part_path, 'r') as z:
                z.extractall(out_dir)
        except Exception as e:
            return []
        
        # 找 SQLite db3
        db3_path = self._find_file(out_dir, ".db3")
        if not db3_path:
            return []
        
        # 解析 SQLite
        return self._parse_db3(db3_path, out_dir, part_id)
    
    def _find_file(self, root: str, ext: str) -> str:
        for dirpath, _, filenames in os.walk(root):
            for f in filenames:
                if f.endswith(ext):
                    return os.path.join(dirpath, f)
        return None
    
    def _parse_db3(self, db3_path: str, out_dir: str, part_id: str) -> list:
        """解析 SQLite 骨架表"""
        elements = []
        
        try:
            conn = sqlite3.connect(db3_path)
            conn.row_factory = sqlite3.Row
            cursor = conn.cursor()
            
            # 读取所有元素
            cursor.execute("SELECT * FROM Element")
            for row in cursor.fetchall():
                class_guid = row["ClassGuid"]
                if class_guid and len(class_guid) >= 16:
                    # 小端序转换为标准 GUID
                    guid_hex = self._bytes_to_guid(class_guid[:16])
                else:
                    guid_hex = ""
                
                element = {
                    "id": str(row["Id"]),
                    "classGuid": guid_hex,
                    "category": self._class_guid_to_category(guid_hex),
                    "paramsSize": len(row["ElementParameters"]) if row["ElementParameters"] else 0,
                }
                elements.append(element)
            
            conn.close()
            
            if elements:
                self.parts.append((part_id, len(elements)))
                
        except Exception as e:
            pass  # 忽略非标准 part
        
        return elements
    
    @staticmethod
    def _bytes_to_guid(data: bytes) -> str:
        """将 GDB 二进制 GUID 转换为标准 GUID 字符串"""
        if len(data) < 16:
            return data.hex()
        
        # GDB 中的 GUID 是小端序存储
        # 标准 GUID: 8-4-4-4-12 格式
        a = struct.unpack('<I', data[0:4])[0]
        b, c = struct.unpack('<HH', data[4:8])
        d, e = data[8], data[9]
        f = data[10:16].hex()
        
        return f"{a:08x}-{b:04x}-{c:04x}-{d:02x}{e:02x}-{f}"
    
    @staticmethod
    def _class_guid_to_category(guid: str) -> str:
        """
        从逆向分析得到的 ClassGuid -> 类别映射表
        
        注意: 完整映射需要在 GNA SDK 环境下通过 Category.Name 验证
        以下是基于样例数据的初始映射
        """
        mapping = {
            # 样例数据中的 GUID
            "d3e4ae715e2e0c4db66977d86f5ff364": "建筑墙",
            "0b131faa2371ec4a849b37c1082da828": "建筑柱",
            "a3269c72437e6e438d857435f78b2f08": "楼板",
            "8383361df340594bb5c12b875f556b1d": "门",
        }
        return mapping.get(guid, "Unknown")
    
    def cleanup(self):
        """清理临时文件"""
        import shutil
        try:
            shutil.rmtree(self.work_dir)
        except:
            pass


def main():
    if len(sys.argv) < 2:
        print("用法: python gap_parser.py <gap_file> [output_dir]")
        sys.exit(1)
    
    gap_file = sys.argv[1]
    output_dir = sys.argv[2] if len(sys.argv) > 2 else "gap_output"
    
    parser = GapParser(gap_file)
    try:
        result = parser.parse()
        
        # 写出 JSON
        os.makedirs(output_dir, exist_ok=True)
        out_path = os.path.join(output_dir, "model_overview.json")
        with open(out_path, "w", encoding="utf-8") as f:
            json.dump(result, f, indent=2, ensure_ascii=False)
        
        print(f"\n输出: {out_path}")
        print(f"Part 分布: {json.dumps(result['parts'], indent=2)}")
        
    finally:
        parser.cleanup()


if __name__ == "__main__":
    main()
