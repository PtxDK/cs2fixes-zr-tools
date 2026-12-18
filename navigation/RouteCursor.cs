using System;
using System.Collections.Generic;
using System.Linq;
namespace BotNav;
internal readonly record struct RoutePoint(float X,float Y,float Z);
internal readonly record struct RouteArrival(int Point,bool Backward,bool Completed);
internal sealed class RouteCursor {
 private readonly RoutePoint[] points;
 private readonly HashSet<int> contacts=new(),attempted=new();
 private bool seeded;
 public int Stage {get;private set;}
 public int HighWatermark {get;private set;}
 public int RecoveryAnchor {get;private set;}=-1;
 public bool Finished=>Stage>=points.Length;
 public int TargetIndex=>RecoveryAnchor>=0?RecoveryAnchor:Math.Min(Stage,points.Length-1);
 public RouteCursor(RoutePoint[] points,int start){if(points.Length<2||start<0||start>=points.Length)throw new ArgumentException("Invalid route/start");this.points=points;Stage=start;HighWatermark=start-1;}
 private double XY(int i,float x,float y)=>Math.Sqrt(Math.Pow(points[i].X-x,2)+Math.Pow(points[i].Y-y,2));
 private bool Near(int i,float x,float y,float z,float radius,float height)=>XY(i,x,y)<=radius&&Math.Abs(points[i].Z-z)<=height;
 private RouteArrival Accept(int reached,bool backward){Stage=reached+1;HighWatermark=Math.Max(HighWatermark,reached);RecoveryAnchor=-1;attempted.Clear();return new(reached,backward,Finished);}
 public RouteArrival? Observe(float x,float y,float z,float radius,float height,float rejoin){
  int entered=-1;
  for(int n=0;n<points.Length;n++){
   if(contacts.Contains(n)){if(!Near(n,x,y,z,rejoin*1.5f,height*1.5f))contacts.Remove(n);}
   else if(Near(n,x,y,z,rejoin,height)){contacts.Add(n);if(seeded&&n<Stage-1)entered=n;}
  }
  seeded=true;
  int forward=-1;
  for(int n=Stage;n<points.Length;n++)if(Near(n,x,y,z,radius,height))forward=n;
  if(forward>=0)return Accept(forward,false);
  if(RecoveryAnchor>=0&&Near(RecoveryAnchor,x,y,z,rejoin,height))return Accept(RecoveryAnchor,true);
  if(entered>=0)return Accept(entered,true);
  return null;
 }
 public bool TryBacktrack(float x,float y,float z,int lookback,float rejoin,float height,out int anchor){
  int upper=Math.Min(Math.Min(HighWatermark,Stage-1),points.Length-2),lower=Math.Max(0,upper-lookback+1);
  anchor=-1;double best=double.MaxValue;
  for(int n=upper;n>=lower;n--){
   if(attempted.Contains(n)||Near(n,x,y,z,rejoin,height))continue;
   double d=XY(n,x,y)*XY(n,x,y)+4*Math.Pow(points[n].Z-z,2);
   if(d<best){best=d;anchor=n;}
  }
  if(anchor<0){RecoveryAnchor=-1;return false;}
  attempted.Add(anchor);RecoveryAnchor=anchor;return true;
 }
 public void ResetAttempts()=>attempted.Clear();
}
