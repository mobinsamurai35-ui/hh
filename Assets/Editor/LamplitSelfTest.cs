using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Plays the game by itself: starts it, visits the places that matter, fights, photographs each step into TestPictures
/// beside Assets, and writes report.txt with every error and the frame rate. Works while another window is in front.
/// </summary>
[InitializeOnLoad]
public static class LamplitSelfTest
{
    private const string Flag = "LamplitSelfTest";
    private static readonly string Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestPictures"));
    private static readonly StringBuilder report = new StringBuilder();
    private static readonly Dictionary<string, int> problems = new Dictionary<string, int>();
    private static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
    private static ActionPlayerController player;
    private static Camera view;
    private static Mouse mouse;
    private static Keyboard keys;
    private static double waitUntil;

    static LamplitSelfTest() => EditorApplication.playModeStateChanged += Changed;

    [MenuItem("Lamplit/Play And Photograph")]
    private static void Begin()
    {
        if (EditorApplication.isPlaying) return;

        if (Object.FindAnyObjectByType<CityBuilder>() == null)
        {
            Debug.LogWarning("Run Lamplit > Build Vertical Slice Scene first.");
            return;
        }

        SessionState.SetBool(Flag, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Changed(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Flag, false)) return;

        SessionState.SetBool(Flag, false);
        Directory.CreateDirectory(Folder);
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        report.Clear();
        problems.Clear();
        steps.Clear();
        steps.Push(Tour());
        Application.logMessageReceived += Listen;
        EditorApplication.update += Tick;
    }

