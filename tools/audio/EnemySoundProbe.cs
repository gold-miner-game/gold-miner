// Copy into Assets of an isolated project with productName EnemySoundCheck and analytics disabled.
// Run Unity -batchmode -projectPath <copy> -executeMethod EnemySoundProbe.Run -enemySoundProbe.
// Plays the actual survival scene and enemy AI; never calls Sfx.Play itself.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public class EnemySoundProbe : MonoBehaviour
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly string[] Cues = { "launcher_fire", "missile_whistle", "missile_boom", "builder_cast", "wall_rise", "wall_crumble" };
    readonly Dictionary<string, List<float>> heard = new Dictionary<string, List<float>>();
    readonly List<string> failures = new List<string>();
    readonly List<string> report = new List<string>();
    readonly List<float> samples = new List<float>();
    readonly Queue<string> shots = new Queue<string>();
    Launcher launcher;
    Builder builder;
    float launched, cast, risen, lastRealTime;
    bool recording, complete;
    string output;

    public static void Run()
    {
        if (PlayerSettings.productName != "EnemySoundCheck" ||
            !File.ReadAllText("Assets/Scripts/PlayAnalytics.cs").Contains("const string FormUrl = \"\";"))
            throw new InvalidOperationException("Use an isolated EnemySoundCheck project with analytics disabled.");
        EditorSceneManager.OpenScene("Assets/Scenes/Levels/level_survival.unity");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!Environment.GetCommandLineArgs().Contains("-enemySoundProbe")) return;
        new GameObject("Enemy sound gameplay check").AddComponent<EnemySoundProbe>();
    }

    IEnumerator Start()
    {
        output = Path.GetFullPath("../results");
        Directory.CreateDirectory(output);
        lastRealTime = Time.realtimeSinceStartup;
        yield return new WaitForSeconds(2f);
        Check(SoundDirector.Instance != null, "SoundDirector created in the real scene");
        Check(GameManager.Instance != null && GameManager.Instance.IsPlaying, "survival round running");
        if (failures.Count != 0) { Finish(); yield break; }

        // Leave an open patch in the real map and remove other enemies to isolate the two cues.
        PlayerCharacter player = FindFirstObjectByType<PlayerCharacter>();
        Check(player != null, "real player spawned");
        if (player == null) { Finish(); yield break; }
        GameManager.Instance.SetLives(100);
        foreach (RedEnemy enemy in FindObjectsByType<RedEnemy>(FindObjectsSortMode.None)) Destroy(enemy.gameObject);
        foreach (Rock rock in FindObjectsByType<Rock>(FindObjectsSortMode.None))
            if (((Vector2)rock.transform.position).magnitude < 8f) Destroy(rock.gameObject);
        foreach (Treasure treasure in FindObjectsByType<Treasure>(FindObjectsSortMode.None))
            if (((Vector2)treasure.transform.position).magnitude < 8f) Destroy(treasure.gameObject);
        player.transform.position = Vector3.zero;
        player.GetComponent<Rigidbody2D>().position = Vector2.zero;
        yield return null;
        Physics2D.SyncTransforms();
        EnemyPathfinder.WallsChanged();

        foreach (string cue in Cues)
        {
            heard[cue] = new List<float>();
            AudioClip[] clips = Resources.LoadAll<AudioClip>("Audio/Sfx/" + cue);
            // A cue may rotate several takes (cue.wav, cue_2.wav ...); every take must pass
            Check(clips.Length >= 1, cue + " has at least one take");
            foreach (AudioClip clip in clips)
            {
                string take = cue + " take " + clip.name;
                Check(clip.channels == 1, take + " imported as mono");
                Log(take + " clip duration=" + clip.length.ToString("F4"));
                float[] pcm = new float[clip.samples];
                Check(clip.GetData(pcm, 0), take + " PCM can be read");
                float peak = pcm.Max(v => Mathf.Abs(v));
                Check(peak > 0.2f && peak < 0.95f, take + " has a useful peak without clipping");
                int onset = Array.FindIndex(pcm, v => Mathf.Abs(v) >= peak * 0.02f);
                Check(onset >= 0 && onset / (float)clip.frequency < 0.05f, take + " audible onset is within 50ms");
                if (cue == "missile_whistle")
                    Check(Mathf.Abs(clip.length - 1.2f) < 0.02f, take + " lasts the 1.2 s survival flight");
            }
        }
        if (failures.Count != 0) { Finish(); yield break; }
        SoundDirector.Muted = false;
        SoundDirector.SetVolume(SoundDirector.Volume.Master, 1f);
        SoundDirector.SetVolume(SoundDirector.Volume.Sfx, 1f);
        SoundDirector.SetVolume(SoundDirector.Volume.Music, 0.35f);
        SoundDirector.Played += OnCue;
        Time.captureFramerate = 30;
        recording = AudioRenderer.Start();
        Check(recording, "game audio capture started");

        LevelLoader loader = FindFirstObjectByType<LevelLoader>();
        typeof(LevelLoader).GetMethod("AddLauncher", Private).Invoke(loader, new object[] { new Vector2(-4.5f, 1.5f) });
        typeof(LevelLoader).GetMethod("AddBuilder", Private).Invoke(loader, new object[] { new Vector2(4.5f, 1.5f) });
        launcher = FindFirstObjectByType<Launcher>();
        builder = FindFirstObjectByType<Builder>();
        Check(launcher != null && builder != null, "both enemies spawned through the level loader");
        if (launcher == null || builder == null) { Finish(); yield break; }
        // Keep the normal first attack, cast, flight and wall lifetime; prevent a second attack masking them.
        launcher.cooldown = builder.buildEvery = 100f;
        // Keep the stationary test player within the Builder's sensing range until its first cast.
        builder.moveSpeed = 0f;
        yield return new WaitForSeconds(15f);

        foreach (string cue in Cues) Check(heard[cue].Count == 1, cue + " triggered exactly once (actual " + heard[cue].Count + ")");
        Check(FindObjectsByType<BuiltWall>(FindObjectsSortMode.None).Length == 0, "wall removed after natural expiry");

        // A destroyed built wall must also use its own crumble.
        GameObject wall = Instantiate(builder.rockPrefab, new Vector3(2f, 2f), Quaternion.identity);
        wall.AddComponent<BuiltWall>();
        int crumbleBefore = heard["wall_crumble"].Count;
        Check(wall.GetComponent<Rock>().SmashImmediately(), "built wall smashed by real rock damage path");
        Check(heard["wall_crumble"].Count == crumbleBefore + 1, "smashing a built wall plays crumble");
        yield return new WaitForSeconds(1.5f);
        Check(samples.Count > 0 && samples.Any(v => Mathf.Abs(v) > 0.01f), "captured game mix contains audible audio");
        Finish();
    }

    void OnCue(string cue)
    {
        if (!heard.ContainsKey(cue)) return;
        float now = Time.time;
        heard[cue].Add(now);
        AudioSource source = SoundDirector.Instance.GetComponents<AudioSource>()
            .FirstOrDefault(s => s.isPlaying && s.clip != null && s.clip.name.StartsWith(cue));   // any take: cue.wav, cue_2.wav ...
        Check(source != null, cue + " has an active matching AudioSource");
        if (source != null)
        {
            Check(source.volume > 0f, cue + " is audible at current mix settings");
            Log(cue + " at=" + now.ToString("F3") + " duration=" + (source.clip.length / source.pitch).ToString("F3") + " gain=" + source.volume.ToString("F2"));
        }
        if (cue == "launcher_fire")
        {
            launched = now;
            Check(FindObjectsByType<Missile>(FindObjectsSortMode.None).Length == 1, "firing sound coincides with spawned missile");
        }
        if (cue == "missile_whistle" && source != null)
            Check(Mathf.Abs(source.clip.length / source.pitch - launcher.flightTime) < 0.06f, "whistle duration matches actual flight");
        if (cue == "missile_boom")
            Check(Mathf.Abs(now - launched - launcher.flightTime) < 0.08f, "explosion sound matches missile landing");
        if (cue == "builder_cast")
        {
            cast = now;
            Check((bool)typeof(Builder).GetField("building", Private).GetValue(builder), "casting sound begins with real wind-up");
        }
        if (cue == "wall_rise")
        {
            risen = now;
            Check(Mathf.Abs(risen - cast - builder.windup) < 0.08f, "rise sound matches cast completion");
            Check(FindObjectsByType<BuiltWall>(FindObjectsSortMode.None).Length > 0, "rise sound coincides with real wall creation");
        }
        if (cue == "wall_crumble" && heard[cue].Count == 1)
            Check(Mathf.Abs(now - risen - builder.wallLife) < 0.1f, "crumble sound matches wall lifetime");
        shots.Enqueue(cue);
    }

    void LateUpdate()
    {
        if (complete) return;
        if (recording)
        {
            int count = AudioRenderer.GetSampleCountForCaptureFrame();
            if (count > 0)
                using (var buffer = new NativeArray<float>(count * 2, Allocator.Temp))
                {
                    Check(AudioRenderer.Render(buffer), "audio frame rendered", false);
                    samples.AddRange(buffer.ToArray());
                }
        }
        if (shots.Count > 0 && Camera.main != null)
        {
            string cue = shots.Dequeue();
            Camera camera = Camera.main;
            RenderTexture previous = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            var rt = new RenderTexture(1280, 720, 24);
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(output, cue + "-" + heard[cue].Count + ".png"), texture.EncodeToPNG());
            camera.targetTexture = previous;
            RenderTexture.active = previousActive;
            Destroy(texture); rt.Release(); Destroy(rt);
        }
        if (Time.realtimeSinceStartup - lastRealTime > 240f) { Check(false, "gameplay probe timed out"); Finish(); }
    }

    void Check(bool ok, string message, bool successLog = true)
    {
        if (!ok) failures.Add(message);
        if (!ok || successLog) Log((ok ? "PASS " : "FAIL ") + message);
    }
    void Log(string message) { report.Add(message); Debug.Log("ENEMY_SOUND " + message); }

    void Finish()
    {
        if (complete) return;
        complete = true;
        SoundDirector.Played -= OnCue;
        if (recording) AudioRenderer.Stop();
        Time.captureFramerate = 0;
        using (var writer = new BinaryWriter(File.Create(Path.Combine(output, "gameplay.wav"))))
        {
            int bytes = samples.Count * 2, rate = AudioSettings.outputSampleRate;
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + bytes);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
            writer.Write((short)1); writer.Write((short)2); writer.Write(rate); writer.Write(rate * 4);
            writer.Write((short)4); writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(bytes);
            foreach (float sample in samples) writer.Write((short)(Mathf.Clamp(sample, -1f, 1f) * 32767));
        }
        Log(failures.Count == 0 ? "ENEMY_SOUND_PASS" : "ENEMY_SOUND_FAIL: " + failures.Count);
        File.WriteAllLines(Path.Combine(output, "report.txt"), report);
        EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
    }
}
#endif
