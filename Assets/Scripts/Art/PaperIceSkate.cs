using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Art: Elsa is quicker on ice (PenguinController.OnIce: touching or passing through anything frozen), and
// this shows why: while she moves on ice, little frost flakes (Fx/Flake, the frost's own flakes) kick up
// behind her feet on the shared stop-motion beat, drift back and fade. Read-only: no gameplay value is
// read but OnIce, nothing is changed.
public class PaperIceSkate : MonoBehaviour
{
    static PaperIceSkate instance;
    Sprite flake;
    PenguinController elsa;
    Vector3 last;
    int lastFrame = -1;
    float nextScan;

    class Bit { public SpriteRenderer sr; public float born; public Vector3 drift; }
    readonly List<Bit> bits = new List<Bit>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Paper Ice Skate");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PaperIceSkate>();
        SceneManager.sceneLoaded += (s, m) => { if (instance != null) { instance.elsa = null; instance.bits.Clear(); instance.nextScan = 0f; } };
    }

    void Start()
    {
        flake = ArtLibrary.Get("Fx/Flake");
        if (flake == null) enabled = false;
    }

    void LateUpdate()
    {
        if (elsa == null && Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.5f;
            elsa = FindFirstObjectByType<PenguinController>();
            if (elsa != null) last = elsa.transform.position;
        }
        if (elsa != null && StopMotion.Frame != lastFrame)
        {
            lastFrame = StopMotion.Frame;
            Vector3 now = elsa.transform.position;
            Vector3 step = now - last;
            last = now;
            if (elsa.OnIce && step.sqrMagnitude > 0.0004f) Kick(now, step);
        }
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i];
            float k = (Time.time - b.born) / 0.45f;
            if (b.sr == null || k >= 1f) { if (b.sr != null) Destroy(b.sr.gameObject); bits.RemoveAt(i); continue; }
            b.sr.transform.position += b.drift * Time.deltaTime;
            b.sr.color = new Color(0.85f, 0.95f, 1f, 0.9f * (1f - k));
        }
    }

    // Two or three flakes behind her feet, flung back from the way she is going
    void Kick(Vector3 at, Vector3 step)
    {
        Vector3 back = -step.normalized;
        SpriteRenderer body = elsa.GetComponentInChildren<SpriteRenderer>();
        float feet = body != null ? body.bounds.extents.y * 0.8f : 0.4f;
        int order = body != null ? body.sortingOrder - 1 : 0;
        int n = 2 + (lastFrame & 1);
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Ice Flake");
            go.transform.position = at + Vector3.down * feet + back * 0.15f + (Vector3)(Random.insideUnitCircle * 0.12f);
            go.transform.localScale = Vector3.one * Random.Range(0.4f, 0.7f);   // Fx/Flake is 0.25 units: flecks of 0.1-0.18
            go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = flake;
            sr.sortingOrder = order;
            bits.Add(new Bit { sr = sr, born = Time.time, drift = (back + (Vector3)(Random.insideUnitCircle * 0.5f)) * 0.6f });
        }
    }
}
