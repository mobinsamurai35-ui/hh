using System.Collections.Generic;
using UnityEngine;

/// <summary>What a fighter is doing, in the terms an animator thinks in.</summary>
public enum MotionPhase { Move, Windup, Strike, Recover, Dodge, Guard, Hit, Dead }

/// <summary>Implemented by the player, enemies and bosses. Gameplay stays the only source of timing.</summary>
public interface IMotionSource
{
    MotionPhase Phase { get; }
    float PhaseProgress { get; }      // 0 to 1 through the current phase.
    bool IsHeavyMove { get; }
    int MoveVariant { get; }          // Which swing of a combo. Swings alternate sides.
    Transform MotionRoot { get; }     // The visual only. Never the collider.
    Color MotionColor { get; }
}

/// <summary>
/// Gives every fighter weight. With an Animator it plays clips by phase, warped so the blade lands exactly
/// when the hit does. Without one it poses the model itself: coil, hold, snap, overshoot, settle.
/// Also raises the matching effects, so motion and VFX can never drift apart.
/// </summary>
[DefaultExecutionOrder(180)]
[DisallowMultipleComponent]
public sealed class CombatMotion : MonoBehaviour
{
    [Tooltip("Where in an attack clip the blow lands, 0 to 1. The phases are stretched around it.")]
    [SerializeField, Range(0.1f, 0.8f)] private float hitMoment = 0.42f;
    [SerializeField, Range(0f, 2f)] private float strength = 1f;

    private static readonly int Idle = Animator.StringToHash("Idle");
    private static readonly int Walk = Animator.StringToHash("Walk");
    private static readonly int Run = Animator.StringToHash("Run");
    private static readonly int Sprint = Animator.StringToHash("Sprint");
    private static readonly int Dodge = Animator.StringToHash("Dodge");
    private static readonly int Guard = Animator.StringToHash("Guard");
    private static readonly int Hit = Animator.StringToHash("Hit");
    private static readonly int Death = Animator.StringToHash("Death");
    private static readonly int Heavy = Animator.StringToHash("Heavy");
    private static readonly int Stance = Animator.StringToHash("Stance");            // The same, with the weapon still in hand.
    private static readonly int WalkArmed = Animator.StringToHash("WalkArmed");
    private static readonly int RunArmed = Animator.StringToHash("RunArmed");
    private static readonly int DodgeArmed = Animator.StringToHash("DodgeArmed");
    private static readonly int HitArmed = Animator.StringToHash("HitArmed");
    private static readonly int Cast = Animator.StringToHash("Cast");
    private const float StaysArmed = 5f;
    private static readonly int[] Swings =
    {
        Animator.StringToHash("Attack1"), Animator.StringToHash("Attack2"), Animator.StringToHash("Attack3")
    };

    private IMotionSource source;
    private Animator animator;
    private StrideSync strideSync;
    private readonly PoseBlend blend = new PoseBlend();
    private MotionPhase phase;
    private int playing;
    private float nextLook;
    private float armedUntil;
    private float stepped;       // Where the body stood on the path of this blow at the last frame.
    private float owed;
    private bool walking, wasWalking;      // On his feet and going somewhere: now, and when the last clip began.

    private Vector3 lastPosition;
    private Vector3 velocity;
    private Vector3 smoothVelocity;
    private float stride;
    private float walked;
    private Vector3 offset, offsetSpeed;
    private Vector3 angles, angleSpeed;
    private Vector3 restPosition;
    private Quaternion restRotation = Quaternion.identity;
    private Transform posed;

    public static CombatMotion Attach(GameObject host, float hitMoment = 0.42f)
    {
        if (!host.TryGetComponent(out CombatMotion motion)) motion = host.AddComponent<CombatMotion>();
        motion.hitMoment = hitMoment;
        return motion;
    }

    /// <summary>True when this body has blows with a path of their own.</summary>
    public bool HasSteps => animator != null && strideSync != null && strideSync.blows.Length > 0;

    /// <summary>
    /// Metres the running blow moves the body since the last call. False for models whose blows have no path:
    /// the fighter then uses its own lunge. Walking the body along the path is what keeps the feet from sliding.
    /// </summary>
    public bool TakeStep(out float metres)
    {
        metres = owed;
        owed = 0f;
        return HasSteps;
    }

