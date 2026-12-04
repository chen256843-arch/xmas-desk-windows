# 打包：把 src/*.cs 复制进 pkg/files/src（带 BOM），再打成 zip 放到桌面
# 文件名防乱码：主文件名用 GBK（中文 Windows 自带的解压按 GBK 读），
# 另外每个文件再带一份 UTF-8 文件名（Info-ZIP 0x7075 扩展字段）：7-Zip、WinRAR、Bandizip、Mac 解压都优先用它
import os, shutil, zipfile, codecs, struct, zlib
root = os.path.dirname(os.path.abspath(__file__))
pkg = os.path.join(root, "pkg")
os.makedirs(os.path.join(pkg, "files", "src"), exist_ok=True)
for f in ["Sim.cs", "Draw.cs", "Extras.cs", "Win.cs", "Panel.cs"]:
    t = open(os.path.join(root, "src", f), encoding="utf-8-sig").read()
    open(os.path.join(pkg, "files", "src", f), "w", encoding="utf-8-sig", newline="").write(t)

_orig = zipfile.ZipInfo._encodeFilenameFlags
def _gbk(self):
    try: return self.filename.encode("gbk"), self.flag_bits & ~0x800
    except UnicodeEncodeError: return _orig(self)
zipfile.ZipInfo._encodeFilenameFlags = _gbk

out = os.path.expanduser("~/Desktop/圣诞桌面Windows版.zip")
tmp = out + ".tmp"
order = ["一键安装.bat", "使用说明.txt", "卸载.bat", "files/christmas.jpg", "files/xmas.ico",
         "files/src/Draw.cs", "files/src/Extras.cs", "files/src/Panel.cs", "files/src/Sim.cs", "files/src/Win.cs"]
with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED) as z:
    for rel in order:
        name = "圣诞桌面Windows版/" + rel
        src = os.path.join(pkg, rel)
        zi = zipfile.ZipInfo.from_file(src, name)
        zi.compress_type = zipfile.ZIP_DEFLATED
        u = name.encode("utf-8")
        zi.extra = struct.pack("<HHBI", 0x7075, 5 + len(u), 1, zlib.crc32(name.encode("gbk")) & 0xffffffff) + u
        with open(src, "rb") as fh:
            z.writestr(zi, fh.read())
os.replace(tmp, out)
print(out, os.path.getsize(out))
