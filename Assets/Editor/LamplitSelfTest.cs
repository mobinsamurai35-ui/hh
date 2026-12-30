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
        if (Wants("measure")) MeasureModels();
        yield return Rate("start");
        yield return Shot("01_start");

        Vector3 at = player.transform.position;
        Vector3 ahead = player.VisualRoot.forward;
        if (Wants("hero")) yield return Hero(at, ahead);
        if (Wants("enemies")) yield return Enemies(at, ahead);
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

        guests.OpenDial();
        yield return 0.6f;
        yield return Shot("dial");
        guests.CancelDial();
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
