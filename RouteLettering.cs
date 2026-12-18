using System.Drawing;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private sealed class RouteLetterGroup {public required SavedRoutePoint Point;public required ulong Viewer;public required float Yaw;public readonly List<CBeam> Beams=new();}
 private readonly List<RouteLetterGroup> routeLettering=new();
 private float RouteLetterYaw(CCSPlayerController viewer,SavedRoutePoint point){
  try{var eye=GetRouteAimView(viewer).Eye;return MathF.Atan2(point.Y-eye.Y,point.X-eye.X)*180/MathF.PI;}catch{return point.Yaw;}
 }
 private void DrawRouteLettering(RouteMarkerEdge edge,SavedRoutePoint point){
  foreach(var viewer in Utilities.GetPlayers().Where(p=>p.IsValid&&routeViewers.Contains(p.SteamID)&&CanManage(p))){
   var group=new RouteLetterGroup{Point=point,Viewer=viewer.SteamID,Yaw=RouteLetterYaw(viewer,point)};
   foreach(var line in RouteBeamText.Lines(RouteWait.Label(point.Movement),point.X,point.Y,point.Z,group.Yaw)){
    var beam=Utilities.CreateEntityByName<CBeam>("beam");if(beam==null){routeMarkersDirty=true;continue;}
    bool selected=routeViewerEdges.TryGetValue(viewer.Slot,out var edges)&&RouteMarkerSelection.PointSelected(edges,edge.From);beam.Render=selected?SelectedZombieMarker:ZombieMarker;beam.Width=beam.EndWidth=selected?.7f:.5f;
    SetRouteLetterBeam(beam,line);beam.DispatchSpawn();group.Beams.Add(beam);routeBeams.Add(new(beam,edge,false,true,viewer.SteamID));
   }
   routeLettering.Add(group);
  }
 }
 private static void SetRouteLetterBeam(CBeam beam,RouteLadderMarker.Line line){beam.Teleport(new Vector(line.X1,line.Y1,line.Z1),new QAngle(0,0,0),null);beam.EndPos.X=line.X2;beam.EndPos.Y=line.Y2;beam.EndPos.Z=line.Z2;Utilities.SetStateChanged(beam,"CBeam","m_vecEndPos");}
 private void UpdateRouteLettering(CCSPlayerController[] viewers){
  // Runs with the existing one-second marker refresh; no traces or per-tick geometry.
  foreach(var group in routeLettering){
   var viewer=viewers.FirstOrDefault(v=>v.SteamID==group.Viewer);if(viewer==null)continue;float yaw=RouteLetterYaw(viewer,group.Point);
   if(Math.Abs((yaw-group.Yaw+540)%360-180)<5)continue;group.Yaw=yaw;var p=group.Point;var lines=RouteBeamText.Lines(RouteWait.Label(p.Movement),p.X,p.Y,p.Z,yaw);
   for(int i=0;i<Math.Min(lines.Length,group.Beams.Count);i++)if(group.Beams[i].IsValid)SetRouteLetterBeam(group.Beams[i],lines[i]);
  }
 }
}
