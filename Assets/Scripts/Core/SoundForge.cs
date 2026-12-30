using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every sound of the game, worked out in code. No files, nothing to license. A real recording with the same name in
/// Resources/Audio always wins over the one made here. The music leans on Persian modes: plucked strings with a neutral
/// second, frame drums, one long drone.
/// </summary>
public static class SoundForge
{
    public const int Rate = 32000;

    public sealed class Sound
    {
        public float[] Left;
        public float[] Right;
        public bool Loops;
    }

    private static readonly Dictionary<string, Func<Sound>> Book = new Dictionary<string, Func<Sound>>
    {
        { "step", () => Step(11, 0f) }, { "step_stone", () => Step(23, 0f, 1f) }, { "step_grass", () => Grass() }, { "step_wet", () => Step(41, 1f) }, { "cloth", Cloth },
        { "swing", () => Swing(0.34f, 900f, 0.55f) }, { "swing_heavy", () => Swing(0.62f, 420f, 0.85f) }, { "dodge", () => Swing(0.42f, 620f, 0.4f) },
        { "swing_blade", () => Swing(0.30f, 1500f, 0.22f, 0.55f) }, { "swing_blade_heavy", () => Swing(0.46f, 1150f, 0.4f, 0.7f) }, { "swing_short", () => Swing(0.19f, 2100f, 0.12f, 0.4f) },
        { "swing_great", () => Swing(0.78f, 250f, 1.25f) }, { "swing_fist", () => Swing(0.22f, 560f, 0.7f) }, { "swing_claw", () => Swing(0.30f, 760f, 0.5f, 0.15f) },
        { "hit_blade", () => Cut(0.42f, 1f) }, { "hit_blade_heavy", () => Cut(0.75f, 1.6f) }, { "hit_short", () => Cut(0.26f, 0.6f) }, { "hit_great", () => Crush() }, { "hit_fist", () => Blow(0.34f, 118f, 33) },
        { "hit", () => Blow(0.5f, 96f, 5) }, { "hit_heavy", () => Blow(1.1f, 58f, 8) }, { "parry", Parry }, { "hurt", () => Blow(0.45f, 74f, 13) },
        { "tell", Tell }, { "fall", () => Blow(1.6f, 44f, 21) }, { "kindle", Kindle }, { "revive", Revive }, { "transform", () => Change(1f) },
        { "awaken", () => Change(1.8f) }, { "revert", Revert }, { "dial_tick", () => Tick(1900f, 0.05f) }, { "dial_open", () => Tick(620f, 0.22f) },
        { "ui_move", () => Tick(1300f, 0.04f) }, { "ui_accept", () => Tick(780f, 0.16f) }, { "timeout_beep", Beat }, { "dial_hum", () => Hum(98f) },
        { "ability", () => Swing(0.8f, 300f, 0.7f) }, { "rain", Rain }, { "wind", Wind }, { "fire", Fire }, { "thunder", Thunder },
        { "city", City }, { "palace", Palace }, { "boss", () => Drums(108f, 38.891f, 3) }, { "rival_battle", () => Drums(126f, 43.654f, 9) }, { "car_radio", Radio }
    };

    public static bool IsMusic(string key) => key == "city" || key == "palace" || key == "boss" || key == "rival_battle" || key == "car_radio";

    public static AudioClip Clip(string key) => Clip(key, Make(key));