    // A power is thrown the moment its key is pressed, so the clip starts just short of the open hand and plays out from there.
    private const float CastFrom = 0.355f, CastSeconds = 1.05f, BlowFrom = 0.33f, BlowSeconds = 0.95f;
    private int gesture;
    private float gestureAt, gestureSeconds, upper;

    /// <summary>
    /// The body throws the power: hand out, weight behind it. Kian has a clip for it; a being strikes with its own blow.
    /// Standing, all of him does it. Going somewhere, only the part above the hips, and the legs keep walking.
    /// </summary>
    public void Gesture(bool strong)
    {
        if (animator == null || phase != MotionPhase.Move) return;

        bool own = animator.HasState(0, Cast);
        gesture = own ? Cast : strong && animator.HasState(0, Heavy) ? Heavy : Swings[0];
        if (!animator.HasState(0, gesture))
        {
            gesture = 0;
            return;
        }

        aside = 0;
        gestureAt = own ? CastFrom : BlowFrom;
        gestureSeconds = own ? CastSeconds : BlowSeconds;
        if (playing == gesture) blend.Begin(0.07f);          // Thrown twice in a row: back to the start without a jump.
    }

    /// <returns>True while the whole body belongs to the gesture.</returns>
    private bool PlayGesture()
    {
        bool layered = animator.layerCount > 1;
        bool above = false;
        if (gesture != 0)
        {
            gestureAt += Time.deltaTime / gestureSeconds;
            bool going = smoothVelocity.sqrMagnitude > 0.5f;
            if (gestureAt >= 0.97f)
            {
                if (playing == gesture)
                {
                    blend.Begin(0.2f);
                    playing = 0;
                }

                gesture = 0;
            }
            else if (!going && upper < 0.05f)
            {
                if (playing != gesture) blend.Begin(0.075f);
                playing = gesture;
                walking = false;
                wasWalking = false;
                reversing = false;
                animator.speed = 1f;
                animator.Play(gesture, 0, gestureAt);
                return true;
            }
            else
            {
                if (playing == gesture)
                {
                    blend.Begin(0.14f);
                    playing = 0;
                }

                above = layered && gesture == Cast;
                if (above) animator.Play(Cast, 1, gestureAt);
                else gesture = 0;
            }
        }

        if (layered)
        {
            float goal = above ? Mathf.Clamp01((1f - gestureAt) / 0.3f) : 0f;
            upper = Mathf.MoveTowards(upper, goal, Time.deltaTime * (goal > upper ? 13f : 6f));
            animator.SetLayerWeight(1, upper);
        }

        return false;
    }

    // ---------------- Small things nobody asked him for

    private static readonly int Sheathe = Animator.StringToHash("Sheathe"), Notice = Animator.StringToHash("Notice");
    private static readonly int[] Asides = { Animator.StringToHash("Idle2"), Animator.StringToHash("Idle3"), Animator.StringToHash("Idle4") };
    private const float SheatheTouch = 0.52f;             // Into the clip, when the hand reaches the shoulder.
    private static readonly Dictionary<RuntimeAnimatorController, Dictionary<int, float>> Lengths = new Dictionary<RuntimeAnimatorController, Dictionary<int, float>>();
    private Dictionary<int, float> lengths = new Dictionary<int, float>();
    private readonly List<int> known = new List<int>();   // Which asides this body has.
    private int aside, lastAside;
    private float asideUntil, nextAside;

    private void Learn()
    {
        known.Clear();
        aside = 0;
        nextAside = Time.time + Random.Range(5f, 12f);
        RuntimeAnimatorController moves = animator.runtimeAnimatorController;
        if (!Lengths.TryGetValue(moves, out lengths))      // Read once for all bodies of a kind.
        {
            lengths = new Dictionary<int, float>();
            foreach (AnimationClip clip in moves.animationClips) lengths[Animator.StringToHash(clip.name)] = clip.length;
            Lengths[moves] = lengths;
        }

        foreach (int state in Asides) if (animator.HasState(0, state)) known.Add(state);
    }

    /// <summary>It has seen him. The scream costs it a moment, and that is how long it lasts: 0 for a body without one.</summary>
    public float Scream()
    {
        if (animator == null && source != null && source.MotionRoot != null) Bind();      // It may see him in its very first frame.
        if (animator == null || !lengths.TryGetValue(Notice, out float seconds) || !animator.HasState(0, Notice)) return 0f;

        aside = Notice;
        asideUntil = Time.time + seconds - 0.2f;
        Fade(Notice, 0.10f);
        return seconds - 0.25f;
    }

