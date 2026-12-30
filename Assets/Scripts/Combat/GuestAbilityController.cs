using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>E = ranged primary, Q = special, for every form. Add to the Player.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ActionPlayerController))]
public sealed partial class GuestAbilityController : MonoBehaviour
{
    internal enum AbilityType { Shot, Beam, Area, Cone, Slam, Regen, Shield, Clones, Chain, Dome }

    internal sealed class Ability
    {
        public string Name;
        public AbilityType Type;
        public Color Color;
        public FxStyle Style = UIFormStyles.For(null);     // What it is made of.
        public float Damage;
        public float Range = 14f;
        public float Radius;
        public float Cooldown = 1f;
        public float Energy = 2f;
        public float Stamina;
        public float Speed = 28f;
        public float Gravity;
        public float Splash;
        public float Slow = 1f;
        public float SlowTime;
        public float Duration;
        public float Heal;
        public float Spread = 8f;
        public int Count = 1;
        public int Pierce;
        public int Rank = 3;  // How much of it can be seen, 1 to 5 (PowerMastery).
        public bool Stored;   // Adds the damage this form has soaked up, then empties it.

        public Ability Copy() => (Ability)MemberwiseClone();

        public Ability Evolve(string name, Color color)
        {
            Ability copy = (Ability)MemberwiseClone();
            copy.Name = name;
            copy.Color = color;
            copy.Damage *= 1.4f;
            copy.Radius *= 1.25f;
            copy.Splash *= 1.25f;
            copy.Heal *= 1.3f;
            return copy;
        }
    }

    [Header("References (found automatically)")]
    [SerializeField] private GuestManager formManager;
    [Tooltip("Optional muzzle. Falls back to a point in front of the chest.")]
    [SerializeField] private Transform spawnPoint;

    [Header("Input")]
    [SerializeField] private Key primaryKey = Key.E;
    [SerializeField] private Key specialKey = Key.Q;

    [Header("On foot")]
    [Tooltip("Lets the hero use the Arc Lamp without a being.")]
    [SerializeField] private bool blasterUnlocked;

    private readonly Dictionary<string, Ability[]> kits = new Dictionary<string, Ability[]>();
    private readonly Dictionary<string, float> readyAt = new Dictionary<string, float>();
    private readonly List<GameObject> effects = new List<GameObject>();
    private GameObject shieldHalo;

    private ActionPlayerController player;
    private CharacterController body;
    private LayerMask targets;
    private float stored;

    /// <summary>Damage the Tollwarden has taken and not yet rung back out, 0 to 1.</summary>
    public float StoredNormalized => stored / MaxStored;
    private const float MaxStored = 80f;

    public event Action<string, bool> AbilityUsed;        // (name, isSpecial)
    public event Action<string> AbilityFailed;            // (reason)
    public event Action<string> QuoteSpoken;
    public event Action<float> HitstopRequested;
    public event Action<float, float> ShakeRequested;     // (strength, duration)
    public event Action<string> AbilitySfxRequested;      // "formId:e" or "formId:q", "+" = Awakened.

    /// <summary>Outside bonuses (level, food buffs, bonds). Scales all ability damage.</summary>
    public float ExternalDamageMultiplier { get; set; } = 1f;

    private float Scale => player.FormScale;

    private CombatMotion motion;

    private Vector3 Origin => spawnPoint != null
        ? spawnPoint.position
        : transform.TransformPoint(body.center) + Vector3.up * (body.height * 0.15f) +
          transform.forward * (body.radius + 0.3f);

    private void Awake()
    {
        player = GetComponent<ActionPlayerController>();
        body = GetComponent<CharacterController>();
        targets = CombatUtility.EnemyMask();
        BuildKits();
        BuildSigns();
    }

    private void Start()
    {
        if (formManager == null)
        {
            formManager = GetComponent<GuestManager>();
        }

        if (formManager != null)
        {
            formManager.FormChanged += OnFormChanged;
        }

        player.Died += StopEffects;
        player.DamageTaken += Store;
    }

