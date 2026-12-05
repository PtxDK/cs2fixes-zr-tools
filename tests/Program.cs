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