    /// <summary>Standing with nothing to do: a look over the shoulder, a glove, the lantern. And the weapon goes home with a hand on it.</summary>
    private bool PlayAside(bool moving)
    {
        if (moving)
        {
            aside = 0;
            nextAside = Time.time + Random.Range(6f, 14f);
            return false;
        }

        if (aside != 0)
        {
            if (Time.time < asideUntil) return true;

            aside = 0;
            nextAside = Time.time + Random.Range(6f, 14f);
            return false;
        }

        float left = armedUntil - Time.time;
        if (hero != null && left > 0f && left < SheatheTouch && lengths.TryGetValue(Sheathe, out float home) && KianArms.Style != StyleId.Brawler)
        {
            armedUntil = Time.time + SheatheTouch;
            return Begin(Sheathe, home, 0.12f);
        }

        if (left > 0f || known.Count == 0 || Time.time < nextAside) return false;

        int pick = known[Random.Range(0, known.Count)];
        if (pick == lastAside && known.Count > 1) pick = known[(known.IndexOf(pick) + 1) % known.Count];
        lastAside = pick;
        return Begin(pick, lengths.TryGetValue(pick, out float seconds) ? seconds : 4f, 0.35f);
    }

    private bool Begin(int state, float seconds, float blendIn)
    {
        aside = state;
        asideUntil = Time.time + seconds - 0.3f;
        walking = false;
        animator.speed = 1f;
        Fade(state, blendIn);
        return true;
    }

    private float bittenUntil, shudderFrom, shudder;

    private float freeSpeed, stuckSpeed = -1f;

    private void Stick()
    {
        bool stuck = Time.time < bittenUntil;
        if (stuck && (stuckSpeed < 0f || !Mathf.Approximately(animator.speed, stuckSpeed)))
        {
            freeSpeed = animator.speed;
            animator.speed = stuckSpeed = freeSpeed * 0.10f;
        }
        else if (!stuck && stuckSpeed >= 0f)
        {
            if (Mathf.Approximately(animator.speed, stuckSpeed)) animator.speed = freeSpeed;      // Unless a new move has set its own.
            stuckSpeed = -1f;
        }
    }

    /// <summary>Steel meets something: the arm sticks for an instant, and what was struck shakes. Nothing else stops.</summary>
    public void Bite(float seconds, float shake)
    {
        bittenUntil = Time.time + seconds;
        if (shake <= 0f) return;

        shudderFrom = Time.time;
        shudder = Mathf.Clamp(shake * 0.55f, 0.012f, 0.055f);
    }

    public bool Armed => Time.time < armedUntil;
    public Transform Shape => source != null && source.MotionRoot != null ? source.MotionRoot : transform;
    /// <summary>Going the way his back is turned, eyes on the enemy.</summary>
    public bool Backwards { get; private set; }
    private float reverse;           // How far through the step he is while it is played the other way round.
    private bool reversing, ran;
    private float lastSpeed, braking;

    public bool IsStriking => phase == MotionPhase.Strike;

    /// <summary>The clips of one way of fighting. Kian has a set for each; everyone else uses the plain names.</summary>
    private sealed class Manner
    {
        public int Stance, Walk, Run, Rush;
        public readonly List<int> Swings = new List<int>();
    }

    private readonly Dictionary<StyleId, Manner> manners = new Dictionary<StyleId, Manner>();
    private ActionPlayerController hero;

    private Manner Ways()
    {
        if (hero == null || animator == null) return null;

        StyleId style = KianArms.Style;
        if (manners.TryGetValue(style, out Manner known)) return known;

        int Has(string state)
        {
            int hash = Animator.StringToHash(style + state);
            return animator.HasState(0, hash) ? hash : 0;
        }

        Manner manner = new Manner { Stance = Has("Stance"), Walk = Has("Walk"), Run = Has("Run"), Rush = Has("Rush") };
        for (int i = 1; i <= 6 && Has(i.ToString()) != 0; i++) manner.Swings.Add(Has(i.ToString()));
        if (manner.Swings.Count == 0) manner = null;       // The lamp pole, or a being's body.
        manners[style] = manner;
        return manner;
    }

    private int Either(int armed, int plain) => Armed && animator.HasState(0, armed) ? armed : plain;