    private void Store(float damage, Vector3 point)
    {
        if (formManager != null && formManager.CurrentForm.id == "tollwarden")
        {
            stored = Mathf.Min(MaxStored, stored + damage * 1.6f);
        }
    }

    private void OnDestroy()
    {
        if (formManager != null)
        {
            formManager.FormChanged -= OnFormChanged;
        }

        if (player != null)
        {
            player.Died -= StopEffects;
            player.DamageTaken -= Store;
        }
    }

    private void OnDisable()
    {
        StopWriting();
        StopEffects();
        Hitstop.Cancel();
    }

    public void UnlockArcLamp()
    {
        blasterUnlocked = true;
    }

    /// <summary>1 = just used, 0 = ready.</summary>
    public float GetCooldownNormalized(bool special)
    {
        Ability ability = Current(special, out string key);
        if (ability == null || !readyAt.TryGetValue(key, out float ready))
        {
            return 0f;
        }

        return Mathf.Clamp01((ready - Time.time) / ability.Cooldown);
    }

    private void Update()
    {
        // Drop the halo as soon as the shield is used up, even while input is blocked.
        if (shieldHalo != null && !player.HasShield)
        {
            Destroy(shieldHalo);
        }

        Keyboard keys = Keyboard.current;
        if (keys == null || Time.timeScale <= 0f || player.InputBlocked || !player.CanUseAbility ||
            (formManager != null && formManager.IsDialOpen))
        {
            StopWriting();   // A hit, a roll or a menu breaks the sign.
            return;
        }

        if (DeveloperMode.On) return;
        if (TickSigns(keys)) return;

        if (primaryKey != Key.None && keys[primaryKey].wasPressedThisFrame)
        {
            TryCast(false);
        }
        else if (specialKey != Key.None && keys[specialKey].wasPressedThisFrame)
        {
            TryCast(true);
        }
    }

    private Ability Current(bool special, out string key)
    {
        string id = formManager != null ? formManager.CurrentForm.id : "human";
        bool awakened = formManager != null && formManager.IsAwakened;
        if (awakened && kits.ContainsKey(id + "+"))
        {
            id += "+";
        }

        key = id + (special ? ":q" : ":e");
        return kits.TryGetValue(id, out Ability[] kit) ? kit[special ? 1 : 0] : null;
    }

    public bool TryCast(bool special)
    {
        Ability ability = Current(special, out string key);
        bool transformed = formManager != null && formManager.IsTransformed;

        if (ability == null || (!transformed && !blasterUnlocked))
        {
            AbilityFailed?.Invoke("No ability unlocked");
            return false;
        }

        if (readyAt.TryGetValue(key, out float ready) && Time.time < ready)
        {
            return false;
        }

        float energy = transformed ? ability.Energy : 0f;
        if (transformed && formManager.Energy < energy)
        {
            AbilityFailed?.Invoke("Not enough light");
            return false;
        }

        if (ability.Stamina > 0f && !player.TrySpendStamina(ability.Stamina))
        {
            AbilityFailed?.Invoke("Out of stamina");
            return false;
        }

        if (transformed)
        {
            formManager.TryConsumeEnergy(energy);
        }

        float haste = 1f;
        if (transformed && BodySystem.Instance != null &&
            BodySystem.Instance.Teaches(special ? StyleId.Signhand : StyleId.Edge, formManager.CurrentForm.id)) haste = 0.75f;

        readyAt[key] = Time.time + ability.Cooldown * haste;
        AbilitySfxRequested?.Invoke(key);
        ability = ability.Copy();
        ability.Rank = PowerMastery.Use(key.Replace("+", string.Empty));
        Execute(ability, special);
        AbilityUsed?.Invoke(ability.Name, special);
        return true;
    }

