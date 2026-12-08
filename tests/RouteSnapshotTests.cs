using Nvm.Routes;
using System.Text.Json;
public static class RouteSnapshotTests {
 public static void Run(Action<bool,string> check){
  string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../examples/routes"));
  foreach(string path in Directory.GetFiles(root,"*.draft.json")){
   using var json=JsonDocument.Parse(File.ReadAllText(path));string map=json.RootElement.GetProperty("map").GetString()!;
   var graph=RouteGraph.Parse(File.ReadAllText(path),map);
   check(graph.Points.Length>0&&json.RootElement.GetProperty("routes").EnumerateArray().All(r=>r.GetProperty("points").GetArrayLength()>0),"published live route validates: "+map+" ("+graph.Points.Length+" points)");
  }
 }
}
