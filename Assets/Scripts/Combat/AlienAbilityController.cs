using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>E = ranged primary, Q = special, for every form. Add to the Player.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ActionPlayerController))]
public sealed class AlienAbilityController : MonoBehaviour
{
    private enum AbilityType { Shot, Beam, Area, Cone, Slam, Regen, Shield, Clones, Chain, Dome }

    private sealed class Ability
    {
        public string Name;
        public AbilityType Type;
        public Color Color;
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
        public bool Stored;   // Adds the damage this form has soaked up, then empties it.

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
    [SerializeField] private UltimatrixFormManager formManager;
    [Tooltip("Optional muzzle. Falls back to a point in front of the chest.")]
    [SerializeField] private Transform spawnPoint;

    [Header("Input")]
    [SerializeField] private Key primaryKey = Key.E;
    [SerializeField] private Key specialKey = Key.Q;

    [Header("Human Ben")]
    [Tooltip("Unlocks the Plumber Blaster for the human form.")]
    [SerializeField] private bool blasterUnlocked;

    private static readonly string[] RathLines =
    {
        "Rath has a complaint, and it is YOU!",
        "This is Rath's calm voice! Enjoy it!",
        "Rath has had tougher sandwiches than you!",
        "Nobody tells Rath to use his indoor voice!"
    };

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
    public event Action<string> AbilitySfxRequested;      // "formId:e" or "formId:q", "+" = Ultimate.

    /// <summary>Outside bonuses (level, food buffs, bonds). Scales all ability damage.</summary>
    public float ExternalDamageMultiplier { get; set; } = 1f;

    private float Scale => player.FormScale;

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
    }

    private void Start()
    {
        if (formManager == null)
        {
            formManager = GetComponent<UltimatrixFormManager>();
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
        StopEffects();
        Hitstop.Cancel();
    }

    public void UnlockPlumberBlaster()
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
            return;
        }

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
        bool ultimate = formManager != null && formManager.IsUltimate;
        if (ultimate && kits.ContainsKey(id + "+"))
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
            AbilityFailed?.Invoke("Low Ultimatrix energy");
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

