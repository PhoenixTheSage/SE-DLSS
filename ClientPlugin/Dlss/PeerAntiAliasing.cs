using System;
using System.Reflection;

namespace ClientPlugin.Dlss;

/// <summary>
/// Discovers FRS <c>AntiAliasingHandshake</c> by type name.
/// </summary>
internal static class PeerAntiAliasing
{
    public const string TypeName = "ClientPlugin.Frs.AntiAliasingHandshake";
    public const long FallbackGraphicsKey = 101;

    static Type _type;
    static MethodInfo _canOffer;
    static MethodInfo _getChoice;
    static MethodInfo _applyChoice;
    static long? _graphicsKey;
    static readonly object Gate = new();
    static int _scanGeneration = -1;

    public static bool Present
    {
        get
        {
            Ensure();
            return _type != null;
        }
    }

    public static bool CanOffer
    {
        get
        {
            Ensure();
            if (_canOffer == null)
                return false;
            try
            {
                return (bool)_canOffer.Invoke(null, null);
            }
            catch (Exception e)
            {
                DebugLog.FailureOnce("peer CanOffer", e);
                return false;
            }
        }
    }

    public static long GraphicsComboKey
    {
        get
        {
            Ensure();
            return _graphicsKey ?? FallbackGraphicsKey;
        }
    }

    public static string GetChoice()
    {
        Ensure();
        if (_getChoice == null)
            return null;
        try
        {
            return _getChoice.Invoke(null, null) as string;
        }
        catch (Exception e)
        {
            DebugLog.FailureOnce("peer GetChoice", e);
            return null;
        }
    }

    public static void ApplyChoice(string choice)
    {
        Ensure();
        if (_applyChoice == null || string.IsNullOrEmpty(choice))
            return;
        try
        {
            _applyChoice.Invoke(null, new object[] { choice });
        }
        catch (Exception e)
        {
            DebugLog.FailureOnce("peer ApplyChoice", e);
            DebugLog.Write("peer ApplyChoice: " + e.GetType().Name + ": " + e.Message);
        }
    }

    static void Ensure()
    {
        lock (Gate)
        {
            if (_type != null)
                return;
            var generation = AssemblyDiscovery.Generation;
            if (_scanGeneration == generation)
                return;

            Type found = null;
            try
            {
                foreach (var assembly in AssemblyDiscovery.Snapshot())
                {
                    if (assembly == null)
                        continue;
                    Type type;
                    try
                    {
                        type = assembly.GetType(TypeName, throwOnError: false, ignoreCase: false);
                    }
                    catch (Exception e)
                    {
                        DebugLog.FailureOnce("peer type discovery", e);
                        continue;
                    }

                    if (type == null)
                        continue;
                    found = type;
                    break;
                }
            }
            catch (Exception e)
            {
                DebugLog.FailureOnce("peer assembly discovery", e);
                return;
            }
            _scanGeneration = generation;

            if (found == null)
                return;

            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
            _canOffer = found.GetMethod("CanOffer", flags, null, Type.EmptyTypes, null);
            _getChoice = found.GetMethod("GetChoice", flags, null, Type.EmptyTypes, null);
            _applyChoice = found.GetMethod("ApplyChoice", flags, null, new[] { typeof(string) }, null);
            var key = found.GetField("GraphicsComboKey", flags);
            if (key != null && key.FieldType == typeof(long))
                _graphicsKey = (long)key.GetValue(null);
            _type = found;
            DebugLog.Write("handshake peer " + TypeName + " key=" + GraphicsComboKey);
        }
    }

    internal static void Reset()
    {
        lock (Gate)
        {
            _type = null;
            _canOffer = _getChoice = _applyChoice = null;
            _graphicsKey = null;
            _scanGeneration = -1;
        }
    }
}
