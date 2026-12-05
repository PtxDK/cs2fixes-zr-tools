"""Generate a candidate compatibility manifest. Source review and live validation remain mandatory."""
import argparse,hashlib,json,struct,subprocess
from pathlib import Path
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('binary',type=Path)
args=parser.parse_args();data=args.binary.read_bytes()
assert data[:6]==b'\x7fELF\x02\x01','Expected little-endian ELF64'
required={
 'ZR_Infect':'_Z9ZR_InfectP19CCSPlayerControllerS0_b',
 'ZR_InfectMotherZombie':'_Z21ZR_InfectMotherZombieP19CCSPlayerControllerSt6vectorIP10SpawnPointSaIS3_EE',
 'ZR_InitialInfection':'_Z19ZR_InitialInfectionv',
 'ZR_Cure':'_Z7ZR_CureP19CCSPlayerController',
 'ZR_EndRound':'_Z11ZR_EndRoundi',
 'ZR_OnPlayerSpawn':'_Z16ZR_OnPlayerSpawnP19CCSPlayerController',
}
symbols={}
for line in subprocess.check_output(['nm','--defined-only',str(args.binary)],text=True).splitlines():
 parts=line.split()
 if len(parts)==3:symbols[parts[2]]=int(parts[0],16)
phoff=struct.unpack_from('<Q',data,32)[0];phsize,phnum=struct.unpack_from('<HH',data,54)
entries={}
for name,symbol in required.items():
 address=symbols[symbol]
 for i in range(phnum):
  kind,flags,off,va,_,size,_,_=struct.unpack_from('<IIQQQQQQ',data,phoff+i*phsize)
  if kind==1 and flags&1 and va<=address<va+size:
   entry=data[off+address-va:off+address-va+32];break
 else:raise ValueError('Function not in executable segment: '+name)
 assert len(entry)==32 and data.count(entry)==1,'Entry fingerprint is not unique: '+name
 entries[name]={'symbol':symbol,'offset':address,'signature':' '.join(f'{v:02X}' for v in entry)}
print(json.dumps({'sha256':hashlib.sha256(data).hexdigest(),'functions':entries},indent=2))
