using System.Collections.Generic;
using System.Text;

/// <summary>
/// Unity 7 writes Persian properly by itself, so there this hands the text on as it is. Older editors draw letters one by one from the
/// left: for them it joins Persian letters the way they are written and turns each line round,
/// so that a window can show a sentence that can be read.
/// </summary>
public static class PersianText
{
#if UNITY_7000_0_OR_NEWER
    public static bool ByHand = false;
#else
    public static bool ByHand = true;
#endif

    // Alone, at the end, at the start, in the middle. Letters without the last two only join to the one before them.
    private static readonly Dictionary<char, string> Forms = new Dictionary<char, string>
    {
        { '\u0621', "\uFE80" }, { '\u0622', "\uFE81\uFE82" }, { '\u0623', "\uFE83\uFE84" }, { '\u0624', "\uFE85\uFE86" }, { '\u0625', "\uFE87\uFE88" }, { '\u0626', "\uFE89\uFE8A\uFE8B\uFE8C" },
        { '\u0627', "\uFE8D\uFE8E" }, { '\u0628', "\uFE8F\uFE90\uFE91\uFE92" }, { '\u0629', "\uFE93\uFE94" }, { '\u062A', "\uFE95\uFE96\uFE97\uFE98" }, { '\u062B', "\uFE99\uFE9A\uFE9B\uFE9C" },
        { '\u062C', "\uFE9D\uFE9E\uFE9F\uFEA0" }, { '\u062D', "\uFEA1\uFEA2\uFEA3\uFEA4" }, { '\u062E', "\uFEA5\uFEA6\uFEA7\uFEA8" }, { '\u062F', "\uFEA9\uFEAA" }, { '\u0630', "\uFEAB\uFEAC" },
        { '\u0631', "\uFEAD\uFEAE" }, { '\u0632', "\uFEAF\uFEB0" }, { '\u0633', "\uFEB1\uFEB2\uFEB3\uFEB4" }, { '\u0634', "\uFEB5\uFEB6\uFEB7\uFEB8" }, { '\u0635', "\uFEB9\uFEBA\uFEBB\uFEBC" },
        { '\u0636', "\uFEBD\uFEBE\uFEBF\uFEC0" }, { '\u0637', "\uFEC1\uFEC2\uFEC3\uFEC4" }, { '\u0638', "\uFEC5\uFEC6\uFEC7\uFEC8" }, { '\u0639', "\uFEC9\uFECA\uFECB\uFECC" }, { '\u063A', "\uFECD\uFECE\uFECF\uFED0" },
        { '\u0641', "\uFED1\uFED2\uFED3\uFED4" }, { '\u0642', "\uFED5\uFED6\uFED7\uFED8" }, { '\u0643', "\uFED9\uFEDA\uFEDB\uFEDC" }, { '\u0644', "\uFEDD\uFEDE\uFEDF\uFEE0" }, { '\u0645', "\uFEE1\uFEE2\uFEE3\uFEE4" },
        { '\u0646', "\uFEE5\uFEE6\uFEE7\uFEE8" }, { '\u0647', "\uFEE9\uFEEA\uFEEB\uFEEC" }, { '\u0648', "\uFEED\uFEEE" }, { '\u064A', "\uFEF1\uFEF2\uFEF3\uFEF4" }, { '\u067E', "\uFB56\uFB57\uFB58\uFB59" },
        { '\u0686', "\uFB7A\uFB7B\uFB7C\uFB7D" }, { '\u0698', "\uFB8A\uFB8B" }, { '\u06A9', "\uFB8E\uFB8F\uFB90\uFB91" }, { '\u06AF', "\uFB92\uFB93\uFB94\uFB95" }, { '\u06CC', "\uFBFC\uFBFD\uFBFE\uFBFF" },
        { '\u06C0', "\uFBA4\uFBA5" }, { '\u0640', "\u0640\u0640\u0640\u0640" }
    };

    private static bool Mark(char c) => c >= '\u064B' && c <= '\u0655' || c == '\u0670';
    private static bool Digit(char c) => c >= '0' && c <= '9' || c >= '\u06F0' && c <= '\u06F9' || c >= '\u0660' && c <= '\u0669';
    private static bool Latin(char c) => c < '\u0250' && char.IsLetter(c);

    /// <summary>One word or line, joined and turned round.</summary>
    public static string Line(string text)
    {
        if (!ByHand) return "\u200F" + text + "\u200F";        // So that a full stop stands at the left end, where a Persian sentence stops.
        List<string> shown = new List<string>();
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\u200C') continue;                 // The half space only keeps two letters apart.
            if (Mark(c))
            {
                if (shown.Count > 0) shown[shown.Count - 1] = c + shown[shown.Count - 1];       // Drawn from the left, a mark comes before the letter it sits on.
                continue;
            }

            if (Digit(c) || Latin(c))
            {
                int from = i;
                while (i + 1 < text.Length && (Digit(text[i + 1]) || Latin(text[i + 1]))) i++;
                shown.Add(text.Substring(from, i - from + 1));
                continue;
            }

            if (!Forms.TryGetValue(c, out string forms))
            {
                shown.Add((c == '(' ? ')' : c == ')' ? '(' : c == '\u00AB' ? '\u00BB' : c == '\u00BB' ? '\u00AB' : c).ToString());
                continue;
            }

            bool before = Joins(text, i, -1), after = forms.Length == 4 && Joins(text, i, 1);
            int next = Step(text, i, 1);
            if (c == '\u0644' && next >= 0 && (text[next] == '\u0627' || text[next] == '\u0622'))
            {
                shown.Add((text[next] == '\u0627' ? before ? '\uFEFC' : '\uFEFB' : before ? '\uFEF6' : '\uFEF5').ToString());
                i = next;
                continue;
            }

            int form = before && after ? 3 : after ? 2 : before ? 1 : 0;
            shown.Add(forms[form < forms.Length ? form : 0].ToString());
        }

        StringBuilder turned = new StringBuilder();
        for (int i = shown.Count - 1; i >= 0; i--) turned.Append(shown[i]);
        return turned.ToString();
    }

    private static int Step(string text, int from, int way)
    {
        int i = from + way;
        while (i >= 0 && i < text.Length && Mark(text[i])) i += way;
        return i >= 0 && i < text.Length ? i : -1;
    }

    private static bool Joins(string text, int at, int way)
    {
        int other = Step(text, at, way);
        if (other < 0 || !Forms.TryGetValue(text[other], out string forms)) return false;
        return way > 0 ? forms.Length >= 2 : forms.Length == 4;
    }

    /// <summary>A paragraph: broken into lines while it still reads the right way, then every line turned round.</summary>
    public static string Wrap(string text, float width, System.Func<string, float> measure)
    {
        if (!ByHand) return "\u200F" + text + "\u200F";        // So that a full stop stands at the left end, where a Persian sentence stops.
        StringBuilder all = new StringBuilder();
        string line = string.Empty;
        foreach (string word in text.Split(' '))
        {
            string longer = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && measure(Line(longer)) > width)
            {
                all.Append(Line(line)).Append('\n');
                line = word;
            }
            else line = longer;
        }

        return all.Append(Line(line)).ToString();
    }
}
