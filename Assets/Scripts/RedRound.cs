using UnityEngine;

// Owner: Butian (attack mode)
// "Red Round": the tutorial's round hook hole (SurvivalHookAI), red, and walking. Slow, with more HP
// than a Red Square by default. It can shoot within Shoot Range when the pack allows targeting;
// throughWalls bypasses the clear-line check. It stands still from telegraph until the hook is home.
// On the hole object (ai.gameObject), so the hook comes out of wherever it has walked to.
[RequireComponent(typeof(SurvivalHookAI))]
public class RedRound : RedEnemy
{
    [Tooltip("It shoots when the player is this close and nothing solid is in between")]
    public float shootRange = 7f;
    [Tooltip("With a clear shot it stops walking this close to the player")]
    public float keepDistance = 4f;
    [Tooltip("Its hook flies through the wall rocks (Hook.passRocks): it shoots over walls, no clear line needed")]
    public bool throughWalls;

    SurvivalHookAI ai;

    protected override void Start()
    {
        base.Start();
        ai = GetComponent<SurvivalHookAI>();
        if (GetComponent<PaperMineCart>() == null) gameObject.AddComponent<PaperMineCart>().kind = PaperMineCart.Kind.Red;   // art only
        ai.range = 0f;
        ai.holdFire = true;
    }

    void FixedUpdate()
    {
        if (ai == null) return;
        if (Pushed()) { ai.holdFire = true; return; }   // knocked back or stunned: no shot
        if (!Ready(out float distance)) { ai.holdFire = true; return; }

        bool canShoot = Hunting && EnemyPack.CanTarget && distance <= shootRange && (throughWalls || ClearLine(body.position));
        ai.holdFire = !canShoot;
        if (!Hunting || ai.Aiming) return;
        if (canShoot && distance <= keepDistance) return;   // close enough: hold the spot
        if (canShoot && AtPackSpot(0.75f)) return;           // on the pack's crossfire spot: hold it
        Chase(moveSpeed * Time.fixedDeltaTime);
    }

    // The hook and its telegraph are the hole's siblings (HookHole.Build), not its children, so they
    // don't walk with it: a resting hook (its claw drawn where it last came home) would stay behind
    // where the last shot was fired from. Keep it in the hole whenever it isn't out on a shot
    void LateUpdate()
    {
        if (ai == null || ai.hook == null || ai.hook.IsBusy) return;
        ai.hook.transform.position = transform.position;
    }
}