    public static AudioClip Clip(string key, Sound sound)
    {
        if (sound == null) return null;

        int count = sound.Left.Length;
        int channels = sound.Right != null ? 2 : 1;
        float[] data = new float[count * channels];
        for (int i = 0; i < count; i++)
        {
            data[i * channels] = sound.Left[i];
            if (channels == 2) data[i * 2 + 1] = sound.Right[i];
        }

        AudioClip clip = AudioClip.Create("Forged " + key, count, channels, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>
    /// How many different takes a sound has. Nothing real sounds the same twice, so everything heard often has eight: the same
    /// thing done again, a little sooner, duller, harder. Ask for one with "step#3".
    /// </summary>
    public static int Takes(string key) =>
        key.StartsWith("step", StringComparison.Ordinal) || key.StartsWith("swing", StringComparison.Ordinal) || key.StartsWith("hit", StringComparison.Ordinal) ||
        key == "cloth" || key == "dodge" || key == "hurt" ? 8
        : key == "parry" || key == "tell" || key == "fall" || key == "thunder" || key.StartsWith("ability", StringComparison.Ordinal) ? 7
        : key == "kindle" || key == "ui_move" || key == "ui_accept" || key == "dial_tick" ? 4 : 1;

    // Which take is being made. Each thread has its own, because sounds are made beside the game.
    [ThreadStatic] private static int take;
    [ThreadStatic] private static int asked;
    [ThreadStatic] private static int salt;

    /// <summary>A value of this take, up to 'spread' of itself away from the first one. The first take is the sound as it was meant.</summary>
    private static float Vary(float value, float spread)
    {
        asked++;
        if (take == 0) return value;
        uint h = (uint)(take * 374761393 + asked * 668265263 + salt * 1274126177);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return value * (1f + spread * ((h & 0xffff) / 32767.5f - 1f));
    }

    private static int Seed(int seed) => seed + take * 7919;

    public static Sound Make(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        int mark = key.IndexOf('#');
        take = mark < 0 ? 0 : int.Parse(key.Substring(mark + 1));
        asked = 0;
        if (mark >= 0) key = key.Substring(0, mark);
        salt = 0;
        foreach (char c in key) salt = salt * 31 + c;
        if (!Book.TryGetValue(key, out Func<Sound> recipe) && key.StartsWith("ability_", StringComparison.Ordinal)) recipe = Book["ability"];
        return recipe?.Invoke();
    }

    public static IEnumerable<string> Names => Book.Keys;

    // ---------------------------------------------------------------- Tools

    public sealed class Dice
    {
        private uint state;
        public Dice(int seed) { state = (uint)seed * 2654435761u + 1u; }
        public float Next() { state ^= state << 13; state ^= state >> 17; state ^= state << 5; return state / 4294967296f; }
        public float Noise() => Next() * 2f - 1f;
    }

    /// <summary>A two-pole filter that can sweep: low, band and high come out together.</summary>
    private struct Sieve
    {
        private float low, band;
        public float High, Band, Low;
        public void Feed(float x, float hertz, float ring)
        {
            float f = 2f * (float)Math.Sin(Math.PI * Math.Min(hertz, Rate * 0.22f) / Rate);
            low += f * band;
            High = x - low - ring * band;
            band += f * High;
            Low = low;
            Band = band;
        }
    }

    private static float Sin(double turns) => (float)Math.Sin(turns * 2.0 * Math.PI);
    private static float Fall(float t, float seconds) => (float)Math.Exp(-t / seconds);
    private static float Rise(float t, float seconds) => t >= seconds ? 1f : t / seconds;
    private static float[] Empty(float seconds) => new float[(int)(seconds * Rate)];
    private static float Soft(float x) => (float)Math.Tanh(x);

    private static Sound Done(float[] left, float peak, bool loops = false, float[] right = null)
    {
        float top = 1e-6f;
        foreach (float v in left) top = Math.Max(top, Math.Abs(v));
        if (right != null) foreach (float v in right) top = Math.Max(top, Math.Abs(v));
        float gain = peak / top;
        int count = left.Length, edge = loops ? 0 : Math.Min(count / 4, Rate / 100);
        for (int i = 0; i < count; i++)
        {
            float g = gain * (i >= count - edge && edge > 0 ? (count - i) / (float)edge : 1f);
            left[i] *= g;
            if (right != null) right[i] *= g;
        }

        return new Sound { Left = left, Right = right, Loops = loops };
    }

    /// <summary>Folds the tail over the start, so a loop has no seam.</summary>
    private static float[] Seamless(float[] x, float seconds)
    {
        int fold = (int)(seconds * Rate), count = x.Length - fold;
        float[] y = new float[count];
        Array.Copy(x, y, count);
        for (int i = 0; i < fold; i++)
        {
            float t = i / (float)fold;
            y[i] = x[i] * (float)Math.Sqrt(t) + x[count + i] * (float)Math.Sqrt(1f - t);
        }

        return y;
    }

    /// <summary>Stone walls: four combs and two all-passes, a little different for each ear. Wraps around for loops.</summary>
    private static float[] Hall(float[] x, float amount, float seconds, int ear, bool wrap)
    {
        int count = x.Length;
        float[] wet = new float[count], y = new float[count];
        int[] combs = { 1187 + ear * 23, 1367 + ear * 31, 1553 + ear * 17, 1741 + ear * 29 };
        int turns = wrap ? 2 : 1;
        foreach (int size in combs)
        {
            float[] ring = new float[size];
            float back = (float)Math.Pow(0.001, size / (double)Rate / seconds), dull = 0f;
            for (int pass = 0; pass < turns; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    int at = (int)((i + (long)pass * count) % size);
                    float o = ring[at];
                    dull += (o - dull) * 0.42f;
                    ring[at] = x[i] + dull * back;
                    if (pass == turns - 1) wet[i] += o * 0.25f;
                }
            }
        }

        foreach (int size in new[] { 277 + ear * 7, 113 + ear * 5 })
        {
            float[] ring = new float[size];
            for (int pass = 0; pass < turns; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    int at = (int)((i + (long)pass * count) % size);
                    float o = ring[at], v = wet[i] + o * 0.6f;
                    ring[at] = v;
                    if (pass == turns - 1) y[i] = o - v * 0.6f;
                }
            }

            Array.Copy(y, wet, count);
        }

        for (int i = 0; i < count; i++) y[i] = x[i] * (1f - amount * 0.4f) + wet[i] * amount;
        return y;
    }

