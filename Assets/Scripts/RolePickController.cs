using UnityEngine;

// Owner: Penny (map flow) · characters by Yukun / Zhan Li (#12)
// The map's RolePick node opens CampHub, with Select as the fallback when Hub/camp is missing.
// This OnGUI list only shows if RolePick.unity is opened directly.
// Lists the champions from #12's character-select system and, on pick,
// starts a fresh cross-level record for that champion and tells ChampionSpawner which one the Game
// scene should swap in. Completing this node does not gate Level 1; Tutorial opens both.
// Indices match ChampionSpawner: 0 Mr. Hyde, 1 JK. Rolling, 2 Scrat, 3 Rero Rero, 4 Elsa, 5 Hulk.
public class RolePickController : MonoBehaviour
{
    struct Champion { public int index; public string name; public string desc; public string skill; }

    static Champion[] Champions { get { if (ChampionsLocalizedRevision != Loc.Revision) { ChampionsLocalizedRevision = Loc.Revision; ChampionsLocalized = null; } if (ChampionsLocalized == null) ChampionsLocalized = new Champion[] {
        new Champion { index = 0, name = Loc.T("characters.mr_hyde"),    desc = Loc.T("characters.the_pig"),      skill = Loc.T("characters.what_reaches_for_him_comes_back_lighter") },
        new Champion { index = 1, name = Loc.T("characters.jk_rolling"), desc = Loc.T("characters.the_cat"),      skill = Loc.T("characters.she_is_already_through_the_moment_that") },
        new Champion { index = 4, name = Loc.T("characters.elsa"),     desc = Loc.T("characters.the_penguin"),  skill = "" },
        new Champion { index = 5, name = Loc.T("characters.hulk"),       desc = Loc.T("characters.the_rhinoceros"), skill = "" },
        new Champion { index = 2, name = Loc.T("characters.scrat"),       desc = Loc.T("characters.the_squirrel"), skill = Loc.T("characters.nothing_near_his_feet_stays_where_he") },
        new Champion { index = 3, name = Loc.T("characters.rero_rero"),   desc = Loc.T("characters.the_frog"),     skill = Loc.T("characters.some_treasures_only_look_far_away") },
    }; return ChampionsLocalized; } }

    static Champion[] ChampionsLocalized;
    static int ChampionsLocalizedRevision = -1;

    GUIStyle title;
    GUIStyle nameStyle;
    GUIStyle descStyle;
    GUIStyle skillStyle;

    void OnGUI()
    {
        if (DeveloperConsole.CapturesInput) return;
        ScreenFrame.BeginGUI();   // lay out in 1280x720, scaled to the 16:9 frame
        EnsureStyles();
        GUI.Label(new Rect(0, 24, ScreenFrame.GuiWidth, 40), Loc.T("characters.pick_your_character"), title);

        // 2x2 grid, centred under the title.
        const int cols = 3;
        int rows = Mathf.CeilToInt(Champions.Length / (float)cols);
        float cardW = 320f;
        float cardH = 172f;
        float gap = 20f;
        float totalW = cols * cardW + (cols - 1) * gap;
        float totalH = rows * cardH + (rows - 1) * gap;
        float startX = (ScreenFrame.GuiWidth - totalW) * 0.5f;
        float startY = Mathf.Max(78f, (ScreenFrame.GuiHeight - totalH) * 0.5f + 22f);

        string selected = ProgressStore.SelectedCharacter;
        for (int i = 0; i < Champions.Length; i++)
        {
            Champion c = Champions[i];
            int col = i % cols;
            int row = i / cols;
            Rect card = new Rect(startX + col * (cardW + gap), startY + row * (cardH + gap), cardW, cardH);

            GUILayout.BeginArea(card, GUI.skin.box);
            bool unlocked = CharacterUnlocks.IsUnlocked(c.index);
            int price = CharacterUnlocks.Price(c.index);
            GUILayout.Label(unlocked || price > 0 ? c.name : "???", nameStyle);
            GUILayout.Label(unlocked || price > 0 ? c.desc : Loc.T("characters.locked"), descStyle);
            GUILayout.Space(4f);
            GUILayout.Label(unlocked || price > 0 ? c.skill : "", skillStyle);
            GUILayout.FlexibleSpace();
            bool chosen = selected == c.index.ToString();
            Color oldBackground = GUI.backgroundColor;
            Color oldContent = GUI.contentColor;
            GUI.backgroundColor = unlocked ? new Color(.10f, .65f, .25f)
                : price > 0 ? new Color(.93f, .72f, .22f) : Color.black;
            GUI.contentColor = !unlocked && price > 0 ? Color.black : Color.white;
            GUI.enabled = unlocked || price > 0;
            if (GUILayout.Button(!unlocked ? price > 0 ? "$" + price.ToString("N0") : Loc.T("characters.locked") : chosen ? Loc.T("characters.selected_2") : Loc.T("characters.choose"), GUILayout.Height(32f)))
            {
                Sfx.Ui("ui_click");   // sound
                Pick(c.index);
            }
            GUI.enabled = true;
            GUI.backgroundColor = oldBackground;
            GUI.contentColor = oldContent;
            GUILayout.EndArea();
        }
    }

    void Pick(int index)
    {
        if (!CharacterUnlocks.IsUnlocked(index))
        {
            CharacterUnlocks.TryPurchase(index, out _);
            return;
        }
        // Reset the champion's defaults while keeping purchases reserved for the next level.
        ChampionSpawner.Chosen = index;
        CrossLevelStatus.StartFreshKeepingGoods(ChampionSpawner.RecordType(index));
        ProgressStore.SelectedCharacter = index.ToString();
        PlayAnalytics.CharacterPicked(index);
        GameFlow.Instance.CompleteCurrentNode();
    }

    void EnsureStyles()
    {
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            };
            title.normal.textColor = Color.white;
        }
        if (nameStyle == null)
        {
            nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            nameStyle.normal.textColor = Color.white;
        }
        if (descStyle == null)
        {
            descStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            descStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
        }
        if (skillStyle == null)
        {
            skillStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true, fontStyle = FontStyle.Italic };
            skillStyle.normal.textColor = new Color(0.98f, 0.82f, 0.40f);
        }
    }
}
