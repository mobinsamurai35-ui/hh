using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Lamplit > Voice Booth. One line after another, large and in Persian, with a word on how to say it. Space records and stops, Enter goes
/// on. Each take is trimmed, cleaned, levelled and saved under its own name, and the game speaks it the next time it runs.
/// </summary>
public sealed class LamplitVoiceBooth : EditorWindow
{
    private const string Folder = "Assets/Resources/Voice/fa/";
    private const int Rate = 44100, Longest = 25;
    private static readonly Color Gold = new Color(0.89f, 0.72f, 0.42f), Dim = new Color(0.62f, 0.58f, 0.52f), Red = new Color(0.86f, 0.22f, 0.16f);

    private static readonly (string Who, string Name)[] Roles =
    {
        ("kian", "کیان"), ("king", "شاه"), ("auctioneer", "حراجچی"), ("appraiser", "ارزیاب"), ("latch", "خانم کلون"), ("flicker", "سوسو"), ("tara", "تارا"), ("adaeze", "آدایزه"),
        ("ilse", "ایلزه"), ("sable", "سیبل"), ("mina", "مینا"), ("pim", "پیم"), ("yun", "یون"), ("man", "مردم (مرد)"), ("woman", "مردم (زن)"), ("teller", "راوی")
    };

    private int role, index, take = 1, device;
    private AudioClip recording, last;
    private float level, peak;
    private Font letters;
    private GUIStyle big, note, small, head;
    private string message = string.Empty;
    private bool saved;
    private string played;

    [MenuItem("Lamplit/Voice Booth", priority = 5)]
    private static void Open()
    {
        LamplitVoiceBooth window = GetWindow<LamplitVoiceBooth>(false, "Voice Booth");
        window.minSize = new Vector2(860f, 640f);
        window.Show();
    }

    private void OnEnable()
    {
        letters = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Tahoma", "Arial" }, 30);
        device = Best();
        Next(false);
    }

    private static string Fa(int n) => string.Concat(n.ToString().Select(c => (char)('\u06F0' + (c - '0'))));

    /// <summary>A real microphone before a virtual one.</summary>
    private static int Best()
    {
        string[] names = Microphone.devices;
        int real = System.Array.FindIndex(names, n => n.IndexOf("virtual", System.StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("mix", System.StringComparison.OrdinalIgnoreCase) < 0);
        return Mathf.Max(0, real);
    }

    private void OnDisable()
    {
        if (recording != null) Microphone.End(Device);
        recording = null;
        if (saved) AssetDatabase.Refresh();
    }

    private List<VoiceBook.Line> Lines => VoiceBook.Lines.Where(l => l.Who == Roles[role].Who).ToList();
    private string Device => Microphone.devices.Length > 0 ? Microphone.devices[Mathf.Clamp(device, 0, Microphone.devices.Length - 1)] : null;
    private static string PathOf(string id, int n) => Folder + id + "_" + n + ".wav";
    private static bool Has(string id, int n) => File.Exists(PathOf(id, n));

    private void Update()
    {
        if (recording == null) return;
        int at = Microphone.GetPosition(Device);
        if (at > 1024)
        {
            float[] now = new float[1024];
            recording.GetData(now, at - 1024);
            level = now.Max(v => Mathf.Abs(v));
            peak = Mathf.Max(peak, level);
        }

        if (!Microphone.IsRecording(Device)) Stop();
        Repaint();
    }

    private void Styles()
    {
        if (big != null) return;
        big = new GUIStyle(EditorStyles.label) { font = letters, fontSize = 34, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = false };
        big.normal.textColor = big.hover.textColor = new Color(0.97f, 0.93f, 0.86f);
        note = new GUIStyle(big) { fontSize = 19 };
        note.normal.textColor = note.hover.textColor = Gold;
        small = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 13 };
        small.normal.textColor = small.hover.textColor = Dim;
        head = new GUIStyle(big) { fontSize = 15, wordWrap = false };
    }

    private string Fa(string text, GUIStyle style, float width) => PersianText.Wrap(text, width, s => style.CalcSize(new GUIContent(s)).x);

