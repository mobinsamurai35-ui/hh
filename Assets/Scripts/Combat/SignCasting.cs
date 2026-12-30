using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Signs: hold X, write a short word with W A S D, let go to speak it. The hero stands still while writing,
/// so every sign is a risk. Anyone can write two or three; four-letter words belong to the Shinobi.
/// </summary>
public sealed partial class GuestAbilityController
{
    public sealed class SignInfo
    {
        public string Word;       // W = Crown, A = Veil, S = Root, D = Hook.
        public string Name;
        public string Effect;
        public int Depth;
        internal Ability Spell;
    }

    private const float SignTimeout = 3f;

    private readonly List<SignInfo> signs = new List<SignInfo>();
    private readonly Dictionary<string, float> signReadyAt = new Dictionary<string, float>();
    private readonly List<object> signMarks = new List<object>();
    private string writing = string.Empty;
    private float writingSince;
    private bool isWriting;

    public event Action<string, SignInfo> SignChanged;   // (letters so far, the sign they spell or null)

    public IReadOnlyList<SignInfo> Signs => signs;

    public static string LetterName(char letter)
    {
        switch (letter)
        {
            case 'W': return "Crown";
            case 'A': return "Veil";
            case 'S': return "Root";
            default: return "Hook";
        }
    }

    private void BuildSigns()
    {
        Color ink = FightStyles.Get(StyleId.Signhand).Color;

        Ability needle = New("Black Needle", AbilityType.Shot, ink, 24f, 1.2f, 9f);
        needle.Speed = 42f;
        needle.Pierce = 2;
        needle.Style = UIFormStyles.For("oldnight");
        Sign("WD", "A needle that goes through two bodies", 0, needle);

        Ability veil = New("Soot Veil", AbilityType.Shield, ink, 0f, 14f, 16f);
        veil.Duration = 5f;
        veil.Style = UIFormStyles.For("oldnight");
        Sign("AS", "A shell that soaks up 60 damage", 0, veil);

        Ability coil = New("Binding Coil", AbilityType.Chain, ink, 14f, 6f, 15f);
        coil.Count = 5;
        coil.Slow = 0.3f;
        coil.SlowTime = 3f;
        coil.Style = UIFormStyles.For("kitewright");
        Sign("DDS", "Ties up to five enemies together", 1, coil);

        Ability lamp = New("Falling Lamp", AbilityType.Shot, ink, 46f, 7f, 18f);
        lamp.Gravity = 18f;
        lamp.Speed = 18f;
        lamp.Splash = 4f;
        lamp.Style = UIFormStyles.For("flicker");
        Sign("WWS", "Drops a burning lamp on the target", 1, lamp);

        Ability twin = New("Hollow Twin", AbilityType.Clones, ink, 9f, 16f, 20f);
        twin.Count = 2;
        twin.Duration = 6f;
        twin.Style = UIFormStyles.For("oldnight");
        Sign("ADA", "Two shadows fight beside you", 2, twin);

        Ability horizon = New("Event Horizon", AbilityType.Dome, ink, 9f, 22f, 28f);
        horizon.Radius = 7f;
        horizon.Duration = 5f;
        horizon.Slow = 0.2f;
        horizon.SlowTime = 1f;
        horizon.Style = UIFormStyles.For("orrery");
        Sign("SASD", "Nothing inside it moves fast", 3, horizon);

        Ability ninefold = New("Ninefold Night", AbilityType.Area, ink, 95f, 30f, 40f);
        ninefold.Radius = 11f;
        ninefold.Style = UIFormStyles.For("oldnight");
        Sign("WASD", "Puts out every light nearby, theirs first", 4, ninefold);
    }

    private void Sign(string word, string effect, int depth, Ability spell)
    {
        signs.Add(new SignInfo { Word = word, Name = spell.Name, Effect = effect, Depth = depth, Spell = spell });
    }

    /// <summary>True when the hero is deep enough, and a Shinobi if the word has four letters.</summary>
    public bool Knows(SignInfo sign)
    {
        int depth = MassProgression.Instance != null ? MassProgression.Instance.Depth : 0;
        bool signhand = BodySystem.Instance != null && (BodySystem.Instance.Style.Id == StyleId.Signhand ||
                                                     BodySystem.Instance.Mods.Has(BodyPerk.FourSigns));
        return depth >= sign.Depth && (sign.Word.Length < 4 || signhand);
    }

