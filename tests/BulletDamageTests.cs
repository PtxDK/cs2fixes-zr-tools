using Nvm.ZRTools;
public static class BulletDamageTests {
 public static void Run(Action<bool,string> check){
  MapAudioTests.Run(check);
  AttackPointTests.Run(check);
  StuckAndAimTests.Run(check);
  BoundedRecoveryTests.Run(check);
  check(AutoBotPopulation.WithManual(1,1)==2,"manual bot survives alongside one automatic bot");
  check(AutoBotPopulation.WithManual(3,2)==4,"manual bots add to automatic target rather than disabling it");
  check(AutoBotPopulation.WithManual(1,1,13,false)==1,"spectator-only manual test works with automatic population disabled");
  check(AutoBotPopulation.WithManual(0,3)==0,"manual bots do not keep empty server populated");
  check(AutoBotPopulation.WithManual(12,5)==1&&AutoBotPopulation.WithManual(13,5)==0,"manual extras respect population cap");
  check(AutoBotPopulation.WithManual(1,int.MaxValue)==12,"large manual count cannot overflow quota");

  var state=new BulletDamageState();check(state.Multiplier(1,true)==1,"bullet multiplier defaults to one");
  state.SetSelf(1,2.5);check(state.Multiplier(1,true)==2.5&&state.Multiplier(2,true)==1,"self fractional multiplier does not affect other players");
  check(state.Multiplier(1,false)==1&&state.Multiplier(1,true)==1,"permission removal revokes self multiplier");
  state.SetAll(new nint[]{1,2},7.25);check(state.Multiplier(1,false)==7.25&&state.Multiplier(2,false)==7.25,"all-player grant stores numeric multiplier for connected nonadmins");
  check(state.Multiplier(3,true)==1,"all-player command excludes future connections");
  state.SetSelf(1,1);check(state.Multiplier(1,true)==1&&state.Multiplier(2,false)==7.25,"personal restore removes own all-player grant");
  state.SetSelf(2,3);check(state.Multiplier(2,true)==3,"personal numeric setting overrides own all-player grant");
  state.Remove(2);check(state.Multiplier(2,true)==1,"disconnect clears multiplier before slot reuse");
  state.SetSelf(1,5);state.SetAll(new nint[]{2},9);state.SetAll(Array.Empty<nint>(),1);check(!state.Any,"restore all clears every numeric grant");
  state.SetAll(new nint[]{1,2},1000);state.Reset();check(!state.Any,"map reset restores normal bullet damage");
  check(BulletDamageState.Scale(32,2,1000)==32000,"legacy 1000x remains supported");
  check(BulletDamageState.Scale(32,2,2.5)==80,"fractional multiplier is applied arithmetically");
  check(BulletDamageState.Scale(32,2,.25)==8,"multipliers below one reduce bullet damage");
  state.SetSelf(1,0);check(state.Any&&state.Multiplier(1,true)==0&&BulletDamageState.Scale(32,2,0)==0,"zero multiplier is retained and suppresses bullet damage");
  check(BulletDamageState.Scale(10,0x800,3)==30&&BulletDamageState.Scale(32,0x80002,2)==64,"pellets and headshots support numeric multipliers");
  check(BulletDamageState.Scale(32,2,1)==32,"normal multiplier keeps original damage");
  check(BulletDamageState.Scale(32,0x40,5)==32&&BulletDamageState.Scale(32,4,5)==32&&BulletDamageState.Scale(32,8,5)==32,"grenade knife and fire damage remain unchanged");
  check(BulletDamageState.TryMultiplier("2.5",out var fraction)&&fraction==2.5&&BulletDamageState.TryMultiplier("25000",out var large)&&large==25000,"numeric command parser accepts decimals and arbitrary magnitudes");
  check(BulletDamageState.TryMultiplier("1e300",out var huge)&&huge==1e300&&BulletDamageState.Scale(32,2,huge)==1_000_000_000,"large finite multiplier avoids native damage overflow");
  check(!BulletDamageState.TryMultiplier("-1",out _)&&!BulletDamageState.TryMultiplier("NaN",out _)&&!BulletDamageState.TryMultiplier("Infinity",out _)&&!BulletDamageState.TryMultiplier("abc",out _),"negative nonfinite and nonnumeric input is rejected");
  check(BulletDamageState.Scale(0,2,2)==0&&BulletDamageState.Scale(-10,2,2)==-10,"nonpositive original damage is preserved");
  bool invalid=false;try{state.SetAll(new nint[]{1},double.NaN);}catch(ArgumentOutOfRangeException){invalid=true;}check(invalid,"invalid grant cannot corrupt multiplier state");
 }
}
