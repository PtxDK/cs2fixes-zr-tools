namespace Nvm.ZRTools;

// Only the synchronous admin conversion owns this scope, never normal gameplay.
public sealed class DebugWinGuard
{
    private int depth;
    public bool IsActive => depth > 0;

    public void Run(Action operation)
    {
        depth++;
        try
        {
            operation();
        }
        finally
        {
            depth--;
        }
    }
}
