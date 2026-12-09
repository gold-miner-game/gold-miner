using UnityEngine;

// Owner: Butian (survival mode)
// A Launcher's missile. The moment it is fired, a red square Blast Size across marks where it will
// land, filling in as it comes; the missile flies there in an arc over everything (its shadow runs
// along the ground) in Flight seconds and blows up the whole square:
//   - the player inside loses Damage Lives at once (GameManager.PlayerHit), unless they are rolling
//     (untouchable) or blocking (the block takes it);
//   - every rock inside is blown away, walls too, and the enemies' maps are made again
//     (EnemyPathfinder.WallsChanged): a missile can open a way out, or close a hiding place.
public class Missile : MonoBehaviour
{
    public static string DeathLine => Loc.T("enemies.blown_up_by_a_missile");

    Vector2 from, to;
    float flight, size, born, height;
    int damage;
    SpriteRenderer body, shadow, zone, flash;
    SpriteRenderer[] edges;
    float boomAt = -1f;

    public static void Launch(Vector2 from, Vector2 to, float flight, float size, int damage, Color color)
    {
        var go = new GameObject("Missile");
        go.AddComponent<Missile>().Init(from, to, flight, size, damage, color);
    }

    void Init(Vector2 from, Vector2 to, float flight, float size, int damage, Color color)
    {
        this.from = from; this.to = to; this.flight = Mathf.Max(0.2f, flight); this.size = size; this.damage = damage;
        born = Time.time;
        height = 1.5f + 0.15f * Vector2.Distance(from, to);

        zone = EnemyFx.Shape("Missile Target", EnemyFx.Square, to, Vector2.one * size, new Color(1f, 0.15f, 0.1f, 0.12f), -40, transform);
        edges = EnemyFx.Outline(transform, to, size, 0.08f, new Color(1f, 0.2f, 0.15f, 0.8f), -39);
        shadow = EnemyFx.Shape("Missile Shadow", EnemyFx.Circle, from, Vector2.one * 0.3f, new Color(0f, 0f, 0f, 0.35f), -30, transform);
        body = EnemyFx.Shape("Missile Body", EnemyFx.Circle, from, Vector2.one * 0.35f, color, 30, transform);
        // The prepared whistle is 1.2 seconds: match the warning to this missile's flight.
        Sfx.Play("missile_whistle", to, 1f, 1.2f / this.flight);
    }

    void Update()
    {
        if (boomAt >= 0f) { Fade(); return; }
        float t = Mathf.Clamp01((Time.time - born) / flight);

        // The arc: the shadow along the ground, the missile above it, bigger at the top of its flight
        Vector2 ground = Vector2.Lerp(from, to, t);
        float up = 4f * height * t * (1f - t);
        shadow.transform.position = ground;
        body.transform.position = ground + Vector2.up * up;
        body.transform.localScale = Vector3.one * 0.35f * (1f + 0.12f * up);

        // The target square fills in as it comes, blinking at the end
        bool blink = t > 0.7f && Mathf.FloorToInt(Time.time * 14f) % 2 == 0;
        zone.color = new Color(1f, 0.15f, 0.1f, blink ? 0.6f : Mathf.Lerp(0.12f, 0.45f, t));
        if (t >= 1f) Explode();
    }

    void Explode()
    {
        boomAt = Time.time;
        Sfx.Play("missile_boom", to);   // sound
        bool rocks = false, hit = false;
        foreach (Collider2D col in Physics2D.OverlapBoxAll(to, Vector2.one * size, 0f))
        {
            if (col == null) continue;
            PlayerCharacter player = col.GetComponentInParent<PlayerCharacter>();
            if (player != null && !hit) { hit = true; Hurt(player); continue; }
            Rock rock = col.GetComponentInParent<Rock>();
            if (rock != null && rock.Smash(100f, 1f)) rocks = true;   // instant: a missile leaves nothing standing
        }
        if (rocks) EnemyPathfinder.WallsChanged();

        // The blast: an orange flash over the square, fading
        body.enabled = shadow.enabled = zone.enabled = false;
        foreach (SpriteRenderer e in edges) e.enabled = false;
        flash = EnemyFx.Shape("Missile Blast", EnemyFx.Circle, to, Vector2.one * size * 1.5f, new Color(1f, 0.6f, 0.15f, 0.9f), 25, transform);
    }

    void Hurt(PlayerCharacter player)
    {
        if (player.IsInvulnerable) return;                          // rolling: it passes over
        if (player.IsBlocking) { player.OnHookBlocked(); return; }  // the block takes it
        if (GameManager.Instance != null) GameManager.Instance.PlayerHit(damage, DeathLine);
    }

    void Fade()
    {
        float t = (Time.time - boomAt) / 0.4f;
        if (t >= 1f) { Destroy(gameObject); return; }
        flash.transform.localScale = Vector3.one * size * Mathf.Lerp(1.5f, 2.1f, t);
        flash.color = new Color(1f, Mathf.Lerp(0.6f, 0.3f, t), 0.15f, 0.9f * (1f - t));
    }
}
