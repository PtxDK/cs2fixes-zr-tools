using System.Text.Json;
using System.Text.RegularExpressions;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private sealed record SavedRoutePoint(float X,float Y,float Z,float Yaw,ulong AddedBy,DateTime AddedAtUtc);
 private sealed record SavedRouteDraft(int Version,string Map,List<SavedRoutePoint> Points);
 private static readonly JsonSerializerOptions RouteJson=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,WriteIndented=true};
 private string RouteDraftPath(string map) {
  if(!Regex.IsMatch(map,@"\A[A-Za-z0-9_-]+\z"))throw new InvalidOperationException("Unsupported map name.");
  return Path.GetFullPath(Path.Combine(ModuleDirectory,"../../configs/plugins/ZRTools/routes",map+".draft.json"));
 }
 private SavedRouteDraft LoadRouteDraft(string map,string path) {
  if(!File.Exists(path))return new(1,map,new());
  var draft=JsonSerializer.Deserialize<SavedRouteDraft>(File.ReadAllText(path),RouteJson);
  if(draft==null||draft.Version!=1||draft.Map!=map||draft.Points==null||draft.Points.Any(p=>p==null||!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)))throw new InvalidOperationException("Invalid existing route draft; original file preserved.");
  return draft;
 }
 private static void SaveRouteDraft(string path,SavedRouteDraft draft) {
  Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  string temporary=path+".tmp";
  File.WriteAllText(temporary,JsonSerializer.Serialize(draft,RouteJson)+Environment.NewLine);
  File.Move(temporary,path,true);
 }
 private void RegisterRoutePointCommands() {
  AddCommand("css_zrroutepoint","Save a draft route point at your crosshair",(p,c)=>{
   if(p==null||!CanManage(p))return;
   if(p.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn||pawn.AbsOrigin==null){p.PrintToChat(ChatText.Error("You must be alive to place route points."));return;}
   var hit=Trace.TraceShape(new Vector(pawn.AbsOrigin.X,pawn.AbsOrigin.Y,pawn.AbsOrigin.Z+pawn.ViewOffset.Z),pawn.EyeAngles,pawn);
   if(!hit.DidHit()||hit.IsAllSolid||hit.Normal.Z<.5f){p.PrintToChat(ChatText.Error("Aim at a floor surface to place a route point."));return;}
   var destination=new Vector(hit.EndPos.X,hit.EndPos.Y,hit.EndPos.Z+2);
   var hull=Trace.TraceHullShape(destination,destination,new Vector(-16,-16,0),new Vector(16,16,72),pawn);
   if(hull.IsAllSolid){p.PrintToChat(ChatText.Error("There is not enough room for a zombie at that point."));return;}
   try {
    string map=Server.MapName,path=RouteDraftPath(map);var draft=LoadRouteDraft(map,path);
    var last=draft.Points.LastOrDefault();
    if(last!=null&&Math.Pow(last.X-destination.X,2)+Math.Pow(last.Y-destination.Y,2)+Math.Pow(last.Z-destination.Z,2)<64){p.PrintToChat(ChatText.Error("That point is already the last route point."));return;}
    draft.Points.Add(new(destination.X,destination.Y,destination.Z,pawn.EyeAngles.Y,p.SteamID,DateTime.UtcNow));SaveRouteDraft(path,draft);RouteToolsChanged();
    p.PrintToChat($"{ChatText.Prefix}Saved route point #{draft.Points.Count} on {map}: ({destination.X:F0}, {destination.Y:F0}, {destination.Z:F0}).");
    Console.WriteLine($"[ZRTools] Route point saved: map={map}; point={draft.Points.Count}; admin={p.SteamID}; position={destination}");
   }catch(Exception e){Console.WriteLine("[ZRTools] Route point save failed: "+e.Message);p.PrintToChat(ChatText.Error("Could not save the route point; check the server log."));}
  });
  AddCommand("css_zrrouteundo","Remove the last draft route point for this map",(p,c)=>{
   if(p==null||!CanManage(p))return;
   try {
    string map=Server.MapName,path=RouteDraftPath(map);var draft=LoadRouteDraft(map,path);
    if(draft.Points.Count==0){p.PrintToChat(ChatText.Error("This map has no saved route points."));return;}
    draft.Points.RemoveAt(draft.Points.Count-1);SaveRouteDraft(path,draft);RouteToolsChanged();
    p.PrintToChat($"{ChatText.Prefix}Removed the last route point. {draft.Points.Count} points remain on {map}.");
   }catch(Exception e){Console.WriteLine("[ZRTools] Route undo failed: "+e.Message);p.PrintToChat(ChatText.Error("Could not update the route draft; check the server log."));}
  });
 }
}
