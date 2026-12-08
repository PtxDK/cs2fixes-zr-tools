using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Commands;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private readonly BulletDamageState bulletDamage=new();
 private long scaledBulletHits;
 private float lastBulletDamageLog=-100;
 private bool CanSetBulletDamage(CCSPlayerController p)=>p.IsValid&&!p.IsBot&&AdminManager.PlayerHasPermissions(p,"@css/cheats");
 private bool BulletDamageEnabled(CCSPlayerController p)=>bulletDamage.Enabled(p.Handle,CanSetBulletDamage(p));
 private void SetBulletDamage(CCSPlayerController p,bool enabled){
  if(!CanSetBulletDamage(p))return;bulletDamage.SetSelf(p.Handle,enabled);
  p.PrintToChat(ChatText.Prefix+$"Your bullet damage multiplier: {(enabled?1000:1)}x (resets on map change).");
 }
 private void SetAllBulletDamage(CCSPlayerController admin,bool enabled){
  if(!CanSetBulletDamage(admin))return;
  var players=Utilities.GetPlayers().Where(p=>p.IsValid&&!p.IsHLTV).ToArray();bulletDamage.SetAll(players.Select(p=>p.Handle),enabled);
  foreach(var player in players.Where(p=>!p.IsBot))player.PrintToChat(ChatText.Prefix+$"An admin set bullet damage to {(enabled?1000:1)}x for all connected players (this map).");
  Console.WriteLine($"[ZRTools] BULLET DAMAGE ALL admin={admin.SteamID}; multiplier={(enabled?1000:1)}; connected={players.Length}");
 }
 private void BulletDamageCommand(CCSPlayerController? player,CommandInfo info,bool everyone){
  if(player==null){info.ReplyToCommand($"[ZRTools] bullet_damage_targets_active={bulletDamage.Any}; scaled_bullet_hits={scaledBulletHits}. Use the multiplier commands in-game.");return;}
  if(!CanSetBulletDamage(player)){info.ReplyToCommand(ChatText.Error("You need the Fun Commands permission (@css/cheats)."));return;}
  string value=info.ArgCount>1?info.GetArg(1).ToLowerInvariant():"toggle";
  if(value=="status"){info.ReplyToCommand(ChatText.Prefix+$"Your bullet damage: {(BulletDamageEnabled(player)?1000:1)}x; scaled hits: {scaledBulletHits}.");return;}
  if(everyone&&value=="toggle"){info.ReplyToCommand("Usage: !damagemultiplier_all 1000 or !damagemultiplier_all 1");return;}
  bool enabled=value=="1000"||value=="toggle"&&!BulletDamageEnabled(player);
  if(value is not ("1000" or "1" or "off" or "toggle")){info.ReplyToCommand(everyone?"Usage: !damagemultiplier_all 1000|1":"Usage: !damagemultiplier 1000|1 (no argument toggles)");return;}
  if(everyone)SetAllBulletDamage(player,enabled);else SetBulletDamage(player,enabled);
 }
 private object BulletDamageMenu(CCSPlayerController admin,bool everyone){
  var menu=api!.CreateMenuWithBack(everyone?"All connected players: bullet damage":$"My bullet damage: {(BulletDamageEnabled(admin)?1000:1)}x","fun",admin);
  api.AddMenuOption(menu,everyone?"Set all connected players to 1000x":"Set my bullets to 1000x",p=>{if(everyone)SetAllBulletDamage(p,true);else SetBulletDamage(p,true);api.OpenMenu(BulletDamageMenu(p,everyone),p);});
  api.AddMenuOption(menu,everyone?"Restore everyone to normal (1x)":"Restore my bullets to normal (1x)",p=>{if(everyone)SetAllBulletDamage(p,false);else SetBulletDamage(p,false);api.OpenMenu(BulletDamageMenu(p,everyone),p);});
  return menu;
 }
 private void RegisterBulletDamageMenus(){
  api!.RegisterMenu("fun","zr_bullet_damage","My bullet damage multiplier",(Func<CCSPlayerController,object>)(p=>BulletDamageMenu(p,false)),"@css/cheats","css_damagemultiplier");
  api.RegisterMenu("fun","zr_bullet_damage_all","All players: bullet damage multiplier",(Func<CCSPlayerController,object>)(p=>BulletDamageMenu(p,true)),"@css/cheats","css_damagemultiplier_all");
  Console.WriteLine("[ZRTools] Registered Fun > bullet damage multiplier (self / all connected). Default 1x.");
 }
 private void RegisterBulletDamageTools(){
  RegisterListener<Listeners.OnMapStart>(_=>{bulletDamage.Reset();scaledBulletHits=0;});RegisterListener<Listeners.OnMapEnd>(bulletDamage.Reset);
  RegisterListener<Listeners.OnClientDisconnect>(slot=>{var p=Utilities.GetPlayerFromSlot(slot);if(p is {IsValid:true})bulletDamage.Remove(p.Handle);});
  foreach(string command in new[]{"css_damage_multiplier","css_damagemultiplier"})AddCommand(command,"Toggle your bullets between normal and 1000x for this map",(p,c)=>BulletDamageCommand(p,c,false));
  foreach(string command in new[]{"css_damage_multiplier_all","css_damagemultiplier_all"})AddCommand(command,"Set all connected players' bullets to 1000x or 1x for this map",(p,c)=>BulletDamageCommand(p,c,true));
  RegisterListener<Listeners.OnEntityTakeDamagePre>((entity,info)=>{
   if(!bulletDamage.Any||(info.BitsDamageType&(DamageTypes_t.DMG_BULLET|DamageTypes_t.DMG_BUCKSHOT))==0)return HookResult.Continue;
   var attacker=info.Attacker.Value;if(attacker is not {IsValid:true}||attacker.DesignerName!="player")return HookResult.Continue;
   var player=Utilities.GetPlayers().FirstOrDefault(p=>p.IsValid&&p.PlayerPawn.Value is {IsValid:true} pawn&&pawn.Handle==attacker.Handle);
   if(player==null)return HookResult.Continue;
   float original=info.Damage,scaled=BulletDamageState.Scale(original,(uint)info.BitsDamageType,BulletDamageEnabled(player));if(scaled==original)return HookResult.Continue;
   info.Damage=scaled;scaledBulletHits++;
   if(Server.CurrentTime-lastBulletDamageLog>=1){lastBulletDamageLog=Server.CurrentTime;Console.WriteLine($"[ZRTools] BULLET DAMAGE player={player.PlayerName}; target={entity.DesignerName}#{entity.Index}; original={original:F2}; scaled={scaled:F2}");}
   return HookResult.Continue;
  });
 }
}
