namespace Nvm.ZRTools;
internal static class AutoBotPopulation {
 public static bool Enabled(bool routeDefault,bool configuredEnabled,int routePoints,bool? manualOverride)=>manualOverride??(routeDefault?routePoints>0:configuredEnabled);
 public static int DesiredBots(int humans,int totalCap=13) {
  if(totalCap<2)throw new System.ArgumentOutOfRangeException(nameof(totalCap));
  if(humans<=0||humans>=totalCap)return 0;
  return System.Math.Min(System.Math.Max(1,humans-1),totalCap-humans);
 }
}
