using System;
using System.Reflection;
namespace ClientPlugin;
// Optional additive Anomaly API; older hosts retain their existing behavior.
internal static class AnomalyConsumerDemand
{
    static MethodInfo set,release;
    static bool? applied;
    static int retry;
    static readonly string Owner=typeof(AnomalyConsumerDemand).Assembly.GetName().Name+".owned-products";
    static readonly string[] Products={"velocity","linearDepth","hiZ","historyColor","historyDepth","reactiveMask"};
    internal static void Update(bool needsProducts)
    {
        if(set==null)
        {
            int now=Environment.TickCount;
            if(retry!=0 && unchecked(now-retry)<0)return;
            retry=unchecked(now+1000);
            foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if(assembly.GetType("ClientPlugin.Backend.RendererRoute",false)==null)continue;
                var catalog=assembly.GetType("ClientPlugin.Buffers.BufferCatalog",false);
                set=catalog?.GetMethod("SetConsumerDemand",new[]{typeof(string),typeof(string[])});
                release=catalog?.GetMethod("ReleaseConsumerDemand",new[]{typeof(string)});
                if(set!=null)break;
            }
        }
        if(set==null || applied==needsProducts)return;
        try {set.Invoke(null,new object[]{Owner,needsProducts?Products:Array.Empty<string>()});applied=needsProducts;}
        catch(Exception error){System.Diagnostics.Trace.WriteLine("Anomaly demand: "+error.GetBaseException().Message);}
    }
    internal static void Release()
    {
        try {if(applied.HasValue)release?.Invoke(null,new object[]{Owner});}
        catch(Exception error){System.Diagnostics.Trace.WriteLine(error.GetBaseException().Message);}
        applied=null;
    }
}