    private static void Listen(string text, string trace, LogType type)
    {
        if (type == LogType.Log) return;

        string first = trace.Split('\n').FirstOrDefault(l => l.Contains("Assets/")) ?? "";
        string key = type + ": " + text.Split('\n')[0] + "   " + first;
        problems[key] = problems.TryGetValue(key, out int seen) ? seen + 1 : 1;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || steps.Count == 0)
        {
            Finish();
            return;
        }

        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup < waitUntil) return;

        try
        {
            IEnumerator top = steps.Peek();
            if (!top.MoveNext()) steps.Pop();
            else if (top.Current is IEnumerator inner) steps.Push(inner);
            else if (top.Current is float seconds) waitUntil = EditorApplication.timeSinceStartup + seconds;
        }
        catch (System.Exception error)
        {
            report.AppendLine("TEST STOPPED: " + error);
            steps.Clear();
        }
    }

    private static void Finish()
    {
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Listen;
        foreach (KeyValuePair<string, int> problem in problems.OrderByDescending(p => p.Value))
        {
            report.AppendLine(problem.Value + " x " + problem.Key);
        }

        if (mouse != null) InputSystem.RemoveDevice(mouse);
        if (keys != null) InputSystem.RemoveDevice(keys);
        mouse = null;
        keys = null;
        File.WriteAllText(Path.Combine(Folder, "report.txt"), report + "END\n");
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }

    // ---------------- What it does ----------------

    /// <summary>TestPictures/plan.txt may name the parts wanted: measure hero enemies citizens places hours menus. No file: all of them.</summary>
    private static bool Wants(string part)
    {
        string plan = Path.Combine(Folder, "plan.txt");
        return !File.Exists(plan) || File.ReadAllText(plan).Contains(part);
    }

    private static void MeasureModels()
    {
        foreach (string id in new[] { "human", "latch_raider", "kiln_brute", "needle_warden", "citizen_man", "citizen_woman", "citizen_elder", "citizen_worker" })
        {
            CharacterModel model = CharacterModelLibrary.Find(id);
            if (model == null) continue;

            GameObject body = Object.Instantiate(model.prefab, new Vector3(0f, 500f, 0f), Quaternion.identity);
            foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh baked = new Mesh();
                skin.BakeMesh(baked, true);
                report.AppendLine("model " + id + "/" + skin.name + " mesh " + skin.sharedMesh.bounds.size.ToString("0.00") + " baked " + baked.bounds.size.ToString("0.00") + " from " + baked.bounds.min.ToString("0.00") +
                    " scale " + skin.transform.lossyScale.ToString("0.00") + " turned " + skin.transform.eulerAngles.ToString("0") + " world " + skin.bounds.size.ToString("0.00"));
            }

            Transform head = body.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.EndsWith("Head"));
            if (head != null) report.AppendLine("   head bone at " + (head.position.y - 500f).ToString("0.00"));
            Object.Destroy(body);
        }
    }

    private static IEnumerator Tour()
    {
        yield return 6f;
        for (int i = 0; i < 90 && ShaderUtil.anythingCompiling; i++) yield return 1f;
        yield return 2f;

        player = Object.FindAnyObjectByType<ActionPlayerController>();
        view = Camera.main;
        mouse = InputSystem.AddDevice<Mouse>("TestMouse");
        keys = InputSystem.AddDevice<Keyboard>("TestKeys");
        mouse.MakeCurrent();
        keys.MakeCurrent();
        player.GrantInvulnerability(9999f);
        report.AppendLine("screen " + view.pixelWidth + " x " + view.pixelHeight + ", start " + player.transform.position);
        foreach (Animator body in player.GetComponentsInChildren<Animator>())
        {
            report.AppendLine("moves of " + body.name + ": " + (body.runtimeAnimatorController == null ? "NONE, HE IS FROZEN" : body.runtimeAnimatorController.animationClips.Length + " clips"));
        }

        if (Wants("measure")) MeasureModels();
        yield return Rate("start");
        yield return Shot("01_start");

        Vector3 at = player.transform.position;
        Vector3 ahead = player.VisualRoot.forward;
        if (Wants("hero")) yield return Hero(at, ahead);
        if (Wants("enemies")) yield return Enemies(at, ahead);
        if (Wants("music")) yield return MusicTest(at, ahead);
        if (Wants("voices")) yield return Voices(at, ahead);
        if (Wants("elements")) yield return ElementsTest(at, ahead);
        if (Wants("casting")) yield return Casting(at, ahead);
        if (Wants("feet")) yield return FeetTest(at, ahead);
        if (Wants("styles")) yield return Styles(at, ahead);
        if (Wants("bodies")) yield return Bodies(at, ahead);
        if (Wants("way")) yield return Way();
        if (Wants("citizens")) yield return Citizens(at);
        if (Wants("places")) yield return Places();
        if (Wants("hours")) yield return Hours();
        if (Wants("beings")) yield return Beings();
        if (Wants("menus")) yield return Menus();
    }

    private static IEnumerator Hero(Vector3 at, Vector3 ahead)
    {
        Free(true);
        Look(at + ahead * 1.1f + Vector3.up * 1.66f + Vector3.Cross(Vector3.up, ahead) * 0.35f, at + Vector3.up * 1.62f);
        yield return Shot("02_face");
        Look(at + ahead * 3.4f + Vector3.up * 1.4f + Vector3.Cross(Vector3.up, ahead) * 1.2f, at + Vector3.up * 0.95f);
        yield return Shot("03_body");
        Free(false);

        // Moves, one picture every few frames.
        yield return Strip("walk", 6, _ => Hold(Key.W));
        Hold();
        yield return 0.6f;
        Free(true);
        at = player.transform.position;
        ahead = player.VisualRoot.forward;
        GameObject dummy = EnemyRoster.Spawn(EnemyRoster.Find("latch_raider").Scaled(6f), at + ahead * 2.6f);
        Vector3 middle = at + ahead * 1.2f;
        Look(middle + Vector3.Cross(Vector3.up, ahead) * 4.2f + Vector3.up * 1.5f, middle + Vector3.up * 0.95f);
        yield return 0.3f;
        yield return Strip("attack", 24, frame => Click(frame % 4 < 2));   // Keeps asking, so the whole string plays.
        Click(false);
        Object.Destroy(dummy);
        Free(false);
        yield return 1.5f;
    }

    private static IEnumerator Enemies(Vector3 at, Vector3 ahead)
    {
        Free(true);
        foreach (string kind in EnemyRoster.All.Select(p => p.Id))
        {
            TestEnemySouls enemy = EnemyRoster.Spawn(EnemyRoster.Find(kind), at + ahead * 9f).GetComponent<TestEnemySouls>();
            yield return 0.4f;
            Vector3 there = enemy.transform.position;
            Look(there + enemy.transform.forward * 3.6f + Vector3.up * 1.5f + enemy.transform.right * 0.8f, there + Vector3.up * 1.1f);
            yield return Shot("enemy_" + kind);
            Object.Destroy(enemy.gameObject);
        }

        Free(false);
    }

    /// <summary>With every line taken for recorded: who says what in a fight, at a being's call, at the palace. And the booth's cleaning.</summary>
    private static IEnumerator Voices(Vector3 at, Vector3 ahead)
    {
        report.AppendLine("voice lines read: " + VoiceBook.Lines.Count + "; booth: " + LamplitVoiceBooth.Check());
        VoiceBook.Pretend = AudioClip.Create("pretend", 11025, 1, 44100, false);
        VoiceBook.Spoken.Clear();
        player.Respawn(at + Vector3.up * 0.1f, Quaternion.LookRotation(ahead));
        player.GrantInvulnerability(9999f);
        GameObject dummy = EnemyRoster.Spawn(EnemyRoster.Find("latch_raider").Scaled(30f), player.transform.position + ahead * 2.6f);
        for (int i = 0; i < 40; i++)
        {
            Click(i % 4 < 2);
            yield return 0.2f;
        }

        Click(false);
        Object.Destroy(dummy);
        report.AppendLine("voices, fight: " + string.Join(" ", VoiceBook.Spoken));
        VoiceBook.Spoken.Clear();
        player.GetComponent<GuestAbilityController>().TestCast("flicker", true);
        player.Respawn(new Vector3(-2f, 0.4f, CityMap.Extent - 40f), Quaternion.LookRotation(Vector3.forward));
        yield return 9f;
        player.Respawn(new Vector3(-2f, 0.4f, CityMap.Extent + 47f), Quaternion.LookRotation(Vector3.forward));
        yield return 5f;
        report.AppendLine("voices, palace: " + string.Join(" ", VoiceBook.Spoken));
        VoiceBook.Spoken.Clear();
        foreach (string text in new[] { "And you, Kian. The needle does not move for you. It never has. So stay off the docks.", "Listen. Birds!", "Behind you." }) VoiceBook.SayText(text);
        report.AppendLine("voices, by text: " + string.Join(" ", VoiceBook.Spoken));
        VoiceBook.Pretend = null;
    }

    /// <summary>His body while he throws a power: standing, then on the run, then twice in a row.</summary>
    private static IEnumerator Casting(Vector3 at, Vector3 ahead)
    {
        GuestAbilityController powers = player.GetComponent<GuestAbilityController>();
        Vector3 side = Vector3.Cross(Vector3.up, ahead);
        foreach (string name in new[] { "stand", "run", "twice" })
        {
            player.Respawn(at + ahead * 6f + Vector3.up * 0.1f, Quaternion.LookRotation(ahead));
            player.GrantInvulnerability(9999f);
            yield return 6f;                 // Weapon away.
            Free(true);
            Time.captureFramerate = 60;
            for (int i = 0; i < 40 && name == "run"; i++)
            {
                Hold(Key.W);
                yield return null;
            }

            powers.TestCast("human", false);
            for (int i = 0; i < 72; i++)
            {
                if (name == "run") Hold(Key.W);
                if (name == "twice" && i == 14) powers.TestCast("human", false);
                Look(player.transform.position + side * 2.9f + ahead * 1.1f + Vector3.up * 1.5f, player.transform.position + ahead * 0.3f + Vector3.up * 1.05f);
                if (i % 6 == 0) ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "cast_" + name + "_" + (i / 6).ToString("00") + ".png"));
                yield return null;
            }

            Hold();
            Time.captureFramerate = 0;
            Free(false);
        }

        report.AppendLine("casting done");
    }

    /// <summary>Every power once, seen from the side, at three moments.</summary>
    private static IEnumerator ElementsTest(Vector3 at, Vector3 ahead)
    {
        GuestAbilityController powers = player.GetComponent<GuestAbilityController>();
        Free(true);
        foreach (string id in new[] { "human", "flicker", "kitewright", "reefbound", "palimpsest", "tollwarden", "stillheron", "orrery", "oldnight", "SASD" })
        {
            foreach (bool special in new[] { false, true })
            {
                if (id == "SASD" && special) continue;
                player.Respawn(at + ahead * 6f + Vector3.up * 0.1f, Quaternion.LookRotation(ahead));
                player.GrantInvulnerability(9999f);
                yield return 0.5f;
                Vector3 side = Vector3.Cross(Vector3.up, ahead);
                Look(player.transform.position + side * 7.5f - ahead + Vector3.up * 2.6f, player.transform.position + ahead * 2.4f + Vector3.up * 0.9f);
                Time.captureFramerate = 60;
                powers.TestCast(id, special);
                for (int i = 0; i < 46; i++)
                {
                    if (i == 5 || i == 16 || i == 44) ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "el_" + id + (special ? "_q_" : "_e_") + (i == 5 ? 0 : i == 16 ? 1 : 2) + ".png"));
                    yield return null;
                }

                Time.captureFramerate = 0;
                yield return 1.2f;
            }
        }

        Free(false);
        report.AppendLine("elements done");
    }

    /// <summary>What is heard, second by second: alone, hunted, in front of the palace.</summary>
    private static IEnumerator MusicTest(Vector3 at, Vector3 ahead)
    {
        float[] wave = new float[1024];
        foreach ((string name, Vector3 place) in new[] { ("street", at), ("near enemies", at + ahead * 26f), ("palace", new Vector3(-2f, 0.4f, 404f)), ("street again", at) })
        {
            player.Respawn(place, Quaternion.LookRotation(ahead));
            player.GrantInvulnerability(9999f);
            for (int i = 0; i < 6; i++)
            {
                yield return 1f;
                AudioListener.GetOutputData(wave, 0);
                float loud = Mathf.Sqrt(wave.Sum(v => v * v) / wave.Length);
                report.AppendLine("music " + name + " " + (i + 1) + " s: heard " + loud.ToString("0.000") + "   " + string.Join("  ", Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                    .Where(s => s.isPlaying && s.volume > 0f && (s.name.StartsWith("Night") || s.name == "Music")).OrderBy(s => s.name).Select(s => s.clip.name + " " + s.volume.ToString("0.00") + " @" + s.timeSamples)));
            }
        }
    }

    private static string Troubles()
    {
        LivingBody body = player.GetComponent<LivingBody>();
        return (body == null ? "no living body" : body.Trouble()) + "; time scale " + Time.timeScale.ToString("0.00") + ", at " + player.transform.position.ToString("0.0") + ", animators " +
            string.Join(" ", player.GetComponentsInChildren<Animator>(true).Select(a => a.name + ":" + a.isActiveAndEnabled + ":" + (a.runtimeAnimatorController != null)));
    }

    /// <summary>How far a foot that is on the ground slides, in centimetres for every metre he goes. A few are fine; ten can be seen.</summary>
    private static IEnumerator FeetTest(Vector3 at, Vector3 ahead)
    {
        foreach ((string name, Key[] held, bool locked) in new[]
        {
            ("run", new[] { Key.W }, false), ("sprint", new[] { Key.W, Key.LeftShift }, false), ("locked forward", new[] { Key.W }, true), ("locked right", new[] { Key.D }, true),
            ("locked left", new[] { Key.A }, true), ("locked back", new[] { Key.S }, true), ("locked back right", new[] { Key.S, Key.D }, true)
        })
        {
            player.Respawn(at + ahead * 20f + Vector3.up * 0.1f, Quaternion.LookRotation(ahead));
            player.GrantInvulnerability(9999f);
            yield return 1f;
            GameObject dummy = null;
            if (locked)
            {
                dummy = new GameObject("Watched") { layer = LayerMask.NameToLayer("Enemy") };
                dummy.transform.position = player.transform.position + ahead * 9f + Vector3.up;
                dummy.AddComponent<SphereCollider>().radius = 0.4f;
                player.WatchForTest(dummy.transform);
            }

            Transform[] feet = player.GetComponentsInChildren<Transform>().Where(t => t.name == "Toes_L" || t.name == "Toes_R").ToArray();
            Vector3[] last = feet.Select(f => f.position).ToArray();
            float[] low = feet.Select(f => 9f).ToArray();
            float[] slid = new float[3], gone = new float[3];
            float worst = 0f;
            Vector3 before = player.transform.position;
            int step = 0;
            StringBuilder rows = new StringBuilder();
            LivingBody.Watched = body =>
            {
                if (body.gameObject != player.gameObject) return;
                Vector3 now = player.transform.position;
                int part = step < 25 ? 0 : step < 90 ? 1 : 2;       // Starting, going, stopping.
                gone[part] += new Vector2(now.x - before.x, now.z - before.z).magnitude;
                before = now;
                rows.Append(step).Append(' ').Append(gone.Sum().ToString("0.000"));
                for (int f = 0; f < feet.Length; f++)
                {
                    Vector3 p = feet[f].position;
                    float high = p.y - now.y, by = new Vector2(p.x - last[f].x, p.z - last[f].z).magnitude;
                    low[f] = Mathf.Min(low[f], high);
                    if (high < low[f] + 0.02f && step > 2)
                    {
                        slid[part] += by;
                        worst = Mathf.Max(worst, by);
                    }

                    rows.Append(' ').Append(high.ToString("0.000")).Append(' ').Append(by.ToString("0.0000"));
                    last[f] = p;
                }

                rows.AppendLine();
                step++;
            };

            Time.captureFramerate = 60;
            int shot = -1;
            double late = EditorApplication.timeSinceStartup + (rows.Length == 0 ? 12.0 : 25.0);
            while (step < 130 && EditorApplication.timeSinceStartup < late)
            {
                if (step < 90) Hold(held);
                else Hold();
                if (step / 9 != shot)
                {
                    shot = step / 9;
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "feet_" + name.Replace(' ', '_') + "_" + shot.ToString("00") + ".png"));
                }

                yield return null;
            }

            LivingBody.Watched = null;
            Hold();
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(Folder, "feet_" + name.Replace(' ', '_') + ".txt"), rows.ToString());
            if (step == 0) report.AppendLine("feet " + name + ": NOT MEASURED. " + Troubles());
            else report.AppendLine("feet " + name + ": went " + gone.Sum().ToString("0.0") + " m; slid starting " + (100f * slid[0]).ToString("0.0") + " cm, going " +
                (100f * slid[1] / Mathf.Max(0.1f, gone[1])).ToString("0.0") + " cm for each metre, stopping " + (100f * slid[2]).ToString("0.0") + " cm; most in one frame " + (100f * worst).ToString("0.0") + " cm");
            if (dummy != null)
            {
                player.WatchForTest(null);
                Object.Destroy(dummy);
            }

            yield return 0.4f;
        }
    }

    /// <summary>Each way of fighting: how the weapon is worn, how it is held, and its whole combo.</summary>
    private static IEnumerator Styles(Vector3 at, Vector3 ahead)
    {
        CityClock.SetHour(16.4f);
        foreach (StyleId style in new[] { StyleId.Edge, StyleId.Colossus, StyleId.Swift, StyleId.Signhand, StyleId.Brawler, StyleId.Choir })
        {
            BodySystem.Instance.SetStyle(style);
            BodySystem.Instance.Practise(4000);
            player.Respawn(at + Vector3.up * 0.1f, Quaternion.LookRotation(ahead));
            player.GrantInvulnerability(9999f);
            yield return 6.5f;               // Long enough to put the weapon away.
            Free(true);
            Vector3 side = Vector3.Cross(Vector3.up, ahead);
            Vector3 here = player.transform.position;
            Look(here - ahead * 2.6f + side * 1.4f + Vector3.up * 1.6f, here + Vector3.up * 1.05f);
            yield return 0.3f;
            yield return Shot("worn_" + style);
            GameObject dummy = EnemyRoster.Spawn(EnemyRoster.Find("latch_raider").Scaled(60f), here + ahead * 3.4f);
            Vector3 middle = here + ahead * 1.9f;
            Look(middle + side * 5.4f + Vector3.up * 1.5f, middle + Vector3.up * 0.95f);
            yield return 0.2f;
            yield return Strip("style_" + style, style == StyleId.Colossus ? 30 : 20, frame => Click(frame % 4 < 2));
            Click(false);
            Object.Destroy(dummy);
            yield return 1.2f;
            Free(false);
        }
    }

    /// <summary>All eight beings in a row, in four moments, and then each from near.</summary>
    private static IEnumerator Bodies(Vector3 at, Vector3 ahead)
    {
        Free(true);
        Vector3 across = Vector3.Cross(Vector3.up, ahead).normalized;
        Vector3 middle = at + ahead * 10f;
        List<Animator> row = new List<Animator>();
        List<GameObject> holders = new List<GameObject>();
        for (int i = 0; i < MassProgression.Beings.Count(); i++)
        {
            string id = MassProgression.Beings.ElementAt(i).Id;
            GameObject holder = new GameObject("Row " + id);
            holder.transform.SetPositionAndRotation(middle + across * ((i - 3.5f) * 2.5f), Quaternion.LookRotation(-ahead + across * 0.55f));
            holders.Add(holder);
            bool there = CharacterModelLibrary.Dress(holder.transform, id, CharacterModelLibrary.HeightOf(id, 2f)) != null;
            BeingSoul.Bind(holder.transform, id);
            report.AppendLine("being " + id + (there ? " has its body" : " has NO BODY") + ", triangles " +
                              holder.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r => (int)(r.sharedMesh.triangles.Length / 3)));
            Animator body = holder.GetComponentInChildren<Animator>();
            if (body != null) row.Add(body);
        }

        foreach ((string state, float moment) in new[] { ("Idle", 0f), ("Run", 0.3f), ("Attack1", 0.3f), ("Attack1", 0.43f), ("Heavy", 0.3f), ("Heavy", 0.43f), ("Death", 1f) })
        {
            foreach (Animator body in row)
            {
                body.Play(state, 0, Mathf.Min(moment, 0.999f));
                body.speed = 0f;
            }

            Look(middle - ahead * 12f + Vector3.up * 2.4f, middle + Vector3.up * 1.5f);
            yield return 0.2f;
            yield return Shot("row_" + state + "_" + moment.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }

        foreach (Animator body in row) body.Play("Idle", 0, 0f);
        yield return 0.2f;
        foreach (GameObject holder in holders)
        {
            Vector3 there = holder.transform.position;
            float tall = CharacterModelLibrary.HeightOf(holder.name.Substring(4), 2f);
            foreach (GameObject other in holders) other.SetActive(other == holder);
            Look(there + holder.transform.forward * (tall * 1.35f) + Vector3.up * (tall * 0.6f), there + Vector3.up * (tall * 0.55f));
            yield return Shot("near_" + holder.name.Substring(4));
        }

        foreach (GameObject holder in holders) Object.Destroy(holder);
        Free(false);
    }

    private static IEnumerator Citizens(Vector3 at)
    {
        Free(true);
        int shot = 0;
        foreach (CrowdBody citizen in Object.FindObjectsByType<CrowdBody>().OrderBy(c => (c.transform.position - at).sqrMagnitude).Take(3))
        {
            Vector3 there = citizen.transform.position;
            float tall = citizen.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y) - there.y;
            report.AppendLine("citizen " + shot + " height " + tall.ToString("0.00") + " m");
            Look(there + citizen.transform.forward * 4f + Vector3.up * 1.5f, there + Vector3.up);
            yield return Shot("citizen_" + ++shot);
        }

        Free(false);
    }

    /// <summary>From the last street to the top of the first stair of the palace, on foot.</summary>
    private static IEnumerator Way()
    {
        (string name, Vector3 spot)[] stops =
        {
            ("street", new Vector3(0f, 0.3f, 300f)), ("square", new Vector3(1.5f, 0.4f, 368f)), ("bridge", new Vector3(-2f, 0.4f, 404f)), ("gate", new Vector3(0f, 0.4f, 434f)),
            ("court", new Vector3(-13f, 0.4f, 452f)), ("stair", new Vector3(4f, 2.2f, 556f)), ("flight", new Vector3(4f, 22f, 577f))
        };
        foreach ((string name, Vector3 spot) in stops)
        {
            player.Respawn(spot, Quaternion.identity);
            player.GrantInvulnerability(9999f);
            yield return 2f;
            Vector3 here = player.transform.position;
            report.AppendLine("way " + name + " asked " + spot.ToString("0.0") + " stands " + here.ToString("0.0"));
            yield return Rate(name);
            yield return Shot("way_" + name);
        }

        // On the steps, from the side: both feet must be on stone.
        Free(true);
        Vector3 hero = player.transform.position;
        Look(hero + new Vector3(3.2f, 0.6f, -0.4f), hero + Vector3.up * 0.75f);
        yield return 0.3f;
        yield return Shot("way_feet");
        Look(new Vector3(-170f, 95f, 330f), new Vector3(10f, 22f, 520f));
        yield return 0.6f;
        yield return Shot("way_air");
        Free(false);
    }

    private static IEnumerator Places()
    {
        (string name, Vector3 spot)[] places =
        {
            ("oldtown", CityMap.OldTownCourt), ("civic", CityMap.CivicSquare), ("harbor", CityMap.HarborYard),
            ("park", CityMap.ParkGreen), ("breach", CityMap.BreachYard), ("backlot", CityMap.BackLot), ("north", new Vector3(0f, 0.25f, 330f))
        };
        foreach ((string name, Vector3 spot) in places)
        {
            player.Respawn(spot + Vector3.up * 0.3f, Quaternion.identity);
            player.GrantInvulnerability(9999f);
            yield return 2.5f;
            yield return Rate(name);
            yield return Shot("place_" + name);
        }
    }

    private static IEnumerator Hours()
    {
        Free(true);
        foreach (float hour in new[] { 5.6f, 9f, 13f, 17.6f, 19f, 23f })
        {
            CityClock.SetHour(hour);
            Look(new Vector3(0f, 30f, -140f), new Vector3(-20f, 52f, 200f));
            yield return 1f;
            yield return Shot("hour_" + hour.ToString("00.0", System.Globalization.CultureInfo.InvariantCulture));
        }

        CityClock.SetHour(17.2f);
        Free(false);
    }

    /// <summary>As each being: the bars, a window, and the one light of its body.</summary>
    private static IEnumerator Beings()
    {
        GuestManager guests = player.GetComponent<GuestManager>();
        foreach (FormDefinition form in guests.GetAllForms().ToList())
        {
            if (form.id == "human") continue;

            guests.UnlockForm(form.id);
            guests.SetFormInActiveDial(form.id, true);
        }

        // The frame burning over from one being to another, picture by picture.
        yield return Tap(Key.K);
        yield return 0.8f;
        foreach (UIForge forge in Object.FindObjectsByType<UIForge>()) forge.Paint(UIFormStyles.For("oldnight"));
        for (int i = 0; i < 12; i++)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "burn_" + i.ToString("00") + ".png"));
            yield return 0.15f;
        }

        yield return Tap(Key.K);
        yield return 0.5f;
        guests.OpenDial();
        yield return 0.6f;
        yield return Shot("dial");
        guests.CancelDial();

        // Magic grows: one at his side, then three, then he is one of them himself.
        LevelSystem level = LevelSystem.Instance;
        level.AddXp(400000);
        report.AppendLine("magic " + Magic.Rank + " beings " + Magic.Beings);
        guests.AddEnergy(999f);
        SummonSystem.Instance.CallOne("flicker");
        yield return 1.5f;
        yield return Shot("called_1");
        while (Magic.Rank < Magic.Become && level.TrySpendSkillPoint(HeroSkill.Ult)) { }
        foreach (BeingInfo being in MassProgression.Beings) MassProgression.Instance.GrantForTest(being.Id);
        report.AppendLine("magic " + Magic.Rank + " beings " + Magic.Beings + " become " + Magic.CanBecome);
        guests.AddEnergy(999f);
        SummonSystem.Instance.CallOne("tollwarden");
        guests.AddEnergy(999f);
        SummonSystem.Instance.CallOne("reefbound");
        yield return 1.5f;
        report.AppendLine("present " + SummonSystem.Instance.Present + " light held " + guests.Reserved.ToString("0.00"));
        yield return Shot("called_3");
        foreach (string id in new[] { "flicker", "stillheron", "reefbound", "oldnight", "tollwarden" })
        {
            guests.RevertToHuman();
            yield return 0.4f;
            guests.AddEnergy(999f);
            guests.OpenDial();
            for (int i = 0; i < 12 && guests.GetDialForm(i) != null; i++)
            {
                if (guests.GetDialForm(i).id == id) guests.SelectPreview(i);
            }

            guests.ConfirmTransform();
            yield return 2.2f;
            yield return Shot("as_" + id);
            yield return Tap(Key.K);
            yield return 0.8f;
            yield return Shot("window_" + id);
            yield return Tap(Key.K);
            yield return 0.4f;
        }

        guests.RevertToHuman();
        yield return 1f;
    }

    private static IEnumerator Menus()
    {
        foreach (Key key in new[] { Key.P, Key.K, Key.J, Key.M, Key.B })
        {
            yield return Tap(key);
            yield return 0.8f;
            yield return Shot("menu_" + key);
            yield return Tap(key);
            yield return 0.5f;
        }

        yield return Tap(Key.F1);
        yield return 0.8f;
        yield return Shot("menu_F1");
        yield return Tap(Key.F1);
        yield return 0.4f;
        FullMenusUI menus = Object.FindAnyObjectByType<FullMenusUI>();
        if (menus != null)
        {
            menus.ShowDialog("The lamplighter", new[] { "The sea gave him back, and kept an arm." });
            yield return 2.2f;
            yield return Shot("menu_talk");
        }
    }

    private static IEnumerator Rate(string where)
    {
        int first = Time.frameCount;
        float began = Time.realtimeSinceStartup;
        yield return 2f;
        float fps = (Time.frameCount - first) / Mathf.Max(0.01f, Time.realtimeSinceStartup - began);
        report.AppendLine("fps " + fps.ToString("0") + " at " + where + "   triangles " + UnityStats.triangles + "   draws " + UnityStats.drawCalls);
    }

    private static IEnumerator Shot(string name)
    {
        yield return 0.25f;
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + ".png"));
        yield return 0.35f;
    }

    private static IEnumerator Strip(string name, int count, System.Action<int> each)
    {
        Time.captureFramerate = 30;    // The game runs at a fixed step here, so no frame of the move is lost.
        int next = Time.frameCount + 1;
        for (int i = 0; i < count; i++)
        {
            each(i);
            while (Time.frameCount < next) yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + "_" + i.ToString("00") + ".png"));
            next = Time.frameCount + 3;
        }

        yield return null;
        Time.captureFramerate = 0;
    }

    private static IEnumerator Tap(Key key)
    {
        Hold(key);
        int next = Time.frameCount + 3;
        while (Time.frameCount < next) yield return null;
        Hold();
        next = Time.frameCount + 3;
        while (Time.frameCount < next) yield return null;
    }

    private static void Hold(params Key[] held) => InputSystem.QueueStateEvent(keys, new KeyboardState(held));

    private static void Click(bool down) => InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, down));

    private static void Free(bool free)
    {
        if (view.TryGetComponent(out TargetLockCamera follow)) follow.enabled = !free;
    }

    private static void Look(Vector3 from, Vector3 to) => view.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
}