    private void Start()
    {
        source = GetComponent<IMotionSource>();
        hero = source as ActionPlayerController;
        lastPosition = transform.position;
        if (source == null) enabled = false;
    }

    private void Bind()
    {
        if (Time.time < nextLook || (animator != null && animator.isActiveAndEnabled)) return;

        nextLook = Time.time + 0.25f;       // A new form brings a new model.
        animator = source.MotionRoot.GetComponentInChildren<Animator>();
        if (animator == null) return;

        animator.applyRootMotion = false;   // The CharacterController moves the fighter.
        if (animator.runtimeAnimatorController == null) animator = null;
        strideSync = animator != null ? source.MotionRoot.GetComponentInChildren<StrideSync>() : null;
        blend.Watch(animator);
        manners.Clear();
        if (animator != null) Learn();
        gesture = 0;
        upper = 0f;
        LivingBody.On(gameObject, animator);
    }

    private void LateUpdate()
    {
        float delta = Time.deltaTime;
        if (delta <= 0f || source.MotionRoot == null) return;

        if (animator != null) blend.Update(delta);
        Measure(delta);
        if (source.Phase != phase)
        {
            phase = source.Phase;
            playing = 0;
            if (phase == MotionPhase.Windup)
            {
                stepped = 0f;
                owed = 0f;
            }

            if (phase == MotionPhase.Windup || phase == MotionPhase.Hit) armedUntil = Time.time + StaysArmed;
            RaiseEffects();
        }

        Bind();
        if (phase == MotionPhase.Windup)
        {
            float size = Mathf.Max(0.6f, source.MotionRoot.lossyScale.y);
            CombatVfxKit.Gather(transform.position + Vector3.up * (1.2f * size), size * (source.IsHeavyMove ? 1.3f : 0.8f),
                source.MotionColor, source.PhaseProgress, delta);
        }

        if (animator != null) DriveAnimator();
        if (animator != null) Stick();
        bool onPath = strideSync != null && strideSync.blows.Length > 0 &&
                      (phase == MotionPhase.Windup || phase == MotionPhase.Strike || phase == MotionPhase.Recover);
        Pose(delta, animator == null ? strength : onPath ? 0f : 0.3f * strength);   // Turning a body with planted feet would drag them.
        float shaken = Time.time - shudderFrom;
        if (shudder > 0f && shaken < 0.22f) source.MotionRoot.localPosition += new Vector3(Mathf.Sin(shaken * 210f), 0f, Mathf.Sin(shaken * 170f + 1f) * 0.5f) * (shudder * (1f - shaken / 0.22f));
    }

    private void Measure(float delta)
    {
        Vector3 moved = (transform.position - lastPosition) / delta;
        lastPosition = transform.position;
        float rise = moved.y;
        moved.y = 0f;
        if (moved.sqrMagnitude > 1600f) moved = Vector3.zero;   // A teleport is not a sprint.
        velocity = transform.InverseTransformDirection(moved);
        smoothVelocity = Vector3.Lerp(smoothVelocity, velocity, 1f - Mathf.Exp(-22f * delta));
        float along = smoothVelocity.z, all = smoothVelocity.magnitude;
        if (all < 0.4f) Backwards = false;
        else if (along < -0.45f * all) Backwards = true;
        else if (along > -0.15f * all) Backwards = false;

        // Feet sound by distance covered, so a slow giant and a sprinting man both sound right.
        if (phase != MotionPhase.Move || Mathf.Abs(rise) > 1.5f) return;
        float speed = moved.magnitude;
        float size = Mathf.Max(0.6f, source.MotionRoot.lossyScale.y);
        walked += speed * delta;
        if (walked < (speed > 6f ? 1.95f : speed > 3f ? 1.5f : 0.76f) * size) return;
        walked = 0f;
        WorldSound.Footstep(transform.position, size * (0.8f + speed * 0.12f), size, hero != null);
    }

    // ---------------------------------------------------------------- Clips

