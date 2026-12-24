namespace Nvm.Routes;

public enum RouteCameraMode
{
    Unavailable,
    Live,
    FreeFly,
}

public static class RouteCameraSelection
{
    public static RouteCameraMode Choose(bool controlsLive, bool alive, bool controlsObserver, bool roaming)
    {
        if (controlsObserver)
            return roaming ? RouteCameraMode.FreeFly : RouteCameraMode.Unavailable;
        return controlsLive && alive ? RouteCameraMode.Live : RouteCameraMode.Unavailable;
    }
}
