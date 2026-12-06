"""Validate tracked standalone NAV meshes and provenance before release packaging."""
from pathlib import Path
import hashlib,json,re,struct

def validated_meshes(directory):
 for nav in sorted(Path(directory).glob('*.nav')):
  metadata=nav.with_name(nav.name+'.metadata.json');m=json.loads(metadata.read_text(encoding='utf-8-sig'));data=nav.read_bytes()
  if not re.fullmatch(r'[A-Za-z0-9_-]+',nav.stem) or m['map']!=nav.stem:raise ValueError('NAV map/name mismatch: '+nav.name)
  if len(data)<256 or struct.unpack_from('<I',data)[0]!=0xFEEDFACE:raise ValueError('Invalid NAV header: '+nav.name)
  version=struct.unpack_from('<I',data,4)[0]
  if version not in (35,36) or int(m['version'])!=version or int(m['areas'])<=0:raise ValueError('Invalid NAV version/areas: '+nav.name)
  if int(m['bytes'])!=len(data) or m['sha256'].lower()!=hashlib.sha256(data).hexdigest():raise ValueError('NAV checksum/size mismatch: '+nav.name)
  yield nav,metadata,m

if __name__=='__main__':
 import argparse
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('directory',type=Path);args=p.parse_args()
 for nav,metadata,m in validated_meshes(args.directory):print(f'{nav.name}: {m["areas"]} areas, SHA256 {m["sha256"]}')