    /// <summary>For the self test and developer mode: one power, free and at once, at the rank it is told.</summary>
    public void TestCast(string id, bool special, int rank = 4)
    {
        Ability power = (kits.TryGetValue(id, out Ability[] kit) ? kit[special ? 1 : 0] : signs.Find(s => s.Word == id).Spell).Copy();
        power.Rank = rank;
        Perform(power);
    }

    /// <summary>What a power is called, for developer mode.</summary>
    public string NameOf(string id, bool special) => kits.TryGetValue(id, out Ability[] kit) ? kit[special ? 1 : 0].Name : signs.Find(s => s.Word == id)?.Name ?? id;

    // ---------------------------------------------------------------- Execution

    private Vector3 Aim(float range, out Transform target)
    {
        target = player.LockedTarget;
        if (target == null)
        {
            CombatUtility.TryFindTarget(Origin, transform.forward, range, 35f, targets, transform, out target);
        }

        Vector3 direction = target != null ? CombatUtility.Center(target) - Origin : transform.forward;
        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        if (flat.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(flat);
        }

        return direction.normalized;
    }

    private DamageInfo Info(float damage, bool heavy)
    {
        return new DamageInfo
        {
            Damage = damage * ExternalDamageMultiplier,
            PoiseDamage = heavy ? damage : damage * 0.5f,
            Knockback = heavy ? 8f : 3f,
            IsHeavy = heavy,
            Source = transform
        };
    }

    private void Blast(Ability a, Vector3 center, float radius, bool heavy, float halfAngle = 180f)
    {
        int count = CombatUtility.DamageArea(center, radius, targets, 1, Info(a.Damage, heavy), transform,
            target => Slow(target, a), transform.forward, halfAngle);
        if (count > 0)
        {
            Impact(heavy);
        }
    }

    private static void Slow(IDamageable target, Ability a)
    {
        if (a.SlowTime > 0f && target is ISlowable slowable)
        {
            slowable.ApplySlow(a.Slow, a.SlowTime);
        }
    }

    private void Impact(bool heavy)
    {
        float stop = heavy ? 0.08f : 0.03f;
        float shake = heavy ? 0.22f : 0.07f;
        Hitstop.Request(stop);
        CombatUtility.Shake(shake, heavy ? 0.3f : 0.12f);
        HitstopRequested?.Invoke(stop);
        ShakeRequested?.Invoke(shake, heavy ? 0.3f : 0.12f);
    }

