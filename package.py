from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
from shutil import copyfile
import json
import hashlib
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parent
out = root.parent / '发版'
mod = root / 'LookupAnything'
dest = out / mod.name
version = ET.parse(mod/'LookupAnything.csproj').findtext('.//Version')
name = 'LookupAnything-Android-Enhanced-' + version
files = [root/'LICENSE',root/'安卓说明.md',mod/'config.json',mod/'bin/Release/LookupAnything.dll']
files += [p for d in ['assets','i18n'] for p in (mod/d).rglob('*') if p.is_file()]
dest.mkdir(parents=True,exist_ok=True)
paths = []
for p in files:
    path = dest / (p.relative_to(mod) if mod in p.parents and 'bin' not in p.parts else p.name)
    path.parent.mkdir(parents=True,exist_ok=True)
    copyfile(p,path)
    paths.append(path)
manifest = dest/'manifest.json'
manifest.write_text((mod/'manifest.json').read_text(encoding='utf-8-sig').replace('%ProjectVersion%', version),encoding='utf-8')
paths.append(manifest)
data=json.loads(manifest.read_text())
assert data['UniqueID']=='Pathoschild.LookupAnything' and (dest/data['EntryDll']).read_bytes()[:2]==b'MZ'
config = json.loads((dest/'config.json').read_text())
assert config['AndroidMode']=='Manual' and config['PauseTimeDuringLookup'] is True
source = [root/p for p in ['Directory.Build.props','Directory.Packages.props','LICENSE','安卓说明.md','package.py','build.txt','待开发清单.md']]
source += [p for d in ['LookupAnything','Common','TouchTests'] for p in (root/d).rglob('*') if p.is_file() and not {'bin','obj'}.intersection(p.relative_to(root).parts)]
with (out/'SHA256SUMS.txt').open('w') as sums:
    for suffix,items,base in [('',paths,out),('-Source',source,root)]:
        path=out/(name+suffix+'.zip')
        with ZipFile(path,'w',ZIP_DEFLATED) as z:
            for p in sorted(items):
                z.write(p,p.relative_to(base))
        with ZipFile(path) as z:
            assert z.testzip() is None
            assert all(z.read(p.relative_to(base).as_posix())==p.read_bytes() for p in items)
            assert 'LookupAnything/i18n/zh.json' in z.namelist()
            print(path,len(items),path.stat().st_size)
        print(hashlib.sha256(path.read_bytes()).hexdigest(),path.name,file=sums)
