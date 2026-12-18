from pathlib import Path
import math,json,sys
d=Path(sys.argv[1]) if len(sys.argv)>1 else Path('.')
from collections import Counter
def evaluate(i,name):
 p=json.loads((d/'routes'/(name+'.draft.json')).read_text())
 pts=p['points']; main=max((r['points'] for r in p['routes']),key=len);ix={v+1:k for k,v in enumerate(main)}
 rows=[json.loads(l) for l in (d/f'{i}.jsonl').read_text().splitlines() if l.endswith(']')]
 slow=Counter();resets=Counter();prev={};tops=set();attach=set();peak={};done=set();zmax=0;last=0;ztime=0;blocked=set();stages=Counter()
 for t,row in enumerate(rows):
  if t<12:continue
  bots={v['userid']:v for v in row if v['alive'] and v['team']==2 and v['pos']}
  if not prev and len(bots)<26:continue
  jumps={k for k in bots if k in prev and math.dist(bots[k]['pos'],prev[k]['pos'])>570}
  if len(jumps)>=8:break
  last=t;zmax=max(zmax,len(bots));ztime+=1
  for k,v in bots.items():
   x,y,z=v['pos'];target=v['target']
   if k in jumps:
    resets[prev[k]['target']]+=1;attach.discard(k)
    if name.find('moria')<0:blocked.add(k)
   if v.get('waiting') or v['queued']:continue
   if v['velocity']<36 and not v['finished'] and target:slow[target]+=1
   if k not in blocked and target in ix:peak[k]=max(peak.get(k,0),ix[target])
   if k not in blocked and v['finished']:done.add(k)
   if 'moria' in name and -3650<y<-2650 and (1550<x<1880 or 2310<x<2600):
    if v['move']=='MOVETYPE_LADDER' and z<1000:attach.add(k)
    if k in attach and z>2135 and y<-3500 and v['move']=='MOVETYPE_WALK':tops.add(k)
  prev=bots
 result=dict(run=i,map=name,zombies=zmax,last=last,seconds=ztime,slow=slow.most_common(5),jumps=resets.most_common(4),warps=resets.total(),deck=len(tops),finished=len(done),mainlen=len(main),milestones=[sum(v>=q*(len(main)-1) for v in peak.values()) for q in [.25,.5,.75,.9]])
 print(result,flush=True)
 return result
def physical(i):
 goals=([1935,-7276,210],[-844,-7892,-126],[4749,2134,-793],[-5096,-9691,1498])[min(3,(i-4)//3)]
 hit=set();prev={};excluded=set()
 for t,l in enumerate((d/f'{i}.jsonl').read_text().splitlines()):
  if t<12 or not l.endswith(']'):continue
  bots={v['userid']:v['pos'] for v in json.loads(l) if v['alive'] and v['team']==2 and v['pos']}
  if not prev and len(bots)<26:continue
  jumps={k for k in bots if k in prev and math.dist(bots[k],prev[k])>570}
  if len(jumps)>=8:break
  excluded.update(jumps)
  for k,pos in bots.items():
   if k not in excluded and math.dist(pos,goals)<165:hit.add(k)
  prev=bots
 return len(hit)
def raccoon(i):
 groups=[set() for _ in range(4)]
 excluded=set();prev={}
 for t,l in enumerate((d/f'{i}.jsonl').read_text().splitlines()):
  if t<12 or not l.endswith(']'):continue
  bots={v['userid']:v['pos'] for v in json.loads(l) if v['alive'] and v['team']==2 and v['pos']}
  if not prev and len(bots)<26:continue
  jumps={k for k in bots if k in prev and math.dist(bots[k],prev[k])>570}
  if len(jumps)>=8:break
  excluded.update(jumps)
  for k,(x,y,z) in bots.items():
   if k in excluded:continue
   for group,ok in zip(groups,[y<-800,y<-1600,y<-3000 and z>280,y<-3100 and z>750]):
    if ok:group.add(k)
  prev=bots
 return list(map(len,groups))
def rides(i):
 seen=set();board=set()
 for t,l in enumerate((d/f'{i}.jsonl').read_text().splitlines()):
  if t<26 or not l.endswith(']'):continue
  for v in json.loads(l):
   if v['team']!=2 or not v['pos']:continue
   k=v['userid'];x,y,z=v['pos']
   if abs(x)<251 and -3850<y<-3555:
    if 310<z<450:board.add(k)
    if k in board and z>750:seen.add(k)
 return len(board),len(seen)
