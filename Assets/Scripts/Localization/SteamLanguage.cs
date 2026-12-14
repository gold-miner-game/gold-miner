using System;
using UnityEngine;
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX) && !DISABLESTEAMWORKS
using Steamworks;
#endif

// Owns Steam only for this integration. No demo App ID, restart, login UI, or required Steam client.
// A Steam launch supplies the real App ID; non-Steam builds keep working with system/manual language.
public static class SteamLanguage
{
    static bool attempted;
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX) && !DISABLESTEAMWORKS
    static bool initialized;
#endif
    static string detected;

    public static string Read()
    {
        if (attempted) return detected;
        attempted = true;
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX) && !DISABLESTEAMWORKS
        // Do not connect the developer's Steam account during editor/batch tests.
        if (Application.isEditor || Application.isBatchMode || !Application.isPlaying) return null;
        try
        {
            if (!SteamAPI.IsSteamRunning() || !SteamAPI.Init()) return null;
            initialized = true;
            Application.quitting += Shutdown;
            var pump = new GameObject("Steam Language Runtime");
            UnityEngine.Object.DontDestroyOnLoad(pump);
            pump.AddComponent<SteamLanguageCallbacks>();
            detected = SteamApps.GetCurrentGameLanguage();
        }
        catch (Exception error) when (error is DllNotFoundException || error is EntryPointNotFoundException
            || error is BadImageFormatException || error is InvalidOperationException)
        {
            Shutdown();
            Debug.LogWarning("Steam language is unavailable; using the system language.");
        }
#endif
        return detected;
    }

    internal static void Pump()
    {
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX) && !DISABLESTEAMWORKS
        if (initialized) SteamAPI.RunCallbacks();
#endif
    }

    static void Shutdown()
    {
        Application.quitting -= Shutdown;
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX) && !DISABLESTEAMWORKS
        if (initialized) SteamAPI.Shutdown();
        initialized = false;
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        Shutdown();
        attempted = false;
        detected = null;
    }
}