    private void DriveAnimator()
    {
        if (phase != MotionPhase.Move)
        {
            gesture = 0;                 // A blow, a dodge or a hit cuts it short.
            aside = 0;
            nextAside = Time.time + 8f;
            if (upper > 0f && animator.layerCount > 1)
            {
                upper = Mathf.MoveTowards(upper, 0f, Time.deltaTime * 12f);
                animator.SetLayerWeight(1, upper);
            }

            animator.speed = 1f;
            walking = false;
            reversing = false;
        }

        switch (phase)
        {
            case MotionPhase.Windup:
                wasWalking = false;
                Scrub(hitMoment * Gather(source.PhaseProgress));
                break;
            case MotionPhase.Strike:
                Scrub(Mathf.Lerp(hitMoment * 1.024f, hitMoment + 0.12f, 1f - Mathf.Pow(1f - source.PhaseProgress, 1.25f)));
                break;
            case MotionPhase.Recover:
                Scrub(Mathf.Lerp(hitMoment + 0.12f, 0.98f, Mathf.SmoothStep(0f, 1f, source.PhaseProgress)));
                break;
            case MotionPhase.Dodge: Fade(Either(DodgeArmed, Dodge), 0.06f); break;
            case MotionPhase.Guard: Fade(Guard, 0.1f); break;
            case MotionPhase.Hit: Fade(Either(HitArmed, Hit), 0.05f); break;
            case MotionPhase.Dead: Fade(Death, 0.1f); break;
            default:
                if (PlayGesture()) break;

                float speed = smoothVelocity.magnitude;
                // Coming to a halt he does not walk for two frames in between: the run is braked, then he stands.
                float brake = (lastSpeed - speed) / Mathf.Max(0.001f, Time.deltaTime);
                lastSpeed = speed;
                braking = Mathf.Lerp(braking, brake, 0.4f);
                bool halting = braking > 7f;
                bool moving = speed > (halting ? 1.5f : 0.4f);
                bool running = moving && !Backwards && (strideSync != null ? strideSync.Runs(speed) : speed > 5.5f);
                if (halting && moving && ran && !Backwards) running = true;
                ran = running;
                Manner ways = Armed ? Ways() : null;
                int gait = ways != null && ways.Stance != 0 && ways.Walk != 0 && ways.Run != 0
                    ? running ? ways.Run : moving ? ways.Walk : ways.Stance
                    : running ? Either(RunArmed, Run) : moving ? Either(WalkArmed, Walk) : Either(Stance, Idle);
                bool flat = running && !Armed && strideSync != null && strideSync.Sprints(speed) && animator.HasState(0, Sprint);
                if (flat) gait = Sprint;
                walking = moving;
                if (PlayAside(moving)) break;

                if (moving && Backwards && !running)
                {
                    StepBack(gait, speed);
                    break;
                }

                if (reversing)
                {
                    reversing = false;
                    playing = 0;
                    blend.Begin(0.16f);
                }

                Fade(gait, moving ? 0.16f : 0.22f);
                animator.speed = !moving || strideSync == null ? 1f : flat ? strideSync.SprintPace(speed) : strideSync.Pace(speed, running);
                break;
        }
    }

    /// <summary>
    /// How far through the clip a wind-up is, 1 being the blow itself. It eases into the coil, holds a beat, then
    /// gathers speed all the way into the hit, so the arm never crosses its whole swing in two or three frames.
    /// </summary>
    private static float Gather(float t)
    {
        if (t < 0.5f) return Mathf.SmoothStep(0f, 0.571f, t / 0.5f);
        if (t < 0.68f) return Mathf.Lerp(0.571f, 0.714f, (t - 0.5f) / 0.18f);
        return 0.714f + 0.31f * Mathf.Pow((t - 0.68f) / 0.32f, 1.3f);
    }

