using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// F10. Every power and sign at every rank, free, as often as wanted, while the game goes on. Also dummies to hit, slow motion, the
/// time of day, and a walk through everything by itself. Nothing done here is counted: ranks earned by playing stay as they were.
/// </summary>
public sealed class DeveloperMode : MonoBehaviour
{
    private static readonly string[] Ids = { "human", "flicker", "kitewright", "reefbound", "palimpsest", "tollwarden", "stillheron", "orrery", "oldnight", "WD", "AS", "DDS", "WWS", "ADA", "SASD", "WASD" };
    private static readonly string[] Titles = { "Arc Lamp", "Flicker", "Kitewright", "Reefbound", "Palimpsest", "Tollwarden", "Stillheron", "Orrery", "Old Night" };
    private const int Beings = 9;

    /// <summary>While it is open E and Q belong to it.</summary>
    public static bool On { get; private set; }

    private ActionPlayerController player;
    private GuestAbilityController powers;
    private Transform canvas;
    private Text list, about;
    private int chosen = 1, rank = 5;
    private bool slowly, parade;
    private readonly List<GameObject> dummies = new List<GameObject>();
    private Coroutine show;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => On = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin() => new GameObject("Developer Mode").AddComponent<DeveloperMode>();

    private void Update()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null) return;
        if (keys.f10Key.wasPressedThisFrame) Toggle();
        if (!On || player == null || powers == null || Time.timeScale <= 0f || player.InputBlocked) return;

        bool dirty = false;
        if (keys.downArrowKey.wasPressedThisFrame) { chosen = (chosen + 1) % Ids.Length; dirty = true; }
        if (keys.upArrowKey.wasPressedThisFrame) { chosen = (chosen + Ids.Length - 1) % Ids.Length; dirty = true; }
        if (keys.rightArrowKey.wasPressedThisFrame) { SetRank(rank % PowerMastery.Highest + 1); dirty = true; }
        if (keys.leftArrowKey.wasPressedThisFrame) { SetRank((rank + PowerMastery.Highest - 2) % PowerMastery.Highest + 1); dirty = true; }
        if (keys.eKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame) powers.TestCast(Ids[chosen], false, rank);
        if (keys.qKey.wasPressedThisFrame) powers.TestCast(Ids[chosen], true, rank);
        if (keys.digit1Key.wasPressedThisFrame) Dummies();
        if (keys.digit2Key.wasPressedThisFrame) { slowly = !slowly; Time.timeScale = slowly ? 0.25f : 1f; dirty = true; }
        if (keys.digit3Key.wasPressedThisFrame) CityClock.SetHour(CityClock.Hour + 3f);
        if (keys.digit4Key.wasPressedThisFrame) { Parade(); dirty = true; }
        if (keys.digit5Key.wasPressedThisFrame) player.Heal(9999f);
        if (dirty) Write();
    }

    private void SetRank(int value)
    {
        rank = value;
        PowerMastery.Forced = value;
    }

    public void Toggle()
    {
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (player != null && powers == null) powers = player.GetComponent<GuestAbilityController>();
        if (player == null || powers == null) return;

        On = !On;
        if (canvas == null) Build();
        canvas.gameObject.SetActive(On);
        PowerMastery.Forced = On ? rank : 0;
        player.GrantInvulnerability(On ? 99999f : 0.1f);
        if (On)
        {
            Write();
            return;
        }

        if (slowly) Time.timeScale = 1f;
        slowly = false;
        if (parade) Parade();
        Clear();
    }

    private void Build()
    {
        canvas = UITheme.MakeCanvas(transform, "Developer", 95, false);
        Image plate = UITheme.Card(canvas, UITheme.InkSolid);
        UITheme.Pin(plate, new Vector2(0f, 0.5f), new Vector2(30f, 70f), new Vector2(350f, 660f));
        Text head = UITheme.Label(plate.transform, "Developer", 24, UITheme.Gold);
        UITheme.At(head, 0f, 300f, 310f, 34f);
        list = UITheme.Label(plate.transform, string.Empty, 16, UITheme.White, TextAnchor.UpperLeft);
        UITheme.At(list, 0f, 80f, 310f, 390f);
        about = UITheme.Label(plate.transform, string.Empty, 15, UITheme.Muted, TextAnchor.UpperLeft);
        UITheme.At(about, 0f, -225f, 310f, 180f);
        list.supportRichText = about.supportRichText = true;
    }

    private string Title(int i) => i < Beings ? Titles[i] : string.Join(" ", Ids[i].ToCharArray()) + "   " + powers.NameOf(Ids[i], false);

    private void Write()
    {
        System.Text.StringBuilder text = new System.Text.StringBuilder();
        for (int i = 0; i < Ids.Length; i++) text.Append(i == chosen ? "<color=#ffe2a0>>  " : "<color=#a89a86>    ").Append(Title(i)).Append("</color>\n");
        list.text = text.ToString();
        string id = Ids[chosen];
        about.text = "<color=#ffe2a0>Rank " + rank + " of " + PowerMastery.Highest + "</color>     left / right\n" +
                     "E  " + powers.NameOf(id, false) + (chosen < Beings ? "\nQ  " + powers.NameOf(id, true) : string.Empty) + "\n\n" +
                     "1 dummies    2 slow" + (slowly ? " (on)" : string.Empty) + "    3 later\n4 show everything" + (parade ? " (on)" : string.Empty) + "    5 heal\nF10 closes";
    }

    /// <summary>Three that can take a lot and do not move from the spot they are knocked to for long.</summary>
    private void Dummies()
    {
        bool had = dummies.Exists(d => d != null);
        Clear();
        if (had) return;

        for (int i = -1; i <= 1; i++)
        {
            Vector3 spot = player.transform.position + player.transform.forward * (7f - Mathf.Abs(i)) + player.transform.right * (i * 2.6f);
            dummies.Add(EnemyRoster.Spawn(EnemyRoster.Find("latch_raider").Scaled(500f), CitizenAndNPCSpawner.Floor(spot) + Vector3.up * 0.1f));
        }
    }

    private void Clear()
    {
        foreach (GameObject dummy in dummies) if (dummy != null) Destroy(dummy);
        dummies.Clear();
    }

    private void Parade()
    {
        parade = !parade;
        if (show != null) StopCoroutine(show);
        show = parade ? StartCoroutine(All()) : null;
    }

    /// <summary>One after another, at the rank that is set.</summary>
    private IEnumerator All()
    {
        for (int i = 0; i < Ids.Length; i++)
        {
            chosen = i;
            Write();
            powers.TestCast(Ids[i], false, rank);
            yield return new WaitForSeconds(2.2f);
            if (i >= Beings) continue;

            powers.TestCast(Ids[i], true, rank);
            yield return new WaitForSeconds(3.4f);
        }

        parade = false;
        show = null;
        Write();
    }
}
