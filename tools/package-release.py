"""Package prebuilt, tested ZRTools files without bundling shared API assemblies or server config."""
import argparse,hashlib,zipfile
from pathlib import Path
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--build-dir',type=Path,default=Path('dist'))
parser.add_argument('--output-dir',type=Path,default=Path('artifacts'))
parser.add_argument('--nav-build-dir',type=Path,default=Path('navigation/dist'))
args=parser.parse_args();root=Path(__file__).resolve().parents[1]
args.output_dir.mkdir(parents=True,exist_ok=True)
archive=args.output_dir/'ZRTools-linux-x64.zip'
files={f'addons/counterstrikesharp/plugins/ZRTools/{name}':args.build_dir/name for name in ['ZRTools.dll','ZRTools.deps.json','compatibility.json']}
files.update({f'addons/counterstrikesharp/plugins/ZRToolsNavigation/{name}':args.nav_build_dir/name for name in ['ZRToolsNavigation.dll','ZRToolsNavigation.deps.json']})
files.update({name:root/name for name in ['README.md','CHANGELOG.md','TESTING.md','LICENSE','THIRD_PARTY_NOTICES.md']})
for folder in ('Admin', 'Bots', 'Core', 'Routes', 'Trials', 'navigation', 'tools'):
 guide = folder + '/README.md'
 files[guide] = root / guide
files['LICENSE.BotNavigation']=root/'navigation/LICENSE'
files['tools/score_trials.py']=root/'tools/score_trials.py'
for folder in ['docs','config-examples','examples']:
 for path in (root/folder).rglob('*'):
  if path.is_file():files[path.relative_to(root).as_posix()]=path
from validate_navmeshes import validated_meshes
for nav,metadata,info in validated_meshes(root/'navmeshes'):
 files['maps/'+nav.name]=nav
 files['maps/'+metadata.name]=metadata
with zipfile.ZipFile(archive,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
 for name,path in sorted(files.items()):
  data=path.read_bytes()
  if not data:raise ValueError('Empty release file: '+str(path))
  entry=zipfile.ZipInfo(name,date_time=(2026,12,5,0,0,0));entry.compress_type=zipfile.ZIP_DEFLATED;entry.external_attr=0o100644<<16
  z.writestr(entry,data)
with zipfile.ZipFile(archive) as z:
 assert z.testzip() is None
 assert set(z.namelist())==set(files)
digest=hashlib.sha256(archive.read_bytes()).hexdigest()
(args.output_dir/'SHA256SUMS').write_text(f'{digest}  {archive.name}\n')
print(f'{archive.name}: sha256:{digest}')