    private void Fire(Ability a, Vector3 origin, Vector3 direction, Transform target)
    {
        ProjectileSpec spec = ProjectileSpec.Create(a.Speed, a.Damage * ExternalDamageMultiplier,
            targets, a.Color);
        spec.Style = a.Style;
        spec.PoiseDamage = a.Damage;
        spec.Gravity = a.Gravity;
        spec.SplashRadius = a.Splash;
        spec.SlowMultiplier = a.Slow;
        spec.SlowDuration = a.SlowTime;
        spec.Pierce = a.Pierce;

        Elements.Throw(a.Style, origin, direction, a.Splash > 0f ? 1.6f : 1f);
        for (int i = 0; i < a.Count; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, (i - (a.Count - 1) * 0.5f) * a.Spread, 0f);
            Projectile3D shot = Projectile3D.Spawn(spec, origin, turn * direction, transform);
            if (a.Gravity > 0f)
            {
                Vector3 landing = target != null
                    ? CombatUtility.Center(target)
                    : transform.position + transform.forward * a.Range;
                shot.SetVelocity(turn * Projectile3D.ArcVelocity(origin, landing, a.Speed, a.Gravity));
            }

            shot.HitTarget += (_, hit) => Impact(false);
        }
    }

    private void Execute(Ability a, bool special)
    {
        MassProgression growth = MassProgression.Instance;
        if (growth != null && formManager != null && formManager.IsTransformed)
        {
            string id = formManager.CurrentForm.id;
            bool deepened = special && growth.HasDeepSpecial(id);
            float gain = growth.DamageMultiplier(id);
            a = a.Copy();   // The kit itself never changes.
            a.Damage *= gain * (deepened ? 1.15f : 1f);
            a.Heal *= gain;
            a.Radius *= deepened ? 1.2f : 1f;
            a.Splash *= deepened ? 1.2f : 1f;
        }

        if (a.Stored)
        {
            a = a.Copy();
            a.Damage += stored;
            a.Radius += stored * 0.03f;
            stored = 0f;
        }

        Perform(a);
    }

    private void Perform(Ability a)
    {
        using (Elements.Grown(a.Rank)) Do(a);
    }

    private void Do(Ability a)
    {
        Vector3 direction = Aim(a.Range, out Transform target);
        if (motion == null) motion = GetComponent<CombatMotion>();
        if (motion != null) motion.Gesture(a.Type != AbilityType.Shot && a.Type != AbilityType.Beam);
        Vector3 chest = transform.TransformPoint(body.center);

        switch (a.Type)
        {
            case AbilityType.Shot:
                Fire(a, Origin, direction, target);
                break;
            case AbilityType.Beam:
                CastBeams(a, direction);
                break;
            case AbilityType.Area:
                Blast(a, chest, a.Radius, true);
                Elements.Wave(a.Style, transform.position, a.Radius);
                CombatVfxKit.Dust(transform.position + Vector3.up * 0.2f, Mathf.Min(3f, a.Radius * 0.4f), 16);
                break;
            case AbilityType.Cone:
                Blast(a, chest, a.Range, false, 35f);
                Elements.Wave(a.Style, transform.position, a.Range, transform.forward, 35f);
                CombatVfxKit.Dust(transform.position + transform.forward * 1.5f, 1.6f, 12);
                break;
            case AbilityType.Slam:
                StartCoroutine(SlamRoutine(a));
                break;
            case AbilityType.Regen:
                Blast(a, chest, a.Radius, false);
                Elements.Wave(a.Style, transform.position, a.Radius);
                StartCoroutine(RegenRoutine(a));
                break;
            case AbilityType.Shield:
                player.ApplyShield(60f, a.Duration);   // Absorbs 60 damage.
                player.Heal(a.Heal);
                if (shieldHalo != null)
                {
                    Destroy(shieldHalo);
                }

                GameObject halo = new GameObject("Shield");
                shieldHalo = halo;
                halo.transform.SetParent(transform, false);
                CombatVfxKit.Swirl(halo.transform, body.radius + 0.35f, body.height, a.Color, 26f);
                Elements.Shell(a.Style, halo.transform, Vector3.up * (body.height * 0.52f), body.height * 0.66f, a.Duration);
                Elements.Throw(a.Style, transform.position + Vector3.up, Vector3.up * 0.3f, 2f);

                effects.Add(halo);
                Destroy(halo, a.Duration);
                break;
            case AbilityType.Clones:
                StartCoroutine(CloneRoutine(a));
                break;
            case AbilityType.Chain:
                CastChain(a, target);
                break;
            case AbilityType.Dome:
                StartCoroutine(DomeRoutine(a));
                break;
        }
    }

    private void CastBeams(Ability a, Vector3 direction)
    {
        HashSet<IDamageable> done = new HashSet<IDamageable>();
        float width = Mathf.Max(0.15f, a.Radius);

        for (int i = 0; i < a.Count; i++)
        {
            Vector3 from = Origin + transform.right * ((i - (a.Count - 1) * 0.5f) * 0.6f * Scale);
            float length = a.Range;
            foreach (RaycastHit wall in Physics.RaycastAll(from, direction, a.Range, 1,
                         QueryTriggerInteraction.Ignore))
            {
                if (wall.collider.GetComponentInParent<IDamageable>() == null)
                {
                    length = Mathf.Min(length, wall.distance);
                }
            }

            foreach (RaycastHit hit in Physics.SphereCastAll(from, width, direction, length, targets,
                         QueryTriggerInteraction.Ignore))
            {
                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target == null || hit.collider.transform.IsChildOf(transform) || !done.Add(target))
                {
                    continue;
                }

                DamageInfo info = Info(a.Damage, a.Damage >= 30f);
                info.Point = hit.distance > 0f ? hit.point : from;
                info.Direction = direction;
                if (target.TakeDamage(info))
                {
                    Slow(target, a);
                    Impact(info.IsHeavy);
                }
            }

            Elements.Line(a.Style, from, from + direction * length, Mathf.Max(0.22f, width), 0.4f);
        }
    }

    private void CastChain(Ability a, Transform first)
    {
        HashSet<Transform> visited = new HashSet<Transform>();
        Vector3 from = Origin;
        Transform next = first;

        if (next == null)
        {
            Elements.Line(a.Style, from, from + transform.forward * 4f, 0.18f, 0.25f);
            return;
        }

        for (int jump = 0; jump < a.Count && next != null; jump++)
        {
            Vector3 to = CombatUtility.Center(next);
            visited.Add(next);
            if (Vector3.Distance(from, to) > a.Range || !CombatUtility.HasLineOfSight(from, to, 1))
            {
                break;
            }

            Elements.Line(a.Style, from, to, 0.24f, 0.5f);
            Elements.Burst(a.Style, to, (to - from).normalized, 0.45f, jump > 0);
            IDamageable target = next.GetComponent<IDamageable>();
            DamageInfo info = Info(a.Damage, false);
            info.Point = to;
            info.Direction = (to - from).normalized;
            if (target != null && target.TakeDamage(info))
            {
                Impact(false);
            }

            from = to;
            CombatUtility.TryFindTarget(from, Vector3.forward, 8f, 180f, targets, transform, out next, visited);
        }
    }

    private IEnumerator SlamRoutine(Ability a)
    {
        player.GrantInvulnerability(0.95f);
        player.Launch(9f, transform.forward * (a.Range * 1.5f));
        float timeout = Time.time + 0.85f;

        // isGrounded can still read true right after the launch.
        yield return new WaitForSeconds(0.1f);
        while (!body.isGrounded && Time.time < timeout)
        {
            yield return null;
        }

        Blast(a, transform.position + Vector3.up, a.Radius, true);
        using (Elements.Grown(a.Rank)) Elements.Wave(a.Style, transform.position, a.Radius);
        CombatVfxKit.Dust(transform.position + Vector3.up * 0.2f, 2.4f, 20);
        Impact(true);
    }

    private IEnumerator RegenRoutine(Ability a)
    {
        int ticks = Mathf.Max(1, Mathf.RoundToInt(a.Duration * 2f));
        for (int i = 0; i < ticks; i++)
        {
            yield return new WaitForSeconds(0.5f);
            player.Heal(a.Heal / ticks);
        }
    }

    private IEnumerator DomeRoutine(Ability a)
    {
        GameObject heart = new GameObject("Dome");
        effects.Add(heart);
        heart.transform.SetParent(transform, false);
        Elements.Shell(a.Style, heart.transform, Vector3.up * 0.2f, a.Radius, a.Duration + 0.3f);
        Elements.Wave(a.Style, transform.position, a.Radius);
        Destroy(heart, a.Duration + 0.4f);
        for (float time = 0f; time < a.Duration; time += 0.5f)
        {
            Blast(a, transform.TransformPoint(body.center), a.Radius, false);
            Elements.Stir(a.Style, transform.position, a.Radius);
            yield return new WaitForSeconds(0.5f);
        }
    }

    /// <summary>Shadows of whoever he is at this moment, black through and through. They stand round him and throw what he throws.</summary>
    private IEnumerator CloneRoutine(Ability a)
    {
        List<GameObject> clones = new List<GameObject>();
        for (int i = 0; i < a.Count; i++)
        {
            Vector3 out_ = Quaternion.Euler(0f, 360f * (i + 0.5f) / a.Count, 0f) * transform.forward;
            GameObject clone = Elements.Twin(motion != null ? motion.Shape : transform, CitizenAndNPCSpawner.Floor(transform.position + out_ * 1.9f + Vector3.up * 0.3f), Quaternion.LookRotation(out_), a.Duration + 0.5f);
            Elements.Throw(a.Style, clone.transform.position + Vector3.up * 1.1f, Vector3.up * 0.5f, 1.6f);
            clones.Add(clone);
            effects.Add(clone);
        }

        for (float time = 0f; time < a.Duration; time += 0.8f)
        {
            foreach (GameObject clone in clones)
            {
                if (clone == null)
                {
                    continue;
                }

                Vector3 from = clone.transform.position + Vector3.up * 1.1f;
                if (CombatUtility.TryFindTarget(from, Vector3.forward, a.Range, 180f, targets, transform,
                        out Transform target))
                {
                    ProjectileSpec spec = ProjectileSpec.Create(a.Speed, a.Damage * ExternalDamageMultiplier,
                        targets, a.Color);
                    spec.Style = a.Style;
                    spec.PoiseDamage = a.Damage;
                    Vector3 way = CombatUtility.Center(target) - from;
                    clone.transform.rotation = Quaternion.LookRotation(new Vector3(way.x, 0f, way.z));
                    using (Elements.Grown(a.Rank)) Projectile3D.Spawn(spec, from, way, transform);
                }
            }

            yield return new WaitForSeconds(0.8f);
        }

        foreach (GameObject clone in clones)
        {
            Destroy(clone, 0.8f);          // They fall to pieces by themselves.
        }
    }

    private void OnFormChanged(FormDefinition form)
    {
        StopEffects();
    }

    private void StopEffects()
    {
        StopAllCoroutines();
        foreach (GameObject effect in effects)
        {
            if (effect != null)
            {
                Destroy(effect);
            }
        }

        effects.Clear();
        if (player != null)
        {
            player.ApplyShield(0f, 0f);
        }
    }

    // ---------------------------------------------------------------- Kits

    private static Ability New(string name, AbilityType type, Color color, float damage, float cooldown,
        float energy)
    {
        return new Ability
        {
            Name = name,
            Type = type,
            Color = color,
            Damage = damage,
            Cooldown = cooldown,
            Energy = energy
        };
    }

    private void Kit(string id, Ability primary, Ability special)
    {
        kits[id] = new[] { primary, special };
    }

    private void BuildKits()
    {
        Color ice = new Color(0.55f, 0.9f, 1f);
        Ability lamp = New("Arc Lamp", AbilityType.Shot, ice, 12f, 0.45f, 0f);
        lamp.Stamina = 6f;
        Ability charged = New("Overcharge", AbilityType.Shot, ice, 30f, 5f, 0f);
        charged.Stamina = 25f;
        charged.Splash = 2.5f;
        lamp.Style = charged.Style = Spark;
        Kit("human", lamp, charged);

        Color flame = Glow("flicker");
        Ability dart = New("Soot Dart", AbilityType.Shot, flame, 9f, 0.3f, 1f);
        dart.Speed = 44f;
        Ability snuff = New("Snuff", AbilityType.Area, flame, 22f, 7f, 8f);
        snuff.Radius = 4f;
        snuff.Slow = 0.5f;
        snuff.SlowTime = 2f;
        Being("flicker", dart, snuff);

        Color silk = Glow("kitewright");
        Ability tether = New("Tether Line", AbilityType.Chain, silk, 12f, 0.9f, 3f);
        tether.Count = 5;
        Ability gale = New("Gale Loom", AbilityType.Dome, silk, 7f, 12f, 11f);
        gale.Radius = 5f;
        gale.Duration = 4f;
        gale.Slow = 0.35f;
        gale.SlowTime = 1f;
        Being("kitewright", tether, gale);

        Color reef = Glow("reefbound");
        Ability lance = New("Coral Lance", AbilityType.Shot, reef, 22f, 1f, 3f);
        lance.Pierce = 3;
        lance.Speed = 34f;
        Ability bulwark = New("Living Bulwark", AbilityType.Shield, reef, 0f, 14f, 12f);
        bulwark.Duration = 7f;
        bulwark.Heal = 25f;
        Being("reefbound", lance, bulwark);

        Color paper = Glow("palimpsest");
        Ability pages = New("Torn Pages", AbilityType.Shot, paper, 9f, 0.7f, 3f);
        pages.Count = 4;
        pages.Spread = 7f;
        Ability draft = New("Second Draft", AbilityType.Clones, paper, 8f, 14f, 13f);
        draft.Count = 3;
        draft.Duration = 7f;
        Being("palimpsest", pages, draft);

        Color bronze = Glow("tollwarden");
        Ability peal = New("Collect", AbilityType.Cone, bronze, 20f, 1.4f, 3f);
        peal.Range = 7f;
        Ability toll = New("Great Toll", AbilityType.Area, bronze, 25f, 9f, 10f);
        toll.Radius = 5f;
        toll.Stored = true;   // Every hit taken comes back out here.
        Being("tollwarden", peal, toll);

        Color still = Glow("stillheron");
        Ability needle = New("Needle Gaze", AbilityType.Beam, still, 26f, 1.1f, 4f);
        needle.Range = 26f;
        Ability breath = New("Held Breath", AbilityType.Dome, still, 6f, 15f, 14f);
        breath.Radius = 7f;
        breath.Duration = 4f;
        breath.Slow = 0.12f;
        breath.SlowTime = 1f;
        Being("stillheron", needle, breath);

        Color moon = Glow("orrery");
        Ability fall = New("Falling Moon", AbilityType.Shot, moon, 40f, 1.8f, 5f);
        fall.Gravity = 18f;
        fall.Splash = 3.5f;
        fall.Speed = 18f;
        Ability well = New("Well", AbilityType.Area, moon, 55f, 11f, 14f);
        well.Radius = 8f;
        well.Slow = 0.3f;
        well.SlowTime = 3f;
        Being("orrery", fall, well);

        Color night = Glow("oldnight");
        Ability longDark = New("The Long Dark", AbilityType.Beam, night, 55f, 4f, 10f);
        longDark.Radius = 1.2f;
        longDark.Range = 45f;
        Ability nightfall = New("Nightfall", AbilityType.Area, night, 90f, 16f, 22f);
        nightfall.Radius = 14f;
        Being("oldnight", longDark, nightfall);
    }

    /// <summary>The arc lamp's own light: cold, and never still.</summary>
    private static readonly FxStyle Spark = new FxStyle(new Color(0.03f, 0.07f, 0.10f), new Color(0.55f, 0.90f, 1f), new Color(0.94f, 1f, 1f), FxMotion.Jitter, 1.2f, ForgeElement.Lamp);

    private static Color Glow(string id) => UIFormStyles.For(id).Bright;

    /// <summary>A being's kit, plus the stronger one it uses while Awakened.</summary>
    private void Being(string id, Ability primary, Ability special)
    {
        Color bright = UIFormStyles.For(id, true).Bright;
        primary.Style = special.Style = UIFormStyles.For(id);
        Kit(id, primary, special);
        Ability more = primary.Evolve("Awakened " + primary.Name, bright), most = special.Evolve("Awakened " + special.Name, bright);
        more.Style = most.Style = UIFormStyles.For(id, true);
        Kit(id + "+", more, most);
    }
}