    private void OnGUI()
    {
        Styles();
        EditorGUI.DrawRect(new Rect(0f, 0f, position.width, position.height), new Color(0.055f, 0.048f, 0.042f));
        Keys();
        List<VoiceBook.Line> lines = Lines;
        float wide = position.width;

        // Who.
        float x = wide - 12f, y = 10f;
        for (int i = 0; i < Roles.Length; i++)
        {
            List<VoiceBook.Line> theirs = VoiceBook.Lines.Where(l => l.Who == Roles[i].Who).ToList();
            int whole = theirs.Sum(l => l.Takes), done = theirs.Sum(l => Enumerable.Range(1, l.Takes).Count(n => Has(l.Id, n)));
            string name = PersianText.Line(Roles[i].Name + "   " + Fa(done) + " / " + Fa(whole));
            float size = head.CalcSize(new GUIContent(name)).x + 22f;
            if (x - size < 12f) { x = wide - 12f; y += 32f; }
            Rect box = new Rect(x - size, y, size, 27f);
            EditorGUI.DrawRect(box, i == role ? new Color(0.36f, 0.25f, 0.12f) : done == whole ? new Color(0.13f, 0.17f, 0.10f) : new Color(0.12f, 0.105f, 0.09f));
            if (GUI.Button(box, name, head) && recording == null)
            {
                role = i;
                index = 0;
                Next(false);
            }

            x -= size + 6f;
        }

        y += 40f;
        if (lines.Count == 0) return;
        index = Mathf.Clamp(index, 0, lines.Count - 1);
        VoiceBook.Line line = lines[index];
        GUI.Label(new Rect(0f, y, wide, 22f), line.Id + "      line " + (index + 1) + " of " + lines.Count, small);

        // The words.
        float middle = position.height * 0.44f;
        string words = Fa(line.Persian, big, wide - 90f);
        GUI.Label(new Rect(20f, y + 20f, wide - 40f, middle - y), words, big);
        GUI.Label(new Rect(30f, middle + 14f, wide - 60f, 54f), Fa(line.How, note, wide - 80f), note);
        GUI.Label(new Rect(60f, middle + 68f, wide - 120f, 34f), line.English, small);

        // Takes.
        float left = wide * 0.5f - line.Takes * 27f;
        for (int n = 1; n <= line.Takes; n++)
        {
            Rect box = new Rect(left + (n - 1) * 54f, middle + 112f, 48f, 32f);
            EditorGUI.DrawRect(box, n == take ? new Color(0.42f, 0.29f, 0.13f) : new Color(0.12f, 0.105f, 0.09f));
            if (GUI.Button(box, Fa(n) + (Has(line.Id, n) ? " \u2713" : ""), head) && recording == null) take = n;
        }

        // The needle.
        Rect bar = new Rect(wide * 0.5f - 220f, middle + 160f, 440f, 10f);
        EditorGUI.DrawRect(bar, new Color(0.12f, 0.105f, 0.09f));
        if (recording != null) EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(level), bar.height), level > 0.95f ? Red : Gold);

        float foot = middle + 188f;
        if (Knob(new Rect(wide * 0.5f - 110f, foot, 220f, 48f), recording != null ? "پایان" : "ضبط", recording != null ? Red : new Color(0.45f, 0.30f, 0.13f))) Toggle();
        if (Knob(new Rect(wide * 0.5f + 124f, foot, 150f, 48f), "قبلی", new Color(0.14f, 0.12f, 0.10f)) && recording == null) Step(-1);
        if (Knob(new Rect(wide * 0.5f - 274f, foot, 150f, 48f), "بعدی", new Color(0.14f, 0.12f, 0.10f)) && recording == null) Next(true);
        if (Has(line.Id, take) && Knob(new Rect(wide * 0.5f - 90f, foot + 71f, 180f, 34f), "پخش", new Color(0.14f, 0.12f, 0.10f))) Play(line);
        GUI.Label(new Rect(wide * 0.5f - 110f, foot + 49f, 220f, 18f), "Space", small);
        GUI.Label(new Rect(wide * 0.5f - 274f, foot + 49f, 150f, 18f), "Enter", small);
        if (Has(line.Id, take)) GUI.Label(new Rect(wide * 0.5f + 124f, foot + 71f, 60f, 34f), "P", small);
        GUI.Label(new Rect(20f, foot + 110f, wide - 40f, 28f), PersianText.Line(message), note);

        string[] names = Microphone.devices;
        if (names.Length == 0) GUI.Label(new Rect(0f, position.height - 26f, wide, 22f), "No microphone found.", small);
        else if (recording == null)
        {
            GUI.Label(new Rect(12f, position.height - 28f, 80f, 22f), "Microphone", small);
            device = EditorGUI.Popup(new Rect(98f, position.height - 26f, 380f, 20f), device, names);
        }
    }

    private bool Knob(Rect box, string text, Color color)
    {
        EditorGUI.DrawRect(box, color);
        return GUI.Button(box, PersianText.Line(text), head);
    }

    private void Keys()
    {
        Event now = Event.current;
        if (now.type != EventType.KeyDown) return;
        if (now.keyCode == KeyCode.Space) Toggle();
        else if (now.keyCode == KeyCode.Return && recording == null) Next(true);
        else if (now.keyCode == KeyCode.P && recording == null) Play(Lines[index]);
        else return;
        now.Use();
    }

    private void Step(int way)
    {
        index = Mathf.Clamp(index + way, 0, Lines.Count - 1);
        take = 1;
        message = string.Empty;
    }

    /// <summary>To the next take that is still missing.</summary>
    private void Next(bool past)
    {
        List<VoiceBook.Line> lines = Lines;
        message = string.Empty;
        for (int i = past ? index : 0; i < lines.Count; i++)
        {
            for (int n = 1; n <= lines[i].Takes; n++)
            {
                if (Has(lines[i].Id, n) || past && i == index && n <= take) continue;
                index = i;
                take = n;
                return;
            }
        }

        if (past && index < lines.Count - 1) Step(1);
    }

    private void Toggle()
    {
        if (recording != null)
        {
            Stop();
            return;
        }

        if (Device == null) return;
        typeof(EditorWindow).Assembly.GetType("UnityEditor.AudioUtil")?.GetMethod("StopAllPreviewClips", Any)?.Invoke(null, null);
        peak = 0f;
        message = string.Empty;
        recording = Microphone.Start(Device, false, Longest, Rate);
    }

    private void Stop()
    {
        int length = Microphone.IsRecording(Device) ? Microphone.GetPosition(Device) : recording.samples;
        Microphone.End(Device);
        AudioClip raw = recording;
        recording = null;
        level = 0f;
        if (length < Rate / 8) { message = "خیلی کوتاه بود؛ دوباره بگو."; return; }

        float[] all = new float[length * raw.channels], one = new float[length];
        raw.GetData(all, 0);
        for (int i = 0; i < length; i++) for (int c = 0; c < raw.channels; c++) one[i] += all[i * raw.channels + c] / raw.channels;
        float[] clean = Clean(one, raw.frequency, out string trouble);
        message = trouble ?? "ذخیره شد.";
        if (clean == null) return;

        Directory.CreateDirectory(Folder);
        string path = PathOf(Lines[index].Id, take);
        Write(path, clean, raw.frequency);
        saved = true;
        last = AudioClip.Create("take", clean.Length, 1, raw.frequency, false);
        last.SetData(clean, 0);
        played = Lines[index].Id + take;
    }

    /// <summary>Rumble out, silence off both ends, room noise down between words, peaks tamed, everyone equally loud.</summary>
    private static float[] Clean(float[] x, int rate, out string trouble)
    {
        trouble = null;
        float top = x.Max(v => Mathf.Abs(v));
        if (top < 0.02f) { trouble = "صدایی نشنیدم؛ میکروفون را چک کن."; return null; }
        if (x.Count(v => Mathf.Abs(v) > 0.985f) > 12) trouble = "ذخیره شد، ولی صدا کمی خراب شده؛ یک قدم عقب‌تر دوباره بگو.";

        float a = Mathf.Exp(-2f * Mathf.PI * 75f / rate), px = 0f, py = 0f;
        for (int pass = 0; pass < 2; pass++)
        {
            px = py = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float y = a * (py + x[i] - px);
                px = x[i];
                py = y;
                x[i] = y;
            }
        }

        int hop = rate / 100, n = x.Length / hop;
        float[] loud = new float[n];
        for (int i = 0; i < n; i++)
        {
            float sum = 0f;
            for (int k = 0; k < hop; k++) sum += x[i * hop + k] * x[i * hop + k];
            loud[i] = Mathf.Sqrt(sum / hop);
        }

        float[] sorted = loud.OrderBy(v => v).ToArray();
        float floor = sorted[n / 10], most = sorted[Mathf.Min(n - 1, (int)(n * 0.95f))], gate = Mathf.Max(floor * 2.6f, most * 0.045f);
        int first = System.Array.FindIndex(loud, v => v > gate), end = System.Array.FindLastIndex(loud, v => v > gate);
        if (first < 0 || end - first < 6) { first = 0; end = n - 1; }
        int from = Mathf.Max(0, first * hop - rate / 25), to = Mathf.Min(x.Length, (end + 1) * hop + rate / 6);
        float[] y2 = new float[to - from];
        float open_ = 1f, held = 0f;
        for (int i = 0; i < y2.Length; i++)
        {
            float now = loud[Mathf.Min(n - 1, (from + i) / hop)];
            open_ = Mathf.MoveTowards(open_, now > gate * 0.7f ? 1f : 0.25f, now > gate * 0.7f ? 90f / rate : 7f / rate);
            y2[i] = x[from + i] * open_;
            held = Mathf.Max(held, Mathf.Abs(y2[i]));
        }

        float square = 0f;
        int counted = 0;
        foreach (float v in y2) if (Mathf.Abs(v) > held * 0.03f) { square += v * v; counted++; }
        float gain = 0.16f / Mathf.Max(0.0001f, Mathf.Sqrt(square / Mathf.Max(1, counted)));
        for (int i = 0; i < y2.Length; i++)
        {
            float v = y2[i] * gain;
            y2[i] = Mathf.Abs(v) < 0.6f ? v : Mathf.Sign(v) * (0.6f + 0.36f * (float)System.Math.Tanh((Mathf.Abs(v) - 0.6f) / 0.36f));
            y2[i] *= Mathf.Min(1f, i / (rate * 0.006f)) * Mathf.Min(1f, (y2.Length - i) / (rate * 0.05f));
        }

        return y2;
    }

    /// <summary>For the self test: a made-up take goes through the same cleaning. Returns what came out.</summary>
    public static string Check()
    {
        float[] x = new float[Rate * 3];
        System.Random dice = new System.Random(4);
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate, voice = t > 1f && t < 1.8f ? 0.2f * Mathf.Sin(t * 900f) * (0.6f + 0.4f * Mathf.Sin(t * 23f)) : 0f;
            x[i] = voice + 0.004f * ((float)dice.NextDouble() - 0.5f) + 0.02f * Mathf.Sin(t * 2f * Mathf.PI * 50f);
        }

        float[] y = Clean(x, Rate, out string trouble);
        if (y == null) return "nothing left: " + trouble;
        Write(Path.Combine("TestPictures", "voice_check.wav"), y, Rate);
        return "3.00 s in, " + (y.Length / (float)Rate).ToString("0.00") + " s out, loudness " + Mathf.Sqrt(y.Sum(v => v * v) / y.Length).ToString("0.000") + ", peak " + y.Max(v => Mathf.Abs(v)).ToString("0.00") + (trouble != null ? ", " + trouble : "");
    }

    private static void Write(string path, float[] x, int rate)
    {
        using BinaryWriter file = new BinaryWriter(File.Create(path));
        file.Write("RIFF".ToCharArray()); file.Write(36 + x.Length * 2); file.Write("WAVEfmt ".ToCharArray()); file.Write(16);
        file.Write((short)1); file.Write((short)1); file.Write(rate); file.Write(rate * 2); file.Write((short)2); file.Write((short)16);
        file.Write("data".ToCharArray()); file.Write(x.Length * 2);
        foreach (float v in x) file.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767f));
    }

    private void Play(VoiceBook.Line line)
    {
        AudioClip clip = last;
        if (clip == null || played != line.Id + take)
        {
            if (!Has(line.Id, take)) return;
            byte[] raw = File.ReadAllBytes(PathOf(line.Id, take));
            float[] x = new float[(raw.Length - 44) / 2];
            for (int i = 0; i < x.Length; i++) x[i] = System.BitConverter.ToInt16(raw, 44 + i * 2) / 32768f;
            clip = AudioClip.Create("take", x.Length, 1, System.BitConverter.ToInt32(raw, 24), false);
            clip.SetData(x, 0);
        }

        // The editor's own way of playing a clip: it needs no scene.
        System.Type preview = typeof(EditorWindow).Assembly.GetType("UnityEditor.AudioUtil");
        preview?.GetMethod("StopAllPreviewClips", Any)?.Invoke(null, null);
        preview?.GetMethod("PlayPreviewClip", Any)?.Invoke(null, new object[] { clip, 0, false });
    }

    private const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
}
