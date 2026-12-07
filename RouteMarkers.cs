using System.Drawing;
using Nvm.Routes;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.Modules.Timers;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private RouteGraph routeGraph=new(Array.Empty<GraphPoint>(),Array.Empty<int[]>());
 private SavedRoute[] routeCacheRoutes=Array.Empty<SavedRoute>();
 private string routeCacheMap="",routeCacheStamp="",routeViewSignature="";
 private SavedRoutePoint[] routeCache=Array.Empty<SavedRoutePoint>();
 private readonly HashSet<ulong> routeViewers=new();
 private Dictionary<int,HashSet<RouteMarkerEdge>> routeViewerEdges=new();
 private sealed record RouteMarkerBeam(CBeam Beam,RouteMarkerEdge Edge,bool Active);
 private readonly List<RouteMarkerBeam> routeBeams=new();
 private CounterStrikeSharp.API.Modules.Timers.Timer? routeMarkerTimer;
 private bool routeMarkersDirty=true;
 private SavedRoutePoint[] CurrentRoutePoints(){
  string map=Server.MapName;if(string.IsNullOrWhiteSpace(map))return Array.Empty<SavedRoutePoint>();
  try{
   string path=RouteDraftPath(map);var file=new FileInfo(path);string stamp=file.Exists?$"{file.LastWriteTimeUtc.Ticks}:{file.Length}":"missing";
   if(routeCacheMap!=map||routeCacheStamp!=stamp){
    routeCacheMap=map;routeCacheStamp=stamp;routeCache=Array.Empty<SavedRoutePoint>();routeCacheRoutes=Array.Empty<SavedRoute>();routeGraph=new(Array.Empty<GraphPoint>(),Array.Empty<int[]>());routeMarkersDirty=true;
    try{var d=LoadRouteDraft(map,path);routeGraph=RouteGraph.Parse(System.Text.Json.JsonSerializer.Serialize(d,RouteJson),map);routeCache=d.Points.ToArray();routeCacheRoutes=d.Routes!.ToArray();}catch(Exception e){Console.WriteLine("[ZRTools] Route tools: "+e.Message);}
   }
  }catch(Exception e){Console.WriteLine("[ZRTools] Route tools: "+e.Message);routeCache=Array.Empty<SavedRoutePoint>();}
  return routeCache;
 }
 private void InvalidateRouteTools(){routeCacheMap=routeCacheStamp="";routeMarkersDirty=true;}
 private void RouteToolsChanged(){InvalidateRouteTools();RefreshAutoBotsDefault();UpdateRouteMarkers();}
 private void RegisterRouteMarkers(){
  AddCommand("css_zr_route_arrows","Toggle private route direction markers",(p,c)=>{if(p!=null&&CanManage(p))ToggleRouteMarkers(p);});
  AddCommand("css_zrroutearrows","Toggle private route direction markers",(p,c)=>{if(p!=null&&CanManage(p))ToggleRouteMarkers(p);});
  RegisterListener<Listeners.CheckTransmit>(list=>{
   foreach(var (info,player) in list){
    HashSet<RouteMarkerEdge>? active=null;bool enabled=player!=null&&routeViewerEdges.TryGetValue(player.Slot,out active);
    foreach(var marker in routeBeams)if(marker.Beam.IsValid&&!RouteMarkerSelection.Visible(enabled,active?.Contains(marker.Edge)??false,marker.Active))info.TransmitEntities.Remove(marker.Beam);
   }
  });
  RegisterListener<Listeners.OnMapStart>(_=>{ClearRouteMarkers();routeViewers.Clear();routeViewerEdges=new();routeViewSignature="";InvalidateRouteTools();});
  RegisterListener<Listeners.OnMapEnd>(()=>{ClearRouteMarkers();routeViewers.Clear();routeViewerEdges=new();routeViewSignature="";});
  RegisterEventHandler<EventRoundStart>((e,i)=>{routeMarkersDirty=true;Server.NextWorldUpdate(UpdateRouteMarkers);return HookResult.Continue;});
  routeMarkerTimer=AddTimer(1,UpdateRouteMarkers,TimerFlags.REPEAT);
 }
 private object RouteMarkersMenu(CCSPlayerController admin){
  var menu=api!.CreateMenuWithBack("Bot route arrows","zr_tools",admin);
  api.AddMenuOption(menu,routeViewers.Contains(admin.SteamID)?"Hide route arrows":"Show route arrows",p=>{if(!CanManage(p))return;ToggleRouteMarkers(p);api.OpenMenu(RouteMarkersMenu(p),p);});
  api.AddMenuOption(menu,"Selected editing route: GREEN; other routes: BLUE",_=>{},true);
  api.AddMenuOption(menu,$"Saved points: {CurrentRoutePoints().Length}; X marks a terminal point",_=>{},true);return menu;
 }
 private void ToggleRouteMarkers(CCSPlayerController admin){
  if(!routeViewers.Remove(admin.SteamID))routeViewers.Add(admin.SteamID);routeMarkersDirty=true;UpdateRouteMarkers();
  admin.PrintToChat(ChatText.Prefix+(routeViewers.Contains(admin.SteamID)?"Route arrows ON: selected route GREEN, other routes BLUE.":"Route arrows OFF."));
 }
 private void UpdateRouteMarkers(){
  var points=CurrentRoutePoints();var viewers=Utilities.GetPlayers().Where(p=>p.IsValid&&routeViewers.Contains(p.SteamID)&&CanManage(p)).ToArray();
  routeViewers.IntersectWith(viewers.Select(p=>p.SteamID));var selections=new Dictionary<int,HashSet<RouteMarkerEdge>>();var signature=new List<string>();
  foreach(var viewer in viewers.OrderBy(p=>p.Slot)){
   string? selected=null;
   if(!pendingRoutes.Contains(viewer.SteamID)){if(editingRoutes.TryGetValue(viewer.SteamID,out var id))selected=id;else if(routeCacheRoutes.Length==1)selected=routeCacheRoutes[0].Id;}
   var route=routeCacheRoutes.FirstOrDefault(r=>r.Id==selected);selections[viewer.Slot]=RouteMarkerSelection.Edges(route?.Points??new List<int>(),routeGraph.Next);signature.Add($"{viewer.Slot}:{selected}");
  }
  routeViewerEdges=selections;string current=string.Join("|",signature);if(current!=routeViewSignature){routeMarkersDirty=true;routeViewSignature=current;}
  if(viewers.Length==0){ClearRouteMarkers();return;}
  if(!routeMarkersDirty&&routeBeams.All(b=>b.Beam.IsValid))return;ClearRouteMarkers();routeMarkersDirty=false;
  var edges=new List<RouteMarkerEdge>();for(int i=0;i<points.Length;i++){if(routeGraph.Next[i].Length==0)edges.Add(new(i,-1));else foreach(int next in routeGraph.Next[i])edges.Add(new(i,next));}
  if(edges.Count>512){Console.WriteLine("[ZRTools] Route visualization limited to 512 outgoing/terminal markers; playback is unchanged.");return;}
  var selectedEdges=selections.Values.SelectMany(e=>e).ToHashSet();
  foreach(var edge in edges){DrawRouteMarker(edge,false,points);if(selectedEdges.Contains(edge))DrawRouteMarker(edge,true,points);}
 }
 private void DrawRouteMarker(RouteMarkerEdge edge,bool active,SavedRoutePoint[] points){
  var p=points[edge.From];var next=edge.To>=0?points[edge.To]:null;
  foreach(var line in RouteArrow.Lines(p.X,p.Y,p.Z,next?.X,next?.Y,p.Yaw)){
   var beam=Utilities.CreateEntityByName<CBeam>("beam");if(beam==null)continue;beam.Render=active?Color.Lime:Color.DeepSkyBlue;beam.Width=2;beam.EndWidth=2;
   beam.Teleport(new Vector(line.X1,line.Y1,line.Z),new QAngle(0,0,0),null);beam.EndPos.X=line.X2;beam.EndPos.Y=line.Y2;beam.EndPos.Z=line.Z;beam.DispatchSpawn();routeBeams.Add(new(beam,edge,active));
  }
 }
 private void ClearRouteMarkers(){foreach(var marker in routeBeams)if(marker.Beam.IsValid)marker.Beam.Remove();routeBeams.Clear();routeMarkersDirty=true;}
}