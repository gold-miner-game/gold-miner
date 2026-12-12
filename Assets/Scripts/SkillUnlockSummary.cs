using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// The map register grants K skills, regardless of the winner.
// The one-time reward demonstrates the winner's own ability: pig block or cat roll.
// GameManager saves the milestone on victory; the summary captures the pre-round state
// so that saving immediately cannot hide the first reward animation.
public class SkillUnlockSummary : MonoBehaviour
{
    public const string BlockUnlockId = "skill_block";   // saved with the cleared nodes (ProgressStore)
    public const string RollUnlockId = "skill_roll";
    public static bool RollUnlocked => GameUnlocks.IsUnlocked(SkillUnlocked("roll", RollUnlockId));
    public static bool BlockUnlocked => GameUnlocks.IsUnlocked(SkillUnlocked("block", BlockUnlockId));

    static bool SkillUnlocked(string skill, string flag)
    {
        if (ProgressStore.IsCompleted(flag)) return true;
        WorldMap map = Resources.Load<WorldMap>("WorldMap");
        bool hasUnlocks = false;
        if (map != null)
            foreach (MapNode node in map.nodes)
            {
                if (node == null || node.unlocks == null || node.unlocks.Length == 0) continue;
                hasUnlocks = true;
                if (System.Array.IndexOf(node.unlocks, skill) >= 0 && ProgressStore.IsCompleted(node.id)) return true;
            }
        // Without register rewards, retain Level 1 and the old block-to-roll save migration.
        return !hasUnlocks && (ProgressStore.IsCompleted("battle_06")
            || (skill == "roll" && ProgressStore.IsCompleted(BlockUnlockId)));
    }

    public static void UnlockForWin(string levelName)
    {
        WorldMap map = Resources.Load<WorldMap>("WorldMap");
        bool hasUnlocks = false;
        if (map != null)
            foreach (MapNode node in map.nodes)
            {
                if (node == null || node.unlocks == null || node.unlocks.Length == 0) continue;
                hasUnlocks = true;
                if (node.levelAsset == null || node.levelAsset.name != levelName) continue;
                if (System.Array.IndexOf(node.unlocks, "block") >= 0) ProgressStore.MarkCompleted(BlockUnlockId);
                if (System.Array.IndexOf(node.unlocks, "roll") >= 0) ProgressStore.MarkCompleted(RollUnlockId);
            }
        if (hasUnlocks || levelName != "level_01") return;
        ProgressStore.MarkCompleted(BlockUnlockId);
        ProgressStore.MarkCompleted(RollUnlockId);
    }
    public static bool Playing { get; private set; }
    // Optional developer replay; normal play shows the reward once. The pre-round state is
    // captured because GameManager saves the unlock before this summary begins.
    public static bool PlayEveryTime = false;

    public PlayerCharacter player;
    [Tooltip("Seconds the win result shows before the summary starts")]
    public float startDelay = 1.5f;
    public Color blockTint = new Color(0.45f, 0.75f, 1f);
    public Color hookColor = Color.red;
    public Color ropeColor = new Color(0.3f, 0.22f, 0.15f);

    const int Order = 1000;   // over the level and its sprites
    static Sprite pixel;

    bool started;
    bool unlockedBeforeRound;

    bool RollReward => player is CatController;

