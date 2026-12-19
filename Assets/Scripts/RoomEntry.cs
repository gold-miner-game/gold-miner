using UnityEngine.InputSystem;

// Owner: Butian (rooms and doors)
// The one rule for going through a door: stand on it, then press Enter. Touching a door never takes
// the player through by itself. Every door uses this: the world map's portals (HubPortal, so any
// portal added to the WorldMap later gets it with no extra work), the camp's gate (CampHub) and the
// costume room's counter, booth and door (CostumeRoom).
// While a door is in reach its owner shows a hint built by Prompt ("[Enter] Enter Level 3").
public static class RoomEntry
{
    // Enter this frame, when nothing on top of the walking world wants it: the console, a card
    // (music store, costume shop, sound), a story or film, a skill summary, or the pause popup (time stopped)
    public static bool Pressed
    {
        get
        {
            if (DeveloperConsole.CapturesInput || MusicStorePanel.IsOpen || CostumeStorePanel.IsOpen || SoundPanel.IsOpen || EnemyArchive.IsOpen) return false;
            if (TutorialDialogue.Playing || FilmScreen.Playing || SkillUnlockSummary.Playing) return false;
            if (UnityEngine.Time.timeScale <= 0f) return false;
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
        }
    }

    // The hint shown while a door is in reach: "[Enter] Enter <where>" (map.press_enter_to_enter)
    public static string Prompt(string where) => Loc.F("map.press_enter_to_enter", where);
}