    /// <summary>A plucked string. It wraps, so late notes ring into the start of a loop.</summary>
    public static void Pluck(float[] into, float at, float hertz, float volume, float bright, float seconds, Dice dice)
    {
        float period = Rate / hertz;
        int size = Math.Max(2, (int)period + 1);
        float part = Math.Min(0.92f, Math.Max(0.08f, size - period));      // Reading between two samples is what tunes the string.
        float[] ring = new float[size];
        float last = 0f;
        for (int i = 0; i < size; i++)
        {
            last += (dice.Noise() - last) * bright;
            ring[i] = last;
        }

        float keep = (float)Math.Pow(0.001, size / (double)Rate / seconds), body = 0f;
        int count = (int)(seconds * 1.1f * Rate), start = (int)(at * Rate);
        for (int i = 0; i < count; i++)
        {
            int k = i % size;
            float a = ring[k], b = ring[(k + 1) % size];
            ring[k] = (a * (1f - part) + b * part) * keep;
            body += (a - body) * 0.35f;
            into[(start + i) % into.Length] += (a * 0.7f + body * 0.5f) * volume * Rise(i / (float)Rate, 0.0015f);
        }
    }

    /// <summary>A frame drum: a skin that drops in pitch, and the ring of small rings behind it.</summary>
    private static void Daf(float[] into, float at, float hertz, float volume, float rattle, Dice dice)
    {
        Sieve sieve = default;
        double turns = 0;
        int count = (int)(0.9f * Rate), start = (int)(at * Rate);
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate;
            turns += hertz * (1f + 1.1f * Fall(t, 0.022f)) / Rate;
            sieve.Feed(dice.Noise(), 5200f, 0.6f);
            float v = Sin(turns) * Fall(t, 0.17f) + Sin(turns * 1.59) * 0.35f * Fall(t, 0.07f) + dice.Noise() * 0.5f * Fall(t, 0.004f) + sieve.Band * rattle * (Fall(t, 0.09f) * Rise(t, 0.006f));
            into[(start + i) % into.Length] += v * volume;
        }
    }

    // ---------------------------------------------------------------- Bodies and blows

    /// <summary>A boot: the heel, then the sole rolling down, then what lies under it. 'stone' rings a little, as paving does.</summary>
    private static Sound Step(int seed, float wet, float stone = 0f)
    {
        Dice dice = new Dice(Seed(seed));
        float[] x = Empty(0.34f);
        float roll = Vary(0.058f, 0.35f), deep = Vary(150f + seed, 0.22f), sand = Vary(wet > 0f ? 2600f : 1700f, 0.25f), hard = Vary(1f, 0.3f), scrape = Vary(0.03f, 0.5f), ring = Vary(1180f, 0.12f);
        float soleShare = Vary(0.22f, 0.5f);
        Sieve heel = default, grit = default, click = default;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate, u = t - roll - 0.01f * dice.Next();
            heel.Feed(dice.Noise(), deep, 0.5f);
            grit.Feed(dice.Noise(), sand + (wet > 0f ? 1500f * t : 0f), 0.9f);
            click.Feed(dice.Noise(), ring, 0.16f);
            x[i] = heel.Low * 3.2f * hard * Fall(t, 0.018f) + grit.Band * 0.32f * Fall(t, 0.022f) + (u > 0f ? grit.Band * (soleShare + 0.5f * wet) * Fall(u, scrape + 0.05f * wet) + heel.Low * 0.9f * Fall(u, 0.012f) : 0f)
                 + click.Band * 0.20f * stone * hard * (Fall(t, 0.014f) + (u > 0f ? 0.6f * Fall(u, 0.010f) : 0f));
            if (dice.Next() > 0.9985f - 0.0006f * (seed % 3)) x[i] += dice.Noise() * 0.28f * Fall(t, 0.06f);       // Single grains.
        }

        return Done(stone > 0f ? Hall(x, 0.10f, 0.7f, 0, false) : x, Vary(0.55f, 0.12f));
    }

    /// <summary>Dry stalks bending, some of them breaking.</summary>
    private static Sound Grass()
    {
        Dice dice = new Dice(Seed(53));
        float[] x = Empty(0.40f);
        float high = Vary(3300f, 0.2f), press = Vary(0.10f, 0.3f), deep = Vary(110f, 0.2f);
        Sieve blades = default, earth = default;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate, s = i / (float)x.Length;
            blades.Feed(dice.Noise(), high * (1f - 0.4f * s), 0.8f);
            earth.Feed(dice.Noise(), deep, 0.6f);
            float rub = (float)Math.Exp(-Math.Pow((t - press) / 0.055, 2)) + 0.6f * Fall(t, 0.03f);
            x[i] = blades.Band * 0.35f * rub * (0.6f + 0.4f * Sin(t * 47.0 + 3.0 * s)) + earth.Low * 2.4f * Fall(t, 0.024f);
            if (dice.Next() > 0.9982f) x[i] += dice.Noise() * 0.4f * rub;
        }

        return Done(x, Vary(0.42f, 0.15f));
    }

    /// <summary>The coat, once per step: heavy cloth passing over itself.</summary>
    private static Sound Cloth()
    {
        Dice dice = new Dice(Seed(67));
        float[] x = Empty(Vary(0.36f, 0.2f));
        float at = Vary(0.42f, 0.25f), wide = Vary(0.2f, 0.3f), tone = Vary(760f, 0.25f);
        Sieve fold = default;
        for (int i = 0; i < x.Length; i++)
        {
            float s = i / (float)x.Length, hump = (float)Math.Exp(-Math.Pow((s - at) / wide, 2));
            fold.Feed(dice.Noise(), tone * (0.7f + 0.8f * hump), 1.1f);
            x[i] = (fold.Band + 0.4f * fold.Low) * hump * hump;
        }

        return Done(x, 0.3f);
    }

    /// <summary>Air pushed aside. 'edge' adds the thin whistle of something sharp.</summary>
    private static Sound Swing(float seconds, float hertz, float weight, float edge = 0f)
    {
        int seed = (int)hertz;
        seconds = Vary(seconds, 0.14f);
        hertz = Vary(hertz, 0.13f);
        weight = Vary(weight, 0.2f);
        float top = Vary(0.42f, 0.12f), wide = Vary(0.17f, 0.18f), sweep = Vary(2.4f, 0.22f);
        Dice dice = new Dice(Seed(seed));
        float[] x = Empty(seconds);
        Sieve air = default, low = default, thin = default;
        for (int i = 0; i < x.Length; i++)
        {
            float s = i / (float)x.Length, hump = (float)Math.Exp(-Math.Pow((s - top) / wide, 2));
            air.Feed(dice.Noise(), hertz * (0.6f + sweep * hump), 0.35f);
            low.Feed(dice.Noise(), hertz * 0.32f * (0.7f + hump), 0.5f);
            thin.Feed(dice.Noise(), hertz * (1.6f + 1.9f * hump), 0.05f);
            x[i] = (air.Band + low.Band * weight * 1.6f + thin.Band * 0.16f * edge * hump) * hump;
        }

        return Done(x, Vary(0.5f, 0.1f));
    }

    private static Sound Blow(float seconds, float hertz, int seed)
    {
        Dice dice = new Dice(Seed(seed));
        seconds = Vary(seconds, 0.12f);
        hertz = Vary(hertz, 0.15f);
        float snap = Vary(1.1f, 0.55f), stuff = Vary(0.8f, 0.5f), bright = Vary(2400f, 0.40f), late = Vary(0.012f, 0.6f);
        float[] x = Empty(seconds);
        Sieve crack = default, cloth = default;
        double turns = 0;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate;
            turns += hertz * (1f + 1.8f * Fall(t, 0.025f)) / Rate;
            crack.Feed(dice.Noise(), bright, 0.6f);
            cloth.Feed(dice.Noise(), 520f, 0.8f);
            x[i] = Soft(Sin(turns) * 1.6f * Fall(t, seconds * 0.22f) + crack.Band * snap * Fall(t, late) + cloth.Band * stuff * Fall(t, 0.05f) + dice.Noise() * 0.05f * Fall(t, seconds * 0.4f));
        }

        return Done(Hall(x, 0.16f, 0.8f, 0, false), 0.85f);
    }

    /// <summary>An edge going through: a hard short start, steel answering very quietly, and the body under it.</summary>
    private static Sound Cut(float seconds, float depth)
    {
        Dice dice = new Dice(Seed(87));
        float[] x = Empty(Vary(seconds, 0.12f));
        float steel = Vary(3150f, 0.09f), tear = Vary(1900f, 0.2f), body = Vary(104f / depth, 0.12f), drag = Vary(0.045f * depth, 0.3f), ring = Vary(0.10f, 0.4f);
        Sieve rip = default, meat = default;
        double turns = 0;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate;
            turns += body * (1f + 1.3f * Fall(t, 0.02f)) / Rate;
            rip.Feed(dice.Noise(), tear * (0.55f + 0.9f * Fall(t, drag)), 0.45f);
            meat.Feed(dice.Noise(), 340f, 0.7f);
            float v = dice.Noise() * 0.9f * Fall(t, 0.0025f) + rip.Band * 1.25f * Rise(t, 0.003f) * Fall(t, drag) + meat.Band * 0.8f * Fall(t, 0.05f * depth) + Sin(turns) * 1.0f * depth * Fall(t, 0.06f * depth);
            v += (Sin(steel * t) + 0.6f * Sin(steel * 1.47 * t) + 0.4f * Sin(steel * 2.09 * t)) * 0.10f * Fall(t, ring);
            x[i] = Soft(v);
        }

        return Done(Hall(x, 0.14f, 0.8f, 0, false), 0.8f);
    }

    /// <summary>A great weight arriving: the ground gives, then small stones come down.</summary>
    private static Sound Crush()
    {
        Dice dice = new Dice(Seed(91));
        float[] x = Empty(1.5f);
        float deep = Vary(43f, 0.1f), stone = Vary(900f, 0.2f), rain = Vary(0.32f, 0.3f);
        Sieve rock = default, dust = default;
        double turns = 0;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate;
            turns += deep * (1f + 2.6f * Fall(t, 0.03f)) / Rate;
            rock.Feed(dice.Noise(), stone * (0.5f + Fall(t, 0.09f)), 0.5f);
            dust.Feed(dice.Noise(), 420f, 0.9f);
            x[i] = Soft(Sin(turns) * 2.3f * Fall(t, 0.26f) + dice.Noise() * 1.1f * Fall(t, 0.004f) + rock.Band * 1.5f * Fall(t, 0.10f)) + dust.Band * 0.22f * Rise(t, 0.05f) * Fall(t, 0.4f);
        }

        for (int k = 0; k < 26; k++)
        {
            int at = (int)((0.10f + rain * 2.6f * dice.Next() * dice.Next()) * Rate);
            float pitch = 1500f + 3200f * dice.Next(), v = 0.05f + 0.22f * dice.Next();
            for (int i = 0; i < 700 && at + i < x.Length; i++) x[at + i] += (Sin(pitch * i / (double)Rate) * 0.5f + dice.Noise() * 0.5f) * v * Fall(i / (float)Rate, 0.005f);
        }

        return Done(Hall(x, 0.24f, 1.4f, 0, false), 0.92f);
    }

    private static Sound Parry()
    {
        Dice dice = new Dice(Seed(77));
        float[] x = Empty(1.2f);
        float whole = Vary(1f, 0.07f), ringing = Vary(0.30f, 0.25f);
        float[] parts = { 1870f, 2790f, 3420f, 4610f, 6230f }, loud = new float[5];
        for (int k = 0; k < parts.Length; k++)
        {
            parts[k] *= whole * Vary(1f, 0.02f);
            loud[k] = Vary(0.35f / (1f + k * 0.4f), 0.45f);
        }

        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate, v = dice.Noise() * 0.7f * Fall(t, 0.004f);
            for (int k = 0; k < parts.Length; k++) v += Sin(parts[k] * t) * Fall(t, ringing / (1f + k * 0.7f)) * loud[k];
            x[i] = v + Sin(130f * t) * 0.6f * Fall(t, 0.05f);
        }

        return Done(Hall(x, 0.25f, 1.1f, 0, false), 0.6f);
    }

    /// <summary>The breath a fighter draws before a heavy blow. It tells you to move.</summary>
    private static Sound Tell()
    {
        Dice dice = new Dice(Seed(19));
        float[] x = Empty(Vary(0.7f, 0.1f));
        float low = Vary(52f, 0.16f), open = Vary(900f, 0.25f), rough = Vary(5f, 0.3f);
        Sieve throat = default;
        double turns = 0;
        for (int i = 0; i < x.Length; i++)
        {
            float s = i / (float)x.Length;
            turns += (low + 40f * s) / Rate;
            throat.Feed(dice.Noise() * 0.6f + Soft(Sin(turns) * rough), 260f + open * s, 0.25f);
            x[i] = throat.Band * s * s * (1f - (float)Math.Pow(s, 14));
        }

        return Done(Hall(x, 0.2f, 0.9f, 0, false), 0.5f);
    }

    // ---------------------------------------------------------------- Lamps and beings

    private static Sound Kindle()
    {
        Dice dice = new Dice(Seed(5));
        float[] x = Empty(3.2f);
        Sieve flame = default;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate, catching = (float)Math.Exp(-Math.Pow((t - 0.34) / 0.13, 2));
            flame.Feed(dice.Noise(), 240f + 1900f * catching + 120f * Sin(t * 7.0), 0.4f);
            x[i] = flame.Band * (0.25f * Rise(t, 0.2f) * Fall(t, 1.4f) + 1.3f * catching) + (dice.Next() > 0.9993f ? dice.Noise() * 1.2f * Fall(t, 1.6f) : 0f);
        }

        Pluck(x, 0.36f, 293.66f, 0.7f, 0.5f, 2.6f, dice);
        Pluck(x, 0.50f, 440f, 0.55f, 0.5f, 2.4f, dice);
        Pluck(x, 0.66f, 587.33f, 0.45f, 0.5f, 2.2f, dice);
        return Done(Hall(x, 0.35f, 1.8f, 0, false), 0.7f);
    }

    /// <summary>A district breathes again: low light first, then height.</summary>
    private static Sound Revive()
    {
        float[] x = Empty(7f);
        float[] chord = { 73.416f, 110f, 146.83f, 220f, 293.66f, 369.99f, 440f, 587.33f };
        for (int k = 0; k < chord.Length; k++)
        {
            double turns = 0, second = 0;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate, own = t - k * 0.32f;
                if (own <= 0f) continue;
                turns += chord[k] / Rate;
                second += chord[k] * 1.004 / Rate;
                x[i] += (Sin(turns) + Sin(second) * 0.8f + Sin(turns * 2) * 0.25f) * Rise(own, 0.9f) * Fall(own, 2.6f) / (1f + k * 0.22f);
            }
        }

        Dice dice = new Dice(31);
        for (int k = 0; k < 9; k++) Pluck(x, 1.2f + k * 0.17f, chord[2 + k % 6] * 2f, 0.6f, 0.6f, 2.4f, dice);
        return Done(Hall(x, 0.5f, 2.6f, 0, false), 0.75f, false, Hall(x, 0.5f, 2.6f, 1, false));
    }

    private static Sound Change(float size)
    {
        Dice dice = new Dice(63);
        float[] x = Empty(1.3f * size);
        Sieve air = default;
        double turns = 0;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate, s = i / (float)x.Length, before = 0.38f * size, own = t - before;
            turns += (own < 0f ? 38f + 120f * (t / before) * (t / before) : 46f + 70f * Fall(own, 0.08f)) / Rate;
            air.Feed(dice.Noise(), own < 0f ? 300f + 2600f * t / before : 500f + 1800f * Fall(own, 0.2f), 0.3f);
            float shape = own < 0f ? (t / before) * (t / before) : Fall(own, 0.32f * size);
            x[i] = Soft((Sin(turns) * 1.3f + air.Band * 0.8f) * shape * 1.6f) * (1f - s * s * s);
        }

        return Done(Hall(x, 0.3f, 1.5f, 0, false), 0.85f);
    }

    private static Sound Revert()
    {
        Dice dice = new Dice(64);
        float[] x = Empty(0.8f);
        Sieve air = default;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate;
            air.Feed(dice.Noise(), 2200f * Fall(t, 0.22f) + 120f, 0.3f);
            x[i] = air.Band * Rise(t, 0.02f) * Fall(t, 0.22f) + Sin(90.0 * t) * 0.5f * Fall(t, 0.15f);
        }

        return Done(x, 0.5f);
    }

    private static Sound Tick(float hertz, float seconds)
    {
        Dice dice = new Dice(Seed((int)hertz));
        float[] x = Empty(Math.Max(0.06f, seconds * 1.6f));
        hertz = Vary(hertz, 0.035f);
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate;
            x[i] = (Sin(hertz * t) + Sin(hertz * 2.76 * t) * 0.4f) * Fall(t, seconds * 0.3f) + dice.Noise() * 0.5f * Fall(t, 0.002f);
        }

        return Done(x, 0.3f);
    }

    private static Sound Beat()
    {
        float[] x = Empty(1f);
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate, u = t - 0.24f;
            x[i] = Sin(58.0 * t) * Fall(t, 0.07f) + (u > 0f ? Sin(50.0 * u) * 0.7f * Fall(u, 0.08f) : 0f);
        }

        return Done(x, 0.7f, true);
    }

    private static Sound Hum(float hertz)
    {
        float[] x = Empty(2f);
        float whole = (float)Math.Round(hertz * 2f) / 2f;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate;
            x[i] = (Sin(whole * t) + Sin((whole + 0.5f) * t) + 0.3f * Sin(whole * 3 * t)) * (0.8f + 0.2f * Sin(t * 0.5));
        }

        return Done(x, 0.25f, true);
    }

    // ---------------------------------------------------------------- Weather

    private static Sound Rain()
    {
        Dice dice = new Dice(101);
        float[] x = Empty(7f), y = Empty(7f);
        Sieve a = default, b = default, low = default;
        for (int i = 0; i < x.Length; i++)
        {
            float n = dice.Noise();
            a.Feed(n, 5200f, 1.1f);
            b.Feed(dice.Noise(), 4700f, 1.1f);
            low.Feed(n, 420f, 0.9f);
            x[i] = a.Band * 0.6f + low.Band * 0.5f;
            y[i] = b.Band * 0.6f + low.Band * 0.5f;
        }

        for (int k = 0; k < 420; k++)
        {
            float[] side = k % 2 == 0 ? x : y;
            int at = (int)(dice.Next() * (x.Length - 1200));
            float pitch = 1400f + 2600f * dice.Next(), v = 0.15f + 0.5f * dice.Next();
            for (int i = 0; i < 1000; i++) side[at + i] += Sin((pitch + i * 0.9f) * i / (double)Rate) * v * Fall(i / (float)Rate, 0.006f);
        }

        return Done(Seamless(x, 1f), 0.4f, true, Seamless(y, 1f));
    }

    private static Sound Wind()
    {
        float[][] ears = { Empty(15f), Empty(15f) };
        for (int e = 0; e < 2; e++)
        {
            Dice dice = new Dice(201 + e * 7);
            Sieve body = default, whistle = default;
            for (int i = 0; i < ears[e].Length; i++)
            {
                float t = i / (float)Rate, gust = 0.5f + 0.28f * Sin(t * 0.071 + e * 0.1) + 0.22f * Sin(t * 0.173 + 0.4);
                body.Feed(dice.Noise(), 130f + 420f * gust * gust, 0.5f);
                whistle.Feed(dice.Noise(), 610f + 260f * gust, 0.06f);
                ears[e][i] = body.Low * 0.8f * (0.3f + gust) + whistle.Band * 0.045f * gust * gust;
            }
        }

        return Done(Seamless(ears[0], 3f), 0.35f, true, Seamless(ears[1], 3f));
    }

    private static Sound Fire()
    {
        Dice dice = new Dice(301);
        float[] x = Empty(6f);
        Sieve body = default;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate;
            body.Feed(dice.Noise(), 260f + 90f * Sin(t * 3.1) + 60f * Sin(t * 7.3), 0.7f);
            x[i] = body.Low * 0.7f;
        }

        for (int k = 0; k < 90; k++)
        {
            int at = (int)(dice.Next() * (x.Length - 900));
            float v = 0.2f + 0.9f * dice.Next() * dice.Next();
            for (int i = 0; i < 800; i++) x[at + i] += dice.Noise() * v * Fall(i / (float)Rate, 0.0022f);
        }

        return Done(Seamless(x, 1f), 0.3f, true);
    }

    private static Sound Thunder()
    {
        Dice dice = new Dice(Seed(401));
        float[] x = Empty(6f);
        Sieve low = default, crack = default;
        float roll = 0f;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate;
            if (i % 1600 == 0) roll = 0.3f + 0.7f * dice.Next();
            low.Feed(dice.Noise(), 60f + 90f * Fall(t, 0.8f), 0.6f);
            crack.Feed(dice.Noise(), 1500f, 0.7f);
            x[i] = low.Low * 4f * roll * Rise(t, 0.05f) * Fall(t, 1.9f) + crack.Band * Fall(t, 0.16f) * roll;
        }

        return Done(Hall(x, 0.5f, 2.4f, 0, false), 0.8f, false, Hall(x, 0.5f, 2.4f, 1, false));
    }

    // ---------------------------------------------------------------- Music

    // Steps in cents above D. The second is neutral, between the keys of a piano: the colour of Shur.
    private static readonly float[] Shur = { 0f, 150f, 300f, 500f, 700f, 800f, 1000f, 1200f, 1350f, 1500f };
    // Chahargah: tense, made for thresholds and kings.
    private static readonly float[] Chahargah = { 0f, 140f, 390f, 500f, 700f, 840f, 1090f, 1200f, 1340f, 1590f };

    private static float Note(float[] mode, int step, float root)
    {
        int octave = 0;
        while (step < 0) { step += 7; octave--; }
        while (step > 9) { step -= 7; octave++; }
        return root * (float)Math.Pow(2.0, octave + mode[step] / 1200.0);
    }

    private static void Drone(float[] left, float[] right, float hertz, float volume, int seed)
    {
        double seconds = left.Length / (double)Rate;
        double Whole(double f) => Math.Round(f * seconds) / seconds;      // Whole turns, so the loop closes.
        for (int k = 1; k <= 7; k++)
        {
            double a = Whole(hertz * k), b = Whole(hertz * k * 1.0031), slow = Math.Round(seconds / (9.0 + k * 2.3)) / seconds;
            float v = volume / (float)Math.Pow(k, 1.25);
            for (int i = 0; i < left.Length; i++)
            {
                double t = i / (double)Rate;
                float swell = 0.65f + 0.35f * Sin(t * slow + k * 0.21 + seed * 0.13);
                float s = Sin(a * t), u = Sin(b * t + 0.3);
                left[i] += (s + u * 0.5f) * v * swell;
                right[i] += (s * 0.5f + u) * v * swell;
            }
        }
    }

    /// <summary>The city at night: one drone, a few strings, much silence.</summary>
    private static Sound City()
    {
        const float Length = 64f;
        Dice dice = new Dice(7);
        float[] strings = Empty(Length), left = Empty(Length), right = Empty(Length);
        int step = 4;
        float at = 1.5f;
        while (at < Length - 3f)
        {
            int notes = 2 + (int)(dice.Next() * 4f);
            for (int k = 0; k < notes && at < Length - 1f; k++)
            {
                step += dice.Next() < 0.55f ? -1 : dice.Next() < 0.7f ? 1 : 2;
                if (step < 0) step = 2;
                if (step > 9) step = 7;
                float hertz = Note(Shur, step, 146.83f), v = 0.5f + 0.4f * dice.Next();
                Pluck(strings, at, hertz, v, 0.42f, 3.4f, dice);
                if (dice.Next() < 0.30f) for (int r = 1; r < 6; r++) Pluck(strings, at + r * 0.085f, hertz, v * (0.75f - r * 0.08f), 0.38f, 1.6f, dice);      // A tremolo, as on a santur.
                if (dice.Next() < 0.25f) Pluck(strings, at + 0.02f, hertz * 0.5f, v * 0.8f, 0.3f, 4f, dice);
                at += 0.42f + 0.42f * (int)(dice.Next() * 3f);
            }

            at += 3.2f + 3.6f * dice.Next();
        }

        Drone(left, right, 36.708f, 0.20f, 1);
        Drone(left, right, 55.0f, 0.10f, 5);
        float[] a = Hall(strings, 0.62f, 3.2f, 0, true), b = Hall(strings, 0.62f, 3.2f, 1, true);
        for (int i = 0; i < left.Length; i++) { left[i] = left[i] * 0.55f + a[i] * 0.5f; right[i] = right[i] * 0.55f + b[i] * 0.5f; }
        return Done(left, 0.5f, true, right);
    }

    /// <summary>Under the palace: voices without mouths.</summary>
    private static Sound Palace()
    {
        const float Length = 40f;
        float[] left = Empty(Length), right = Empty(Length);
        Drone(left, right, 32.703f, 0.30f, 2);
        float[] roots = { 130.81f, 139.4f, 163.9f, 196f, 130.81f };
        for (int k = 0; k < roots.Length; k++)
        {
            Dice dice = new Dice(500 + k);
            Sieve a = default, b = default;
            double[] turn = new double[5];
            int start = (int)(k * 8f * Rate), count = (int)(11f * Rate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate, s = i / (float)count, voice = 0f;
                for (int v = 0; v < 5; v++)
                {
                    turn[v] += roots[k] * (1.0 + (v - 2) * 0.0042 + 0.004 * Math.Sin(t * (4.1 + v * 0.37) * 2 * Math.PI) * Math.Min(1.0, t / 2.0)) * (v == 4 ? 0.5 : 1.0) / Rate;
                    double saw = turn[v] - Math.Floor(turn[v]);
                    voice += (float)(saw * 2 - 1) * 0.2f;
                }

                a.Feed(voice + dice.Noise() * 0.03f, 520f, 0.16f);
                b.Feed(voice, 940f, 0.12f);
                float shape = (float)Math.Pow(Math.Sin(Math.PI * s), 1.4), o = (a.Band * 0.8f + b.Band * 0.45f) * shape;
                int to = (start + i) % left.Length;
                left[to] += o * (0.7f - 0.1f * (k % 3));
                right[to] += o * (0.5f + 0.1f * (k % 3));
            }
        }

        return Done(Hall(left, 0.6f, 3.6f, 0, true), 0.5f, true, Hall(right, 0.6f, 3.6f, 1, true));
    }

    /// <summary>A fight: frame drums in six, a low string that will not let go, a call and its answer.</summary>
    private static Sound Drums(float tempo, float root, int seed)
    {
        float beat = 60f / tempo / 2f;                   // Eighths.
        const int Bars = 16;
        float length = beat * 12f * Bars;
        Dice dice = new Dice(seed);
        float[] drums = Empty(length), strings = Empty(length), left = Empty(length), right = Empty(length);
        int[] deep = { 0, 3, 6, 8 }, edge = { 2, 4, 5, 9, 10, 11 };
        for (int bar = 0; bar < Bars; bar++)
        {
            float at = bar * 12f * beat;
            bool full = bar % 8 >= 2;
            foreach (int k in deep) Daf(drums, at + k * beat, k == 0 ? 62f : 74f, k == 0 ? 1.1f : 0.8f, 0.10f, dice);
            if (full) foreach (int k in edge) if (dice.Next() < 0.85f) Daf(drums, at + k * beat + 0.006f * dice.Next(), 190f, 0.30f + 0.15f * dice.Next(), 0.55f, dice);
            if (bar % 8 == 7) for (int r = 0; r < 12; r++) Daf(drums, at + (9f + r * 0.25f) * beat, 96f + r * 6f, 0.25f + r * 0.05f, 0.4f, dice);
            int[] low = { 0, 0, 1, 0, 0, 0, 3, 1 };
            for (int k = 0; k < 12; k += k % 3 == 0 ? 2 : 1) Pluck(strings, at + k * beat, Note(Chahargah, low[bar % 8], root * 2f), 0.8f, 0.55f, 0.5f, dice);
            if (bar % 4 >= 2)
            {
                int[] call = { 7, 8, 7, 6, 4, 5, 4, 3 };
                for (int k = 0; k < 8; k++) Pluck(strings, at + k * 1.5f * beat, Note(Chahargah, call[(k + bar) % 8] - (bar % 8 > 4 ? 0 : 2), root * 4f), 0.55f, 0.7f, 1.2f, dice);
            }
        }

        Drone(left, right, root, 0.25f, seed);
        float[] a = Hall(strings, 0.35f, 1.6f, 0, true), b = Hall(strings, 0.35f, 1.6f, 1, true), c = Hall(drums, 0.22f, 1.2f, 0, true), d = Hall(drums, 0.22f, 1.2f, 1, true);
        for (int i = 0; i < left.Length; i++)
        {
            left[i] = Soft(left[i] * 0.45f + a[i] * 0.55f + c[i] * 0.75f);
            right[i] = Soft(right[i] * 0.45f + b[i] * 0.55f + d[i] * 0.75f);
        }

        return Done(left, 0.7f, true, right);
    }

    /// <summary>An old song through an old speaker.</summary>
    private static Sound Radio()
    {
        const float Length = 28.8f;
        Dice dice = new Dice(88);
        float[] x = Empty(Length);
        int[] song = { 4, 5, 4, 3, 2, 3, 1, 0, 2, 3, 4, 4, 5, 7, 6, 4 };
        for (int k = 0; k < 48; k++)
        {
            float at = k * 0.6f;
            Pluck(x, at, Note(Shur, song[k % 16], 293.66f), 0.7f, 0.6f, 1.1f, dice);
            if (k % 2 == 0) Pluck(x, at, Note(Shur, k % 8 < 4 ? 0 : 3, 73.416f), 0.9f, 0.3f, 0.8f, dice);
            if (k % 4 != 3) Daf(x, at + 0.3f, 170f, 0.25f, 0.5f, dice);
        }

        Sieve box = default;
        for (int i = 0; i < x.Length; i++)
        {
            box.Feed(Soft(x[i] * 1.6f) + dice.Noise() * 0.012f, 1300f, 0.9f);
            x[i] = box.Band;
        }

        return Done(x, 0.4f, true);
    }
}
