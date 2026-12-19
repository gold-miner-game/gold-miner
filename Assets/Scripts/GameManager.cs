using UnityEngine;
using UnityEngine.SceneManagement;

// Owner: A (Captain). Every other script depends on this.
public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("Round")]
    public float roundTime = 90f;
    public int startingLives = 0;         // the hit that takes the last Life ends the round
    public float invincibleTime = 1.5f;   // after losing a Life
    [Tooltip("Survival mode: no clock and no running out of treasure; only the last Life ends the round")]
    public bool endless = false;
    [Tooltip("Survival levels: still alive when the clock runs out is a win (whatever the money), and eating all the treasure doesn't end the round")]
    public bool timeUpWins = false;

    public int PlayerMoney { get; private set; }
    public float TimeSurvived { get; private set; }   // endless rounds: seconds since the start
    public int MinerMoney { get; private set; }
    public int LevelGoldTotal { get; private set; }
    public int MoneyTarget => Mathf.CeilToInt(LevelGoldTotal * 0.5f);
    public bool UsesMoneyTarget => !endless && !timeUpWins && MoneyTarget > 0;
    public bool MoneyTargetReached => UsesMoneyTarget && PlayerMoney >= MoneyTarget;
    public int Lives { get; private set; }
    // Health is capped: a round starts full (Lives == MaxLives) and healing never goes past it.
    // The store's Life good raises the cap by 1 (AddMaxLife / the loaders' starting total).
    public int MaxLives { get; private set; }
    // Bonus lives from Brace this round (orange on the HUD / over-head bar).
    public int BonusLives { get; private set; }
    // Set on settle when this round beats the level's best (player − miner) margin.
    public string NewRecordLine { get; private set; }
    public float TimeLeft { get; private set; }
    public float TimeElapsed => endless ? TimeSurvived : roundTime - TimeLeft;
    public bool IsPlaying { get; private set; }
    public bool PlayerWon { get; private set; }
    public bool PlayerDied { get; private set; }
    public string EndReason { get; private set; }
    public bool IsInvincible => Time.time < invincibleUntil;
    // No hit lands until this time, without the lost-life blink: the Bandit's haul (Hook.Protect callers)
    public bool IsProtected => Time.time < protectedUntil;
    float protectedUntil;
    public void Protect(float until) { protectedUntil = Mathf.Max(protectedUntil, until); }

    // Maze world map: no countdown, and eating all gold must not end the round (gate does).
    public bool UseRoundTimer = true;
    public bool EndWhenTreasureGone = true;

    public void ConfigureTimer(float seconds, bool countdown)
    {
        roundTime = seconds;
        TimeLeft = seconds;
        UseRoundTimer = countdown;
    }

    private float invincibleUntil;
    private bool hadTreasure;
    bool earningsBanked;

    // Both the level and the map transition may settle a round. Only wins pay, once.
    public int BankLevelEarnings()
    {
        if (IsPlaying || earningsBanked) return 0;
        earningsBanked = true;
        if (!PlayerWon) return 0;
        int earned = Mathf.Max(0, PlayerMoney);
        if (earned > 0) CrossLevelStatus.Ensure().addWallet(earned);
        return earned;
    }

    void Awake()
    {
        Instance = this;
        TimeLeft = roundTime;
        Lives = startingLives;
        MaxLives = startingLives;
        BonusLives = 0;
        NewRecordLine = "";
        IsPlaying = true;
        PlayAnalytics.BeginLevel();
    }

    public void SetBonusLives(int bonus)
    {
        BonusLives = Mathf.Max(0, bonus);
    }

    // The world map keeps its own HP between visits (MapHub): set it straight
    public void SetLives(int lives)
    {
        Lives = Mathf.Max(1, lives);
        if (Lives > MaxLives) MaxLives = Lives;
    }

    // LevelLoader sets startingLives after Awake; call this so Lives matches the braced total.
    public void SyncLivesFromStart()
    {
        MaxLives = startingLives;
        Lives = startingLives;
    }

    public void SetNewRecordLine(string line)
    {
        NewRecordLine = line ?? "";
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        // An empty Dev scene should not end the round on the first frame
        hadTreasure = Treasure.Active.Count > 0;
        // Freeze the full level value before play, including treasure travelling on a hook.
        // Collecting or losing treasure must never move the halfway goal.
        LevelGoldTotal = Mathf.Max(0, PlayerMoney) + Mathf.Max(0, MinerMoney);
        foreach (Treasure treasure in Treasure.Active)
            if (treasure != null) LevelGoldTotal += Mathf.Max(0, treasure.value);
        foreach (Treasure treasure in Treasure.OnHooks)
            if (treasure != null) LevelGoldTotal += Mathf.Max(0, treasure.value);
    }

    void Update()
    {
        if (!DeveloperConsole.CapturesInput && Input.GetKeyDown(KeyCode.R)) { Restart(); return; }
        if (!IsPlaying) return;

        if (endless)
        {
            TimeSurvived += Time.deltaTime;
            return;
        }

        if (UseRoundTimer)
        {
            TimeLeft -= Time.deltaTime;
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                if (timeUpWins) WinRound(Loc.T("hud.you_survived"));
                else EndRound(false, Loc.T("hud.time_s_up"));
                return;
            }
        }

        if (EndWhenTreasureGone && !timeUpWins && hadTreasure && Treasure.Active.Count == 0 && Treasure.OnHooks.Count == 0)
            EndRound(false, Loc.T("hud.all_treasure_collected"));
    }

    public void AddPlayerMoney(int amount) { if (IsPlaying) PlayerMoney += amount; }
    public void AddMinerMoney(int amount)  { if (IsPlaying) MinerMoney += amount; }

    // A fresh money race inside the round (the tutorial's race stage starts and retries with this)
    public void ResetMoney() { PlayerMoney = 0; MinerMoney = 0; }

    // Maze hub restore after returning from a battle (bypasses IsPlaying gate).
    public void RestoreHubTotals(int playerMoney, int lives)
    {
        PlayerMoney = Mathf.Max(0, playerMoney);
        if (lives > 0) { Lives = lives; if (Lives > MaxLives) MaxLives = Lives; }
    }

    // A heal (a Life pickup): +1, never past MaxLives. False when already full, so the pickup stays.
    public bool AddLife()
    {
        if (!IsPlaying || Lives >= MaxLives) return false;
        Lives++;
        if (!LevelLoader.Tutorial && CrossLevelStatus.Active != null) CrossLevelStatus.Active.setLives(Lives);
        return true;
    }

    // The store's Life good bought mid-round: +1 max health, and that new point comes filled.
    public void AddMaxLife()
    {
        if (!IsPlaying) return;
        MaxLives++;
        Lives++;
        if (!LevelLoader.Tutorial && CrossLevelStatus.Active != null) CrossLevelStatus.Active.setLives(Lives);
    }

    // Called by Hook when it touches the pig
    // A hit worth `damage` Lives at once (a missile's blast). `reason` is the end card's line if it
    // takes the last Life. Shields, invincibility and the world map's HP work as for any hit
    public void PlayerHit(int damage, string reason)
    {
        if (damage <= 1 || MapHub.Active != null) { hitReason = reason; PlayerHit(); hitReason = null; return; }
        if (!IsPlaying || IsInvincible || IsProtected) return;
        hitReason = reason;
        for (int i = 0; i < damage && IsPlaying; i++) { invincibleUntil = 0f; PlayerHit(); }
        hitReason = null;
    }
    string hitReason;

    public void PlayerHit()
    {
        if (!IsPlaying || IsInvincible || IsProtected) return;

        // A shield absorbs the hit for its full 5 seconds. The hook still stops.
        if (!LevelLoader.Tutorial && CrossLevelStatus.Active != null && CrossLevelStatus.Active.isShielded())
        {
            PlayAnalytics.ShieldSoaked();
            Sfx.Play("shield_soak");   // sound
            return;
        }

        // The world map (the evil cat's eye miners): a hook costs 1 HP. The last one doesn't end the
        // run: the player revives at the Pick Character portal with full HP (MapHub)
        if (MapHub.Active != null)
        {
            TutorialEvents.Fire("player_hit");
            invincibleUntil = Time.time + invincibleTime;
            if (Lives > 1)
            {
                Lives--;
                if (BonusLives > 0) BonusLives--;
                TutorialEvents.Fire("life_lost");
                MapHub.Active.SaveHp(this);
            }
            else MapHub.Active.Revive(this);
            return;
        }

        PlayAnalytics.Death();
        TutorialEvents.Fire("player_hit");
        if (Lives > 1)
        {
            Lives--;
            // Brace bonus pips are lost first (orange count drops with the hit).
            if (BonusLives > 0)
            {
                BonusLives--;
                PlayAnalytics.BraceSpent();
            }
            invincibleUntil = Time.time + invincibleTime;
            TutorialEvents.Fire("life_lost");   // still alive (the last Life ends the round instead)
        }
        else
        {
            Lives = 0;
            EndRound(true, hitReason ?? Loc.T("hud.killed_by_the_hook"));
        }

        if (!LevelLoader.Tutorial && CrossLevelStatus.Active != null) CrossLevelStatus.Active.setLives(Lives);
    }

    void EndRound(bool killed, string reason)
    {
        if (killed && MapHub.Active != null) MapRockDamage.ResetDamage();
        IsPlaying = false;
        PlayerDied = killed;
        EndReason = reason;
        PlayerWon = !killed && MoneyTargetReached;
        RoundMarginLog.Record(this);
        AnnounceEnd();
    }

    // Killed outright, whatever the Lives left (the squeeze's presses closing on the player)
    public void Crush(string reason)
    {
        if (!IsPlaying) return;
        Lives = 0;
        EndRound(true, reason);
    }

    // Win now, whatever the money: for levels with another goal (the block tutorial)
    public void WinRound(string reason)
    {
        if (!IsPlaying) return;
        IsPlaying = false;
        EndReason = reason;
        PlayerWon = true;
        RoundMarginLog.Record(this);
        AnnounceEnd();
    }

    // For tutorial steps and stories that start when the round ends (TutorialEvents)
    void AnnounceEnd()
    {
        if (PlayerWon)
        {
            LevelLoader loader = FindFirstObjectByType<LevelLoader>();
            if (loader != null) SkillUnlockSummary.UnlockForWin(loader.LevelName());
        }
        StoreView.ShuffleStock();
        TutorialEvents.Fire(PlayerWon ? "round_won" : "round_lost");
        TutorialEvents.Fire("round_end");
    }

    public void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