    /// <summary>For fighters without clips: quick into the coil, then a held beat. That pause is what a player learns to read.</summary>
    private static float Coil(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t * 1.25f), 3f);

    private void Scrub(float time)
    {
        int state = source.IsHeavyMove && animator.HasState(0, Heavy)
            ? Heavy
            : Swings[Mathf.Abs(source.MoveVariant) % Swings.Length];
        Manner ways = Ways();
        if (ways != null) state = hero.IsRush && ways.Rush != 0 ? ways.Rush : ways.Swings[Mathf.Abs(source.MoveVariant) % ways.Swings.Count];
        if (!animator.HasState(0, state)) state = Swings[0];
        if (!animator.HasState(0, state)) return;

        if (state != playing) blend.Begin(0.13f);   // Out of whatever the body was doing, never a jump.
        animator.Play(state, 0, time);
        if (strideSync != null && strideSync.TryGetTravel(state, time, out float gone))
        {
            owed += gone - stepped;
            stepped = gone;
        }

        playing = state;
    }

    private void StepBack(int gait, float speed)
    {
        if (!animator.HasState(0, gait)) return;
        if (!reversing || playing != gait)
        {
            if (!reversing) reverse = 0.5f;
            reversing = true;
            playing = gait;
            wasWalking = false;
            blend.Begin(0.16f);
        }

        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        float length = now.shortNameHash == gait && now.length > 0.1f ? now.length * Mathf.Max(0.01f, now.speed * now.speedMultiplier) : 1.06f;
        float pace = strideSync != null ? Mathf.Clamp(speed / (strideSync.walkSpeed * Mathf.Max(0.05f, strideSync.transform.lossyScale.y)), 0.45f, 2.9f) : 1f;
        reverse = Mathf.Repeat(reverse - Time.deltaTime * pace / length, 1f);
        animator.speed = 1f;      // Its length is only known while it is not stopped; the time is set anew every frame.
        animator.Play(gait, 0, reverse);
    }

    private void Fade(int state, float seconds)
    {
        if (state == playing || !animator.HasState(0, state)) return;

        // From one gait into another the same foot stays forward: a walk becomes a run in the middle of a step.
        bool stepping = walking && wasWalking;
        wasWalking = walking;
        playing = state;
        if (stepping)
        {
            AnimatorStateInfo now = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            animator.CrossFade(state, seconds / Mathf.Max(0.1f, now.length), 0, Mathf.Repeat(now.normalizedTime, 1f));
            return;
        }

        animator.CrossFadeInFixedTime(state, seconds, 0, 0f);
    }

    // ---------------------------------------------------------------- Procedural weight

    private void Pose(float delta, float amount)
    {
        Transform root = source.MotionRoot;
        if (root != posed)
        {
            posed = root;
            restPosition = root.localPosition;
            restRotation = root.localRotation;
        }

        if (phase == MotionPhase.Dead) return;   // The owner plays the fall.

        Vector3 move = Vector3.zero;
        Vector3 turn = Vector3.zero;
        float side = source.MoveVariant % 2 == 0 ? 1f : -1f;
        float force = source.IsHeavyMove ? 1.5f : 1f;
        float t = source.PhaseProgress;
        float stiffness = 14f;
        float damping = 1f;

        switch (phase)
        {
            case MotionPhase.Windup:
                float coil = Coil(t);
                move = new Vector3(0f, -0.1f, -0.16f) * (coil * force);
                turn = new Vector3(-9f, 34f * side, 5f * side) * (coil * force);
                break;
            case MotionPhase.Strike:
                move = new Vector3(0f, -0.06f, 0.34f) * force;
                turn = new Vector3(17f, -40f * side, -7f * side) * force;
                stiffness = 42f;     // Arrives within a couple of frames...
                damping = 0.62f;     // ...and carries past, like real mass.
                break;
            case MotionPhase.Recover:
                float settle = 1f - Mathf.SmoothStep(0f, 1f, t);
                move = new Vector3(0f, -0.12f, 0.16f) * (settle * force);
                turn = new Vector3(12f, -22f * side, 0f) * (settle * force);
                stiffness = 9f;
                break;
            case MotionPhase.Guard:
                move = new Vector3(0f, -0.08f, -0.06f);
                turn = new Vector3(4f, 18f, 0f);
                break;
            case MotionPhase.Hit:
                float jolt = 1f - Mathf.Clamp01(t * 1.6f);
                move = new Vector3(0f, -0.05f, -0.2f) * (jolt * force);
                turn = new Vector3(-20f, 10f * side, 8f * side) * (jolt * force);
                stiffness = 30f;
                damping = 0.55f;
                break;
            case MotionPhase.Dodge:
                stiffness = 22f;
                move = Vector3.down * (0.22f * Mathf.Sin(t * Mathf.PI));
                if (animator == null) turn.x = 34f * Mathf.Sin(t * Mathf.PI);
                break;
            default:
                float speed = smoothVelocity.magnitude;
                stride += speed * delta * 1.9f;
                float step = Mathf.Clamp01(speed / 4f);
                move.y = Mathf.Abs(Mathf.Sin(stride)) * 0.055f * step +
                         Mathf.Sin(Time.time * 1.8f) * 0.012f * (1f - step);   // Breathing at rest.
                turn.x = Mathf.Clamp(smoothVelocity.z * 1.3f, -8f, 11f);
                turn.z = Mathf.Clamp(-smoothVelocity.x * 1.6f, -9f, 9f) + Mathf.Sin(stride) * 1.6f * step;
                break;
        }

        // Semi-implicit spring in small steps, so a slow frame cannot make it explode.
        int steps = Mathf.Clamp(Mathf.CeilToInt(delta / 0.008f), 1, 8);
        float dt = Mathf.Min(delta, 0.064f) / steps;
        for (int i = 0; i < steps; i++)
        {
            offsetSpeed += ((move * amount - offset) * (stiffness * stiffness) - offsetSpeed * (2f * damping * stiffness)) * dt;
            offset += offsetSpeed * dt;
            angleSpeed += ((turn * amount - angles) * (stiffness * stiffness) - angleSpeed * (2f * damping * stiffness)) * dt;
            angles += angleSpeed * dt;
        }

        root.localPosition = restPosition + offset * root.localScale.y;
        root.localRotation = restRotation * Quaternion.Euler(angles);
    }

    // ---------------------------------------------------------------- Effects

    private void RaiseEffects()
    {
        float size = Mathf.Max(0.6f, source.MotionRoot.lossyScale.y);
        Vector3 feet = transform.position + Vector3.up * 0.08f;
        WorldSound.Phase(phase, source.IsHeavyMove, transform.position, size, hero != null && Ways() != null ? WorldSound.Arm(KianArms.Style) : hero != null ? "" : "claw");
        switch (phase)
        {
            case MotionPhase.Strike:
                CombatVfxKit.Slash(transform, size, source.MoveVariant, source.IsHeavyMove, source.MotionColor);
                if (source.IsHeavyMove) CombatVfxKit.Dust(feet + transform.forward * (1.2f * size), size * 1.3f, 14);
                break;
            case MotionPhase.Dodge:
                CombatVfxKit.Dust(feet, size * 0.8f, 9);
                break;
            case MotionPhase.Hit:
                CombatVfxKit.Dust(feet, size * 0.6f, 5);
                break;
            case MotionPhase.Dead:
                CombatVfxKit.Dust(feet, size * 1.4f, 18);
                CombatVfxKit.Embers(feet + Vector3.up * size, size, source.MotionColor, 26);
                break;
        }
    }

    private void OnDisable()
    {
        if (posed == null) return;

        posed.localPosition = restPosition;
        posed.localRotation = restRotation;
    }
}

