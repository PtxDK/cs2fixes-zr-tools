using Nvm.ZRTools;
public static class BulletDamageTests {
 public static void Run(Action<bool,string> check){
  var state=new BulletDamageState();check(!state.Enabled(1,true),"bullet multiplier defaults off");
  state.SetSelf(1,true);check(state.Enabled(1,true)&&!state.Enabled(2,true),"self boost does not affect other players");
  check(!state.Enabled(1,false)&&!state.Enabled(1,true),"permission removal revokes self multiplier");
  state.SetAll(new nint[]{1,2},true);check(state.Enabled(1,false)&&state.Enabled(2,false),"all-player grant includes connected nonadmins");
  check(!state.Enabled(3,true),"all-player command does not boost future connections");
  state.SetSelf(1,false);check(!state.Enabled(1,true)&&state.Enabled(2,false),"self restore overrides own all-player grant");
  state.Remove(2);check(!state.Enabled(2,false),"disconnect removes multiplier before slot reuse");
  state.SetSelf(1,true);state.SetAll(new nint[]{2},true);state.SetAll(Array.Empty<nint>(),false);check(!state.Any,"restore all clears both self and all-player grants");
  state.SetAll(new nint[]{1,2},true);state.Reset();check(!state.Any,"map reset restores normal bullet damage");
  check(BulletDamageState.Scale(32,2,true)==32000,"bullets receive exactly 1000x damage");
  check(BulletDamageState.Scale(10,0x800,true)==10000,"shotgun pellets receive bullet multiplier");
  check(BulletDamageState.Scale(32,0x80002,true)==32000,"headshot bullet flags preserve multiplier");
  check(BulletDamageState.Scale(32,2,false)==32,"ordinary players retain normal damage");
  check(BulletDamageState.Scale(32,0x40,true)==32&&BulletDamageState.Scale(32,4,true)==32&&BulletDamageState.Scale(32,8,true)==32,"grenades, knife and fire are not multiplied");
  check(BulletDamageState.Scale(0,2,true)==0&&BulletDamageState.Scale(-10,2,true)==-10&&BulletDamageState.Scale(float.MaxValue,2,true)==float.MaxValue,"invalid or overflowed damage is not amplified");
 }
}
