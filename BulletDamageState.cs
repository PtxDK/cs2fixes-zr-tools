namespace Nvm.ZRTools;
public sealed class BulletDamageState {
 private readonly HashSet<nint> self=new(),all=new();
 public bool Any=>self.Count+all.Count>0;
 public void SetSelf(nint key,bool enabled){if(enabled)self.Add(key);else{self.Remove(key);all.Remove(key);}}
 public void SetAll(IEnumerable<nint> connected,bool enabled){all.Clear();if(enabled)all.UnionWith(connected);else self.Clear();}
 public void Remove(nint key){self.Remove(key);all.Remove(key);}
 public void Reset(){self.Clear();all.Clear();}
 public bool Enabled(nint key,bool eligible){if(!eligible)self.Remove(key);return all.Contains(key)||self.Contains(key);}
 public static float Scale(float damage,uint types,bool enabled){
  if(!enabled||(types&0x802)==0||(types&0x4C)!=0||!float.IsFinite(damage)||damage<=0)return damage;
  float scaled=damage*1000;return float.IsFinite(scaled)?scaled:damage;
 }
}
