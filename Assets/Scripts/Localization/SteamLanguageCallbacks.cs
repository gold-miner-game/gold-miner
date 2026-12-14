using UnityEngine;

// Kept in its own file so Unity can resolve the runtime-added MonoBehaviour in player builds.
public sealed class SteamLanguageCallbacks : MonoBehaviour
{
    void Update() => SteamLanguage.Pump();
}
