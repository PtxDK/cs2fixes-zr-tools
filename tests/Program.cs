using Nvm.ZRTools;
var state=new ImmunityState();
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
Check(!state.Enabled(1,true,false),"off by default");
state.Set(1,true);Check(state.Enabled(1,true,false),"session opt-in");
Check(!state.Enabled(2,true,false),"does not grant another player immunity");
Check(!state.Enabled(1,false,false),"permission removal revokes active immunity");
state.ResetMap();Check(!state.Enabled(1,true,false),"map restores OFF default");
Check(state.Enabled(1,true,true),"explicit admin default ON");
state.Set(1,false);Check(!state.Enabled(1,true,true),"temporary OFF overrides ON default");
state.ResetMap();Check(state.Enabled(1,true,true),"map restores configured ON default");
Check(!state.Enabled(1,false,true),"ON default never bypasses eligibility");

if(args.Length==2) {
 var symbols=ElfSymbols.Read(File.ReadAllBytes(args[0]));
 using var json=System.Text.Json.JsonDocument.Parse(File.ReadAllText(args[1]));
 foreach(var fn in json.RootElement.GetProperty("functions").EnumerateObject()) {
  var symbol=fn.Value.GetProperty("symbol").GetString()!;
  Check(symbols[symbol]==fn.Value.GetProperty("offset").GetInt64(),"ELF resolves "+fn.Name+" independently of reference fingerprint");
 }
}
try {ElfSymbols.Read(new byte[64]);throw new Exception("Invalid ELF accepted");}catch(InvalidDataException){Console.WriteLine("PASS invalid ELF rejected");}
var guard=new DebugWinGuard();
Check(!guard.IsActive,"normal gameplay win checks enabled");
guard.Run(()=>{Check(guard.IsActive,"debug conversion owns win guard");guard.Run(()=>Check(guard.IsActive,"nested conversion retains guard"));Check(guard.IsActive,"nested exit preserves outer guard");});
Check(!guard.IsActive,"conversion exit restores normal win checks");
try {guard.Run(()=>throw new InvalidOperationException("test"));}catch(InvalidOperationException){}
Check(!guard.IsActive,"exception restores normal win checks");

Check(InitialInfectionPlan.HumanSlots(1,1,7,1,2)==0,"one zombie bot fills one infection slot");
Check(InitialInfectionPlan.HumanSlots(3,1,7,2,2)==1,"two required: one bot and one human");
Check(InitialInfectionPlan.HumanSlots(3,2,7,2,2)==0,"two bots fill both infection slots");
Check(InitialInfectionPlan.HumanSlots(20,1,7,1,2)==2,"ratio-derived quota subtracts existing bot");
Check(InitialInfectionPlan.HumanSlots(1,1,7,3,2)==1,"human remainder limited to eligible humans");
Check(InitialInfectionPlan.HumanSlots(1,1,7,2,3)==0,"minimum population still applies");

foreach(var (humans,expected) in new[]{(0,0),(1,1),(2,1),(3,2),(4,3),(5,4),(6,5),(7,6),(8,5),(9,4),(10,3),(11,2),(12,1),(13,0),(14,0),(64,0)})Check(AutoBotPopulation.DesiredBots(humans)==expected,$"auto bots: {humans} humans -> {expected} bots");
for(int humans=0;humans<=64;humans++){int bots=AutoBotPopulation.DesiredBots(humans);Check(bots>=0&&(humans>=13?bots==0:humans+bots<=13),$"auto bot population boundary at {humans}");}
Check(AutoBotPopulation.DesiredBots(-1)==0,"negative population cannot spawn bots");

Check(AutoBotPopulation.Enabled(true,false,1,null),"one route point enables auto bots");
Check(!AutoBotPopulation.Enabled(true,true,0,null),"empty route disables auto bots");
Check(AutoBotPopulation.Enabled(true,false,0,true),"manual enable overrides empty route");
Check(!AutoBotPopulation.Enabled(true,true,5,false),"manual disable overrides populated route");
Check(!AutoBotPopulation.Enabled(false,false,5,null),"configured false overrides route default");
Check(AutoBotPopulation.Enabled(false,true,0,null),"configured true enables empty route");
var arrow=RouteArrow.Lines(0,0,0,100,0,0);
Check(arrow.Length==2&&arrow.All(l=>l.X2==18&&l.Y2==0&&l.X1==-18&&l.Z==12),"V tip points forward along X");
Check(arrow[0].Y1==-arrow[1].Y1,"V arms are symmetric");
var north=RouteArrow.Lines(0,0,0,0,100,0);
Check(north.All(l=>l.X2==0&&l.Y2==18),"V tip points forward along Y");
var fallback=RouteArrow.Lines(0,0,0,0,0,float.NaN);
Check(fallback.All(l=>float.IsFinite(l.X1)&&float.IsFinite(l.Y1)&&l.X2==18),"duplicate or vertical points have finite fallback");
Check(RouteArrow.Lines(0,0,0,null,null,0).Length==2,"terminal point has X marker");
