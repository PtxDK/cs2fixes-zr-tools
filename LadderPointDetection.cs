namespace Nvm.ZRTools;
public static class LadderPointDetection {
 public static bool IsLadder(bool hit,bool embedded,bool player,float normalZ,bool ladderSurface)=>hit&&!embedded&&!player&&float.IsFinite(normalZ)&&MathF.Abs(normalZ)<=.5f&&ladderSurface;
}