    /// <returns>True while X owns the keyboard, so no other ability starts.</returns>
    private bool TickSigns(Keyboard keys)
    {
        if (!isWriting)
        {
            if (!keys.xKey.wasPressedThisFrame) return false;

            isWriting = true;
            writing = string.Empty;
            writingSince = Time.time;
            player.HoldStill = true;
            SignChanged?.Invoke(writing, null);
            return true;
        }

        if (keys.wKey.wasPressedThisFrame) Write('W');
        else if (keys.aKey.wasPressedThisFrame) Write('A');
        else if (keys.sKey.wasPressedThisFrame) Write('S');
        else if (keys.dKey.wasPressedThisFrame) Write('D');

        if (keys.xKey.isPressed && Time.time - writingSince < SignTimeout) return true;

        SignInfo spoken = signs.Find(s => s.Word == writing);
        bool empty = writing.Length == 0;
        StopWriting();
        if (spoken != null) Speak(spoken);
        else if (!empty) AbilityFailed?.Invoke("The sign falls apart");
        return true;
    }

    private void Write(char letter)
    {
        if (writing.Length >= 4) return;

        writing += letter;
        writingSince = Time.time;
        float angle = (writing.Length - 2.5f) * 32f;
        Vector3 at = transform.position + Vector3.up * (body.height * 0.75f) +
                     Quaternion.Euler(0f, angle, 0f) * transform.forward * (body.radius + 0.9f);
        SignInfo spelled = signs.Find(s => s.Word == writing);
        // A stroke of black fire; when the letters make a word it takes the colour of what it will do.
        signMarks.Add(Elements.Letter(spelled != null ? spelled.Spell.Style : UIFormStyles.For("oldnight"), at, 0.24f));
        SignChanged?.Invoke(writing, spelled);
    }

    private void StopWriting()
    {
        if (!isWriting && signMarks.Count == 0) return;

        isWriting = false;
        writing = string.Empty;
        player.HoldStill = false;
        foreach (object mark in signMarks) Elements.Drop(mark);
        signMarks.Clear();
        SignChanged?.Invoke(null, null);
    }

    private void Speak(SignInfo sign)
    {
        if (!Knows(sign))
        {
            AbilityFailed?.Invoke(sign.Word.Length >= 4 ? "Only a Shinobi can hold four signs" : "Not deep enough");
            return;
        }

        if (signReadyAt.TryGetValue(sign.Word, out float ready) && Time.time < ready)
        {
            AbilityFailed?.Invoke(sign.Name + ": " + Mathf.CeilToInt(ready - Time.time) + "s");
            return;
        }

        BodyMods mods = BodySystem.Instance != null ? BodySystem.Instance.Mods : new BodyMods();
        if (formManager != null && !formManager.TryConsumeEnergy(sign.Spell.Energy * mods.SignCost))
        {
            AbilityFailed?.Invoke("Not enough light");
            return;
        }

        signReadyAt[sign.Word] = Time.time + sign.Spell.Cooldown * mods.SignHaste;
        Ability spell = Scaled(sign.Spell, mods.SignPower);
        AbilitySfxRequested?.Invoke("sign:" + sign.Word.ToLowerInvariant());
        spell.Rank = PowerMastery.Use("sign:" + sign.Word);
        Perform(spell);
        if (mods.Has(BodyPerk.EchoSign)) StartCoroutine(Echo(sign.Spell, mods.SignPower * 0.4f));
        if (BodySystem.Instance != null) BodySystem.Instance.Practise(sign.Word.Length);
        AbilityUsed?.Invoke(sign.Name, true);
    }

    private static Ability Scaled(Ability source, float power)
    {
        Ability copy = source.Copy();
        copy.Damage *= power;
        return copy;
    }

    private IEnumerator Echo(Ability spell, float power)
    {
        yield return new WaitForSeconds(0.45f);
        if (!player.IsDead) Perform(Scaled(spell, power));
    }
}
