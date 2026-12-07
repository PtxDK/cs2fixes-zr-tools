using System.Drawing;
using Nvm.Routes;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.Modules.Timers;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private RouteGraph routeGraph=new(Array.Empty<GraphPoint>(),Array.Empty<int[]>());
 private string routeCacheMap="",routeCacheStamp="";
 private SavedRoutePoint[] routeCache=Array.Empty<SavedRoutePoint>();
 private readonly HashSet<ulong> routeViewers=new();
 private HashSet<int> routeViewerSlots=new();
 private readonly List<CBeam> routeBeams=new();
 private CounterStrikeSharp.API.Modules.Timers.Timer? routeMarkerTimer;
 private bool routeMarkersDirty=true;
 private SavedRoutePoint[] CurrentRoutePoints(){
  string map=Server.MapName;
  if(string.IsNullOrWhiteSpace(map))return Array.Empty<SavedRoutePoint>();
  try {
   string path=RouteDraftPath(map);var file=new FileInfo(path);
   string stamp=file.Exists?$"{file.LastWriteTimeUtc.Ticks}:{file.Length}":"missing";
   if(routeCacheMap!=map||routeCacheStamp!=stamp){
    routeCacheMap=map;routeCacheStamp=stamp;routeCache=Array.Empty<SavedRoutePoint>();routeMarkersDirty=true;
    try{var d=LoadRouteDraft(map,path);routeGraph=RouteGraph.Parse(System.Text.Json.JsonSerializer.Serialize(d,RouteJson),map);routeCache=d.Points.ToArray();}catch(Exception e){Console.WriteLine("[ZRTools] Route tools: "+e.Message);}
   }
  }catch(Exception e){Console.WriteLine("[ZRTools] Route tools: "+e.Message);routeCache=Array.Empty<SavedRoutePoint>();}
  return routeCache;
 }
 private void InvalidateRouteTools(){routeCacheMap=routeCacheStamp="";routeMarkersDirty=true;}
 private void RouteToolsChanged(){InvalidateRouteTools();RefreshAutoBotsDefault();UpdateRouteMarkers();}
 private void RegisterRouteMarkers(){
  AddCommand("css_zr_route_arrows","Toggle private route direction markers",(p,c)=>{if(p!=null&&CanManage(p)){ToggleRouteMarkers(p);}});
  AddCommand("css_zrroutearrows","Toggle private route direction markers",(p,c)=>{if(p!=null&&CanManage(p)){ToggleRouteMarkers(p);}});
  RegisterListener<Listeners.CheckTransmit>(list=>{
   foreach(var (info,player) in list){
    if(player!=null&&routeViewerSlots.Contains(player.Slot))continue;
    foreach(var beam in routeBeams)if(beam.IsValid)info.TransmitEntities.Remove(beam);
   }
  });
  RegisterListener<Listeners.OnMapStart>(_=>{ClearRouteMarkers();routeViewers.Clear();routeViewerSlots=new();InvalidateRouteTools();});
  RegisterListener<Listeners.OnMapEnd>(()=>{ClearRouteMarkers();routeViewers.Clear();routeViewerSlots=new();});
  RegisterEventHandler<EventRoundStart>((e,i)=>{routeMarkersDirty=true;Server.NextWorldUpdate(UpdateRouteMarkers);return HookResult.Continue;});
  routeMarkerTimer=AddTimer(1,UpdateRouteMarkers,TimerFlags.REPEAT);
 }
 private object RouteMarkersMenu(CCSPlayerController admin){
  var menu=api!.CreateMenuWithBack("Bot route arrows","zr_tools",admin);
  api.AddMenuOption(menu,routeViewers.Contains(admin.SteamID)?"Hide route arrows":"Show route arrows",p=>{if(!CanManage(p))return;ToggleRouteMarkers(p);api.OpenMenu(RouteMarkersMenu(p),p);});
  api.AddMenuOption(menu,$"Saved points: {CurrentRoutePoints().Length}; ends are orange X; splits show each exit",_=>{},true);
  return menu;
 }
 private void ToggleRouteMarkers(CCSPlayerController admin){
  if(!routeViewers.Remove(admin.SteamID))routeViewers.Add(admin.SteamID);
  routeMarkersDirty=true;UpdateRouteMarkers();
  admin.PrintToChat(ChatText.Prefix+(routeViewers.Contains(admin.SteamID)?"Route arrows ON (visible only to enabled admins).":"Route arrows OFF."));
 }
 private void UpdateRouteMarkers(){
  var points=CurrentRoutePoints();
  var viewers=Utilities.GetPlayers().Where(p=>p.IsValid&&routeViewers.Contains(p.SteamID)&&CanManage(p)).ToArray();
  routeViewers.IntersectWith(viewers.Select(p=>p.SteamID));routeViewerSlots=viewers.Select(p=>p.Slot).ToHashSet();
  if(viewers.Length==0){ClearRouteMarkers();return;}
  if(!routeMarkersDirty&&routeBeams.All(b=>b.IsValid))return;
  ClearRouteMarkers();routeMarkersDirty=false;
  if(points.Length+routeGraph.Next.Sum(e=>Math.Max(0,e.Length-1))>512){Console.WriteLine("[ZRTools] Route visualization limited to 512 points; route playback is unchanged.");return;}
  for(int i=0;i<points.Length;i++){
   var p=points[i];
   foreach(int next in routeGraph.Next[i].Length==0?new[]{-1}:routeGraph.Next[i]){
   var n=next>=0?points[next]:null;
   var lines=RouteArrow.Lines(p.X,p.Y,p.Z,n?.X,n?.Y,p.Yaw);
   foreach(var line in lines){
    var beam=Utilities.CreateEntityByName<CBeam>("beam");if(beam==null)continue;
    beam.Render=n==null?Color.Orange:routeGraph.Next[i].Length>1?Color.Yellow:Color.Cyan;beam.Width=2;beam.EndWidth=2;
    beam.Teleport(new Vector(line.X1,line.Y1,line.Z),new QAngle(0,0,0),null);
    beam.EndPos.X=line.X2;beam.EndPos.Y=line.Y2;beam.EndPos.Z=line.Z;beam.DispatchSpawn();routeBeams.Add(beam);
   }
   }
  }
 }
 private void ClearRouteMarkers(){foreach(var beam in routeBeams)if(beam.IsValid)beam.Remove();routeBeams.Clear();routeMarkersDirty=true;}
}