    // LevelLoader assigns player immediately after AddComponent; capture both before the win.
    bool rollUnlockedBeforeRound;
    void Awake()
    {
        unlockedBeforeRound = BlockUnlocked;
        rollUnlockedBeforeRound = RollUnlocked;
    }
    readonly List<Canvas> hiddenCanvases = new List<Canvas>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Playing = false; }

    public static void ResetUnlock()
    {
        ProgressStore.ClearCompleted(BlockUnlockId);
        ProgressStore.ClearCompleted(RollUnlockId);
    }

    void Update()
    {
        if (started) return;
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.IsPlaying || !gm.PlayerWon) return;
        started = true;
        if ((RollReward ? rollUnlockedBeforeRound : unlockedBeforeRound) && !PlayEveryTime) return;   // already handed over on an earlier win
        Playing = true;
        StartCoroutine(Run());
    }

    void OnDestroy()
    {
        if (started) Playing = false;
        RestoreCanvases();
    }

    IEnumerator Run()
    {
        yield return Wait(startDelay);

        Camera cam = Camera.main;
        Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
        c.z = 0f;
        float h = cam != null && cam.orthographic ? cam.orthographicSize : 5f;
        float w = h * (cam != null ? cam.aspect : 16f / 9f);

        HideCanvases();
        var root = new GameObject("Skill Unlock Summary").transform;
        root.position = c;

        SpriteRenderer dark = Box(root, "Dark", c, new Vector2(w * 2.4f, h * 2.4f), new Color(0f, 0f, 0f, 0f), Order);

        // The pig, big, a little below the middle
        Transform pig = CopyRewardPortrait(root, c + new Vector3(0f, -0.12f * h, 0f), h * 0.42f, out SpriteRenderer pigBody, out Bounds pigBox);
        Vector3 pigRest = pig != null ? pig.localScale : Vector3.one;

        TextMeshPro title = Text(root, RollReward ? Loc.T("skills.jk_rolling_roll_unlocked") : Loc.T("skills.mr_hyde_block_unlocked"), c + new Vector3(0f, 0.62f * h, 0f), h * 1.5f, new Color(1f, 0.85f, 0.3f), w * 1.8f);
        TextMeshPro prompt = Text(root, Loc.T("skills.press_k"), c + new Vector3(0f, -0.66f * h, 0f), h * 0.95f, Color.white, w * 1.8f);
        SetAlpha(prompt, 0f);

        // Fade in
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            float a = t / 0.4f;
            dark.color = new Color(0f, 0f, 0f, 0.88f * a);
            SetAlpha(title, a);
            SetPigAlpha(pig, a);
            yield return null;
        }
        dark.color = new Color(0f, 0f, 0f, 0.88f);
        SetAlpha(title, 1f); SetPigAlpha(pig, 1f);
        yield return Wait(0.4f);

        if (RollReward)
        {
            yield return DemonstrateRoll(pig, prompt, h);
        }
        else
        {
            // The hook shoots in from the top right and stops just short of the pig's head
            Vector2 head = new Vector2(pigBox.center.x, pigBox.max.y - pigBox.size.y * 0.15f);
            Vector2 from = new Vector2(c.x + w * 1.05f, c.y + h * 0.95f);
            Vector2 dir = (head - from).normalized;
            Vector2 stop = head - dir * (pigBox.size.x * 0.55f + 0.35f);
            LineRenderer rope = Line(root, "Rope", ropeColor, 0.06f, Order + 5, 2);
            LineRenderer claw = Line(root, "Claw", hookColor, 0.09f, Order + 6, 3);
            for (float t = 0f; t < 0.55f; t += Time.unscaledDeltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / 0.55f, 3f);   // fast, then easing in
                DrawHook(rope, claw, from, Vector2.Lerp(from, stop, k), dir, 0.35f);
                yield return null;
            }

            // Wait for K, the hook trembling at the pig
            float since = 0f;
            while (DeveloperConsole.CapturesInput || Keyboard.current == null || !Keyboard.current.kKey.wasPressedThisFrame)
            {
                since += Time.unscaledDeltaTime;
                Vector2 shake = new Vector2(Mathf.Sin(since * 47f), Mathf.Cos(since * 39f)) * 0.025f;
                DrawHook(rope, claw, from, stop + shake, dir, 0.35f);
                SetAlpha(prompt, Mathf.Min(1f, since * 3f) * (0.65f + 0.35f * Mathf.Sin(since * 6f)));
                if (prompt != null) prompt.transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(since * 6f));
                yield return null;
            }

            // Blocked: the pig turns blue and bobs, the flash shows on his head, the hook snaps back
            ProgressStore.MarkCompleted(BlockUnlockId);
            TutorialEvents.Fire("block_unlocked");
            Color bodyColor = pigBody != null ? pigBody.color : Color.white;
            if (pigBody != null) pigBody.color = blockTint;
            BlockFlash.Show(head, -dir, pigBox.size.x * 0.9f, Order + 30);
            prompt.text = Loc.T("skills.blocked");
            prompt.transform.localScale = Vector3.one;
            SetAlpha(prompt, 1f);
            Vector2 headAtHit = stop;
            for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
            {
                if (pig != null)
                {
                    float bump = 1f + 0.06f * Mathf.Sin(Mathf.Clamp01(t / 0.25f) * Mathf.PI);
                    pig.localScale = new Vector3(pigRest.x * bump, pigRest.y / bump, pigRest.z);
                }
                float back = Mathf.Clamp01(t / 0.35f);
                // A small knock away from the pig, then reeled out fast
                Vector2 knock = headAtHit - dir * 0.4f * Mathf.Sin(Mathf.Clamp01(t / 0.12f) * Mathf.PI * 0.5f);
                DrawHook(rope, claw, from, Vector2.Lerp(knock, from, back * back), dir, 0.35f * (1f - back * 0.5f));
                yield return null;
            }
            if (pig != null) pig.localScale = pigRest;
            if (pigBody != null) pigBody.color = bodyColor;
            rope.enabled = claw.enabled = false;
            prompt.text = Loc.T("skills.k_block_jk_rolling_also_unlocked_k");
            yield return Wait(1.5f);

        }

        // Fade out, then the level's result comes back and the game moves on
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            float a = 1f - t / 0.4f;
            dark.color = new Color(0f, 0f, 0f, 0.88f * a);
            SetAlpha(title, a); SetAlpha(prompt, a);
            SetPigAlpha(pig, a);
            yield return null;
        }
        Destroy(root.gameObject);
        RestoreCanvases();
        Playing = false;
    }

    IEnumerator DemonstrateRoll(Transform cat, TextMeshPro prompt, float screenHalfHeight)
    {
        float since = 0f;
        while (DeveloperConsole.CapturesInput || Keyboard.current == null || !Keyboard.current.kKey.wasPressedThisFrame)
        {
            since += Time.unscaledDeltaTime;
            SetAlpha(prompt, Mathf.Min(1f, since * 3f) * (0.65f + 0.35f * Mathf.Sin(since * 6f)));
            prompt.transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(since * 6f));
            yield return null;
        }
        TutorialEvents.Fire("roll_unlocked");
        prompt.text = Loc.T("skills.roll_through_danger");
        prompt.transform.localScale = Vector3.one;
        SetAlpha(prompt, 1f);
        if (cat == null) { yield return Wait(1.2f); yield break; }

        Vector3 home = cat.position;
        Quaternion rest = cat.localRotation;
        float distance = screenHalfHeight * .9f;
        var streaks = new List<LineRenderer>();
        for (int i = 0; i < 3; i++)
            streaks.Add(Line(cat.parent, "Roll speed streak", new Color(.45f, .75f, 1f, .8f), .045f, Order + 5, 2));

        // Two full turns and a quick dash, followed by a short reset and return dash.
        for (int pass = 0; pass < 2; pass++)
        {
            float direction = pass == 0 ? 1f : -1f;
            for (float t = 0f; t < .65f; t += Time.unscaledDeltaTime)
            {
                float progress = Mathf.Clamp01(t / .65f);
                float x = Mathf.Lerp(-distance * .5f, distance * .5f, progress) * direction;
                cat.position = home + Vector3.right * x;
                cat.localRotation = rest * Quaternion.Euler(0f, 0f, -720f * progress * direction);
                for (int i = 0; i < streaks.Count; i++)
                {
                    Vector3 tip = cat.position + Vector3.up * ((i - 1) * screenHalfHeight * .07f);
                    streaks[i].SetPosition(0, tip - Vector3.right * direction * screenHalfHeight * .35f);
                    streaks[i].SetPosition(1, tip - Vector3.right * direction * screenHalfHeight * .7f);
                }
                yield return null;
            }
            foreach (LineRenderer streak in streaks) streak.enabled = false;
            cat.localRotation = rest;
            yield return Wait(.25f);
            foreach (LineRenderer streak in streaks) streak.enabled = true;
        }
        foreach (LineRenderer streak in streaks) Destroy(streak.gameObject);
        cat.position = home;
        cat.localRotation = rest;
        prompt.text = Loc.T("skills.k_roll_mr_hyde_also_unlocked_k");
        yield return Wait(1.5f);
    }

    static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    // The HUD (YOU WIN, the score) is drawn over every sprite: hide it while the summary shows
    void HideCanvases()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.enabled || !canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
            canvas.enabled = false;
            hiddenCanvases.Add(canvas);
        }
    }

    void RestoreCanvases()
    {
        foreach (Canvas canvas in hiddenCanvases) if (canvas != null) canvas.enabled = true;
        hiddenCanvases.Clear();
    }

    PlayerCharacter RewardPreviewSource()
    {
        int index = RollReward ? 1 : ChampionSpawner.MrHyde;
        ChampionSpawner spawner = FindFirstObjectByType<ChampionSpawner>();
        if (spawner != null && spawner.champions != null && spawner.champions.Length > index
            && spawner.champions[index] != null)
            return spawner.champions[index].GetComponent<PlayerCharacter>();
        return player;
    }

    static bool ArtworkActive(Transform part, Transform root)
    {
        for (Transform at = part; at != null && at != root.parent; at = at.parent)
            if (!at.gameObject.activeSelf) return false;
        return true;
    }

    // A still copy of the pig's drawing (sprites only, no scripts), `height` world units tall at `at`.
    // `body` is its biggest part, the one that turns blue
    Transform CopyRewardPortrait(Transform parent, Vector3 at, float height, out SpriteRenderer body, out Bounds box)
    {
        body = null;
        box = new Bounds(at, Vector3.one);
        PlayerCharacter source = RewardPreviewSource();
        if (source == null) return null;
        var parts = new List<SpriteRenderer>();
        Bounds src = new Bounds();
        bool any = false;
        foreach (SpriteRenderer r in source.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!r.enabled || r.sprite == null || r.color.a < 0.05f || !ArtworkActive(r.transform, source.transform)) continue;
            if (r.maskInteraction != SpriteMaskInteraction.None) continue;   // the digest tint and such overlays
            parts.Add(r);
            if (!any) { src = r.bounds; any = true; } else src.Encapsulate(r.bounds);
        }
        if (!any) return null;

        float scale = height / Mathf.Max(0.01f, src.size.y);
        var pig = new GameObject(RollReward ? "Cat Roll Preview" : "Pig Block Preview").transform;
        pig.SetParent(parent, false);
        pig.position = at;
        var group = pig.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
        group.sortingOrder = Order + 10;
        float biggest = -1f;
        foreach (SpriteRenderer r in parts)
        {
            var go = new GameObject(r.name);
            go.transform.SetParent(pig, false);
            go.transform.localPosition = (r.transform.position - src.center) * scale;
            go.transform.rotation = r.transform.rotation;
            go.transform.localScale = r.transform.lossyScale * scale;
            SpriteRenderer copy = go.AddComponent<SpriteRenderer>();
            copy.sprite = r.sprite;
            copy.color = r.color;
            copy.flipX = r.flipX;
            copy.flipY = r.flipY;
            copy.sortingOrder = r.sortingOrder;
            float size = r.bounds.size.x * r.bounds.size.y;
            if (size > biggest) { biggest = size; body = copy; }
        }
        box = new Bounds(at, src.size * scale);
        return pig;
    }

    static void SetPigAlpha(Transform pig, float a)
    {
        if (pig == null) return;
        foreach (SpriteRenderer r in pig.GetComponentsInChildren<SpriteRenderer>())
        {
            Color c = r.color; c.a = a; r.color = c;
        }
    }

    static SpriteRenderer Box(Transform parent, string name, Vector3 at, Vector2 size, Color color, int order)
    {
        if (pixel == null)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    static TextMeshPro Text(Transform parent, string words, Vector3 at, float size, Color color, float width)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        TextMeshPro text = go.AddComponent<TextMeshPro>();
        text.text = words;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta = new Vector2(width, size * 0.5f);
        text.sortingOrder = Order + 20;
        SetAlpha(text, 0f);
        return text;
    }

    static void SetAlpha(TextMeshPro text, float a)
    {
        if (text == null) return;
        Color c = text.color; c.a = a; text.color = c;
    }

    static LineRenderer Line(Transform parent, string name, Color color, float width, int order, int points)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.material = new Material(Shader.Find("Sprites/Default"));
        line.startColor = line.endColor = color;
        line.startWidth = line.endWidth = width;
        line.positionCount = points;
        line.useWorldSpace = true;
        line.numCapVertices = 2;
        line.sortingOrder = order;
        // Art: the reward demo's hook matches the real one: twine rope, tin-wire claw (same colours)
        // (in place: each line already has its own material, so no cached copies are left behind)
        if (name == "Rope") ArtLibrary.Twine(line, inPlace: true);
        else if (name == "Claw") ArtLibrary.Wire(line, inPlace: true);
        return line;
    }

    // The rope from `from` to the head, and an open claw (a V) at the head pointing along `dir`
    static void DrawHook(LineRenderer rope, LineRenderer claw, Vector2 from, Vector2 headAt, Vector2 dir, float size)
    {
        rope.SetPosition(0, from);
        rope.SetPosition(1, headAt);
        Vector2 side = new Vector2(-dir.y, dir.x);
        claw.SetPosition(0, headAt + (dir * 0.8f + side * 0.6f) * size);
        claw.SetPosition(1, headAt);
        claw.SetPosition(2, headAt + (dir * 0.8f - side * 0.6f) * size);
    }
}
