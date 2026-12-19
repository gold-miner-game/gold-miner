using UnityEngine;

// The Settings card's General tab values that aren't language (Loc keeps that) and aren't sound:
// V-Sync, screen shake and the stop-motion look, saved in PlayerPrefs and applied at start. Display mode is Unity's own
// Screen.fullScreen (the player keeps it between runs). None of these touch gameplay: V-Sync only paces
// frames, and the shake only moves the camera (GameplayCamera.Shake scales by ShakeScale).
public static class GeneralSettings
{
    const string VSyncKey = "settings.vsync", ShakeKey = "settings.shake", StopKey = "settings.stopmotion";

    public static bool VSync
    {
        get => PlayerPrefs.GetInt(VSyncKey, 1) != 0;
        set { PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0); PlayerPrefs.Save(); Apply(); }
    }

    public static bool Shake
    {
        get => PlayerPrefs.GetInt(ShakeKey, 1) != 0;
        set { PlayerPrefs.SetInt(ShakeKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // The stop-motion look (StopMotion: 8 hand-made poses a second instead of smooth motion). Off by
    // default, as before; the console's "stopmotion on" still works for one run without saving.
    public static bool StopMotionLook
    {
        get => PlayerPrefs.GetInt(StopKey, 0) != 0;
        set { PlayerPrefs.SetInt(StopKey, value ? 1 : 0); PlayerPrefs.Save(); StopMotion.Enabled = value; }
    }

    public static float ShakeScale => Shake ? 1f : 0f;

    // Display mode can be picked only where the game owns its window
    public static bool CanPickDisplay => !Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Start() { Apply(); if (StopMotionLook) StopMotion.Enabled = true; }
    static void Apply() { QualitySettings.vSyncCount = VSync ? 1 : 0; }
}