/// <summary>
/// Clips that are scrubbed by hand cannot use the Animator's own cross-fade. This remembers the pose on screen
/// and melts it into the new clip over a few frames. Runs after the Animator, before the next Play.
/// </summary>
public sealed class PoseBlend
{
    private Transform[] bones = new Transform[0];
    private Quaternion[] shown, from;
    private Vector3[] shownPlace, fromPlace;
    private float age, length;

    public void Watch(Animator animator)
    {
        HashSet<Transform> found = new HashSet<Transform>();
        if (animator != null)
        {
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                foreach (Transform bone in skin.bones)
                {
                    if (bone != null) found.Add(bone);
                }
            }
        }

        bones = new Transform[found.Count];
        found.CopyTo(bones);
        shown = new Quaternion[bones.Length];
        from = new Quaternion[bones.Length];
        shownPlace = new Vector3[bones.Length];
        fromPlace = new Vector3[bones.Length];
        length = 0f;
        Remember();
    }

    public void Begin(float seconds)
    {
        if (bones.Length == 0) return;

        shown.CopyTo(from, 0);
        shownPlace.CopyTo(fromPlace, 0);
        age = 0f;
        length = seconds;
    }

    public void Update(float delta)
    {
        if (bones.Length == 0 || bones[0] == null) return;

        if (length > 0f)
        {
            age += delta;
            float t = Mathf.SmoothStep(0f, 1f, age / length);
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localRotation = Quaternion.Slerp(from[i], bones[i].localRotation, t);
                bones[i].localPosition = Vector3.Lerp(fromPlace[i], bones[i].localPosition, t);
            }

            if (age >= length) length = 0f;
        }

        Remember();
    }

    private void Remember()
    {
        for (int i = 0; i < bones.Length; i++)
        {
            shown[i] = bones[i].localRotation;
            shownPlace[i] = bones[i].localPosition;
        }
    }
}