        readyAt[key] = Time.time + ability.Cooldown;
        AbilitySfxRequested?.Invoke(key);
        Execute(ability);
        AbilityUsed?.Invoke(ability.Name, special);
        return true;
    }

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
        spec.PoiseDamage = a.Damage;
        spec.Gravity = a.Gravity;
        spec.SplashRadius = a.Splash;
        spec.SlowMultiplier = a.Slow;
        spec.SlowDuration = a.SlowTime;
        spec.Pierce = a.Pierce;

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

    private void Execute(Ability a)
    {
        if (a.Stored)
        {
            a = a.Evolve(a.Name, a.Color);   // A copy, so the kit itself never changes.
            a.Damage = a.Damage / 1.4f + stored;
            a.Radius = a.Radius / 1.25f + stored * 0.03f;
            stored = 0f;
        }

        Vector3 direction = Aim(a.Range, out Transform target);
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
                CombatVfx.Ring(transform.position + Vector3.up * 0.2f, 0.5f, a.Radius, a.Color, 0.45f);
                CombatVfxKit.Slam(transform.position + Vector3.up * 0.1f, a.Radius * 0.6f, a.Color);
                break;
            case AbilityType.Cone:
                Blast(a, chest, a.Range, false, 35f);
                for (int angle = -30; angle <= 30; angle += 10)
                {
                    Vector3 ray = Quaternion.Euler(0f, angle, 0f) * transform.forward;
                    CombatVfx.Beam(Origin, Origin + ray * a.Range, a.Color, 0.25f * Scale, 0.25f);
                }

                break;
            case AbilityType.Slam:
                StartCoroutine(SlamRoutine(a));
                break;
            case AbilityType.Regen:
                Blast(a, chest, a.Radius, false);
                CombatVfx.Ring(transform.position + Vector3.up * 0.2f, 0.5f, a.Radius, a.Color, 0.6f);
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
                for (int i = 1; i <= 3; i++)
                {
                    LineRenderer ring = CombatVfx.CreateCircle(halo.transform, body.radius + 0.5f, a.Color, 0.08f);
                    ring.transform.localPosition = Vector3.up * (body.height * 0.25f * i);
                }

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

        if (a.Name.Contains("Rage"))
        {
            QuoteSpoken?.Invoke(RathLines[UnityEngine.Random.Range(0, RathLines.Length)]);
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

            CombatVfx.Beam(from, from + direction * length, a.Color, width, 0.35f);
        }
    }

    private void CastChain(Ability a, Transform first)
    {
        HashSet<Transform> visited = new HashSet<Transform>();
        Vector3 from = Origin;
        Transform next = first;

        if (next == null)
        {
            CombatVfx.Beam(from, from + transform.forward * 4f, a.Color, 0.1f, 0.15f);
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

            CombatVfx.Beam(from, to, a.Color, 0.15f, 0.25f);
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
        CombatVfx.Ring(transform.position + Vector3.up * 0.2f, 1f, a.Radius, a.Color, 0.4f);
        CombatVfxKit.Slam(transform.position + Vector3.up * 0.1f, a.Radius * 0.7f, a.Color);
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
        for (float time = 0f; time < a.Duration; time += 0.5f)
        {
            Blast(a, transform.TransformPoint(body.center), a.Radius, false);
            CombatVfx.Ring(transform.position + Vector3.up * 0.3f, a.Radius * 0.6f, a.Radius, a.Color, 0.45f);
            yield return new WaitForSeconds(0.5f);
        }
    }

    private IEnumerator CloneRoutine(Ability a)
    {
        List<GameObject> clones = new List<GameObject>();
        for (int i = 0; i < a.Count; i++)
        {
            GameObject clone = new GameObject("Clone");
            Vector3 offset = Quaternion.Euler(0f, 360f * i / a.Count, 0f) * Vector3.forward * 1.8f;
            clone.transform.position = transform.position + offset;
            CombatVfx.CreateOrb(clone.transform, Vector3.up * 0.9f, 0.7f, a.Color);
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

                Vector3 from = clone.transform.position + Vector3.up;
                if (CombatUtility.TryFindTarget(from, Vector3.forward, a.Range, 180f, targets, transform,
                        out Transform target))
                {
                    ProjectileSpec spec = ProjectileSpec.Create(a.Speed, a.Damage * ExternalDamageMultiplier,
                        targets, a.Color);
                    spec.PoiseDamage = a.Damage;
                    Projectile3D.Spawn(spec, from, CombatUtility.Center(target) - from, transform);
                }
            }

            yield return new WaitForSeconds(0.8f);
        }

        foreach (GameObject clone in clones)
        {
            Destroy(clone);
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
        Color fire = new Color(1f, 0.4f, 0.05f);
        Color blue = new Color(0.15f, 0.45f, 1f);
        Color ice = new Color(0.55f, 0.9f, 1f);
        Color green = new Color(0.3f, 1f, 0.3f);
        Color gold = new Color(1f, 0.8f, 0.2f);
        Color violet = new Color(0.7f, 0.3f, 1f);
        Color white = new Color(0.9f, 0.9f, 0.9f);

        Ability blaster = New("Plumber Blaster", AbilityType.Shot, ice, 12f, 0.45f, 0f);
        blaster.Stamina = 6f;
        Ability charged = New("Blaster Overcharge", AbilityType.Shot, ice, 30f, 5f, 0f);
        charged.Stamina = 25f;
        charged.Splash = 2.5f;
        Kit("human", blaster, charged);

        Ability fireball = New("Fireball", AbilityType.Shot, fire, 18f, 0.6f, 2f);
        fireball.Splash = 2f;
        Ability nova = New("Flame Nova", AbilityType.Area, fire, 30f, 7f, 10f);
        nova.Radius = 5f;
        Kit("heatblast", fireball, nova);

        Ability clap = New("Thunder Clap", AbilityType.Cone, white, 22f, 1.5f, 3f);
        clap.Range = 7f;
        Ability pound = New("Ground Pound", AbilityType.Slam, gold, 45f, 8f, 8f);
        pound.Radius = 5f;
        pound.Range = 4f;
        Kit("four_arms", clap, pound);

        Ability wave = New("Sonic Slash", AbilityType.Shot, blue, 11f, 0.35f, 1f);
        wave.Speed = 45f;
        wave.Pierce = 2;
        Ability twister = New("Speed Vortex", AbilityType.Area, blue, 25f, 6f, 8f);
        twister.Radius = 4.5f;
        Kit("xlr8", wave, twister);

        Ability shards = New("Shard Volley", AbilityType.Shot, ice, 10f, 0.8f, 3f);
        shards.Count = 3;
        Ability eruption = New("Crystal Eruption", AbilityType.Area, ice, 40f, 8f, 10f);
        eruption.Radius = 5f;
        Kit("diamondhead", shards, eruption);

        Ability boulder = New("Boulder Toss", AbilityType.Shot, gold, 30f, 1.8f, 4f);
        boulder.Gravity = 18f;
        boulder.Splash = 3f;
        boulder.Speed = 18f;
        Ability stomp = New("Seismic Stomp", AbilityType.Area, gold, 45f, 8f, 10f);
        stomp.Radius = 7f;
        Kit("humungousaur", boulder, stomp);
        Ability missiles = New("Missile Gauntlets", AbilityType.Shot, fire, 14f, 2f, 6f);
        missiles.Count = 6;
        missiles.Spread = 6f;
        missiles.Splash = 2f;
        Kit("humungousaur+", missiles, stomp.Evolve("Ultimate Seismic Stomp", gold));

        Ability seed = New("Seed Fireball", AbilityType.Shot, fire, 16f, 0.7f, 2f);
        seed.Splash = 2f;
        Ability vines = New("Vine Regeneration", AbilityType.Regen, green, 12f, 14f, 12f);
        vines.Radius = 4f;
        vines.Heal = 30f;
        vines.Duration = 5f;
        vines.Slow = 0.1f;
        vines.SlowTime = 2.5f;
        Kit("swampfire", seed, vines);
        Ability napalm = New("Blue Napalm", AbilityType.Shot, blue, 32f, 1.4f, 5f);
        napalm.Gravity = 14f;
        napalm.Speed = 18f;
        napalm.Splash = 4f;
        Kit("swampfire+", napalm, vines.Evolve("Methanosian Bloom", green));

        Ability cryo = New("Cryo Cone", AbilityType.Cone, ice, 12f, 0.9f, 3f);
        cryo.Range = 8f;
        cryo.Slow = 0.5f;
        cryo.SlowTime = 3f;
        Ability frost = New("Frost Burst", AbilityType.Area, ice, 25f, 9f, 10f);
        frost.Radius = 5f;
        frost.Slow = 0.3f;
        frost.SlowTime = 3f;
        Kit("big_chill", cryo, frost);
        Kit("big_chill+", cryo.Evolve("Ultimate Cryo Cone", blue), frost.Evolve("Absolute Zero", blue));

        Ability scream = New("Sonic Scream", AbilityType.Cone, white, 13f, 0.9f, 2f);
        scream.Range = 8f;
        Ability echoes = New("Echo Clones", AbilityType.Clones, white, 7f, 14f, 14f);
        echoes.Count = 3;
        echoes.Duration = 7f;
        Kit("echo_echo", scream, echoes);
        Ability army = echoes.Evolve("AI Clone Array", green);
        army.Count = 5;
        Ability doom = New("Sonic Doom", AbilityType.Area, green, 70f, 14f, 18f);
        doom.Radius = 9f;
        Kit("echo_echo+", army, doom);

        Ability neuro = New("Neuroshock Beams", AbilityType.Beam, green, 14f, 0.8f, 3f);
        neuro.Count = 2;
        neuro.Range = 22f;
        neuro.Slow = 0.6f;
        neuro.SlowTime = 1.5f;
        Ability burst = New("Neuro Burst", AbilityType.Area, green, 25f, 8f, 9f);
        burst.Radius = 6f;
        Kit("jetray", neuro, burst);
        Kit("jetray+", neuro.Evolve("Ultimate Neuroshock", violet), burst.Evolve("Neuro Storm", violet));

        Ability web = New("Web Snare", AbilityType.Shot, white, 6f, 3f, 3f);
        web.Slow = 0f;
        web.SlowTime = 2.5f;
        Ability gorilla = New("Gorilla Slam", AbilityType.Slam, gold, 35f, 8f, 8f);
        gorilla.Radius = 4f;
        gorilla.Range = 5f;
        Kit("spidermonkey", web, gorilla);
        Ability net = web.Evolve("Ultimate Web Snare", violet);
        net.Count = 3;
        Kit("spidermonkey+", net, gorilla.Evolve("Ultimate Gorilla Slam", violet));

        Ability roll = New("Shell Shockwave", AbilityType.Shot, gold, 16f, 1.2f, 2f);
        roll.Pierce = 3;
        Ability meteor = New("Meteor Slam", AbilityType.Slam, fire, 45f, 9f, 10f);
        meteor.Radius = 5f;
        meteor.Range = 8f;
        Kit("cannonbolt", roll, meteor);
        Kit("cannonbolt+", roll.Evolve("Spiked Shockwave", violet), meteor.Evolve("Ultimate Meteor Slam", fire));

        Ability ray = New("Cosmic Ray", AbilityType.Beam, violet, 55f, 4f, 10f);
        ray.Radius = 1.2f;
        ray.Range = 45f;
        Ability cosmic = New("Cosmic Nova", AbilityType.Area, violet, 90f, 16f, 22f);
        cosmic.Radius = 14f;
        Kit("way_big", ray, cosmic);

        Ability prism = New("Prism Beam", AbilityType.Beam, violet, 18f, 0.9f, 3f);
        prism.Range = 20f;
        Ability shield = New("Prism Shield", AbilityType.Shield, violet, 0f, 15f, 14f);
        shield.Duration = 5f;
        shield.Heal = 20f;
        Kit("chromastone", prism, shield);
        Kit("chromastone+", prism.Evolve("Full Spectrum Beam", ice), shield.Evolve("Ultimate Prism Shield", ice));

        Ability arc = New("Arc Lightning", AbilityType.Chain, ice, 16f, 1f, 3f);
        arc.Count = 4;
        Ability dome = New("Electro-Dome", AbilityType.Dome, ice, 8f, 14f, 14f);
        dome.Radius = 4.5f;
        dome.Duration = 4f;
        Kit("brainstorm", arc, dome);
        Kit("brainstorm+", arc.Evolve("Ultimate Arc Lightning", blue), dome.Evolve("Ultimate Electro-Dome", blue));

        Ability claw = New("Claw Wave", AbilityType.Shot, fire, 17f, 0.7f, 2f);
        claw.Pierce = 1;
        Ability rage = New("Rage Slam", AbilityType.Slam, fire, 50f, 8f, 9f);
        rage.Radius = 5f;
        rage.Range = 6f;
        Kit("rath", claw, rage);
        Kit("rath+", claw.Evolve("Ultimate Claw Wave", gold), rage.Evolve("Ultimate Rage Slam", gold));

        Ability zap = New("Gadget Zap", AbilityType.Shot, green, 6f, 0.4f, 1f);
        Ability trap = New("Shock Trap", AbilityType.Dome, green, 5f, 10f, 8f);
        trap.Radius = 3f;
        trap.Duration = 4f;
        Kit("grey_matter", zap, trap);

        // ---- Original forms
        Color bronze = new Color(1f, 0.68f, 0.3f);
        Color silk = new Color(1f, 0.72f, 0.8f);
        Color reef = new Color(0.25f, 0.85f, 0.8f);

        Ability peal = New("Peal", AbilityType.Cone, bronze, 20f, 1.4f, 3f);
        peal.Range = 7f;
        Ability toll = New("Great Toll", AbilityType.Area, bronze, 25f, 9f, 10f);
        toll.Radius = 5f;
        toll.Stored = true;   // Every hit taken comes back out here.
        Kit("tollwarden", peal, toll);

        Ability tether = New("Tether Line", AbilityType.Chain, silk, 12f, 0.9f, 3f);
        tether.Count = 5;
        Ability gale = New("Gale Loom", AbilityType.Dome, silk, 7f, 12f, 11f);
        gale.Radius = 5f;
        gale.Duration = 4f;
        gale.Slow = 0.35f;
        gale.SlowTime = 1f;
        Kit("kitewright", tether, gale);

        Ability spikes = New("Coral Lance", AbilityType.Shot, reef, 22f, 1f, 3f);
        spikes.Pierce = 3;
        spikes.Speed = 34f;
        Ability plate = New("Living Bulwark", AbilityType.Shield, reef, 0f, 14f, 12f);
        plate.Duration = 7f;
        plate.Heal = 25f;
        Kit("reefbound", spikes, plate);
    }
}
