using UnityEngine;

// Owner: Butian (survival mode)
// A Builder's wall rock: it crumbles after `life` seconds and the enemies' maps are made again
public class BuiltWall : MonoBehaviour
{
    public float life = 10f;
    float born;

    void Start() { born = Time.time; }

    void Update()
    {
        if (Time.time - born < life) return;
        enabled = false;
        Rock rock = GetComponent<Rock>();
        if (rock == null || !rock.Smash(100f, 1f))
        {
            Sfx.Play("wall_crumble", transform.position);   // fallback when the rock cannot smash
            Destroy(gameObject);
        }
        EnemyPathfinder.WallsChanged();
    }
}
