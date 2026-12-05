using System.Runtime.InteropServices;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Memory;
using CounterStrikeSharp.API.Modules.Memory.DynamicFunctions;
namespace Nvm.ZRTools;
// CSS excludes addon modules from its signature scanner. Resolve an audited ELF
// address, then use its public function-wrapper API with a one-entry pointer table.
internal sealed class PinnedFunction {
 public nint Handle {get;}
 private readonly HashSet<(Func<DynamicHook,HookResult>,HookMode)> attached=new();
 public PinnedFunction(nint address,DataType[] types,DataType returnType=DataType.DATA_TYPE_VOID) {
  var table=Marshal.AllocHGlobal(nint.Size);
  try {Marshal.WriteIntPtr(table,address);Handle=NativeAPI.CreateVirtualFunctionFromVTable(table,0,types.Length,(int)returnType,types.Select(t=>(object)(int)t).ToArray());}
  finally {Marshal.FreeHGlobal(table);}
  if(Handle==0)throw new InvalidOperationException("Could not construct native function wrapper.");
 }
 public void Hook(Func<DynamicHook,HookResult> callback,HookMode mode){NativeAPI.HookFunction(Handle,callback,mode==HookMode.Post);attached.Add((callback,mode));}
 public void Unhook(Func<DynamicHook,HookResult> callback,HookMode mode){if(attached.Remove((callback,mode)))NativeAPI.UnhookFunction(Handle,callback,mode==HookMode.Post);}
 public void Invoke(params object[] args)=>NativeAPI.ExecuteVirtualFunction<object>(Handle,false,args);
}
