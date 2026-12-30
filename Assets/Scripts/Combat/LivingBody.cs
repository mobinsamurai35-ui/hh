using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a clip cannot know. Clips are made on a flat floor for a man alone; this is added on top of them, every frame the screen
/// shows: feet find the real ground and the hips come down to them, the body leans into a start and swings out of a stop,
/// the head goes to whoever matters, breath grows heavy after work, and cloth, wings and tails trail behind every change of pace.
/// It never moves the collider and never changes when a blow lands.
/// </summary>
[DefaultExecutionOrder(190)]
[DisallowMultipleComponent]
public sealed class LivingBody : MonoBehaviour
{
    private const float FootReach = 0.42f;       // Metres at the model's own size that a foot may go up or down.
    private const float Near = 34f;              // Metres from the camera within which any of this is seen.

    private sealed class Bone
    {
        public Transform At;
        public Quaternion Clip, Given;           // What the clip said, and what was written over it.
        public Vector3 ClipPlace, GivenPlace;
    }

    private sealed class Leg
    {
        public Bone Thigh, Shin, Foot;
        public float Ground;                     // How far the floor under this foot is above the body's own floor.
        public Vector3 Normal = Vector3.up;
        public Vector3 Place;
        public Quaternion Sole;
        public Vector3 Pin, Slip;                // Where it was put down, and how far the clip has wandered from there.
        public Transform Toes;
        public Vector3 Ball, Was;
        public bool Down;
        public float Stepping, Takes = 0.3f, Lift, Rests;    // A small step that brings the foot back under him.
        public Vector3 From;
        public float Lowest = 9f;
    }

    private sealed class Loose
    {
        public Bone Bone;
        public Transform End;
        public float Give, Beat, Calm;
        public Vector3 Bent, Speed;              // Sideways push on the end of it, in the world.
        public float Seed;
    }

    private readonly List<Bone> bones = new List<Bone>();
    private readonly List<Leg> legs = new List<Leg>();
    private readonly List<Loose> loose = new List<Loose>();
    private readonly RaycastHit[] hits = new RaycastHit[6];
    private Bone hips, spine, chest, neck, head, shoulderL, shoulderR;
    private Animator animator;
    private Renderer[] seen = System.Array.Empty<Renderer>();
    private Transform root;
    private IMotionSource source;
    private ActionPlayerController hero;
    private CharacterController mover;
    private Transform gaze;
    private float nextGaze;
    private Vector3 lastPlace, pace, push;       // Pace and its change, in the world.
    private float lastYaw, turning;
    private Vector3 lean, leanSpeed;             // x forward, y yaw, z sideways, degrees.
    private Vector2 look;
    private float lookWeight;
    private float heading;                       // Degrees the legs are turned out of the way he faces.
    private CombatMotion motion;
    private float effort, breath;
    private float drop;
    private Vector3 chestAhead = Vector3.forward;
    private int floor;

    public static void On(GameObject host, Animator animator)
    {
        if (animator == null) return;
        if (!host.TryGetComponent(out LivingBody body)) body = host.AddComponent<LivingBody>();
        body.Read(animator);
    }

    private void Awake()
    {
        source = GetComponent<IMotionSource>();
        hero = GetComponent<ActionPlayerController>();
        mover = GetComponent<CharacterController>();
        motion = GetComponent<CombatMotion>();
        floor = Physics.DefaultRaycastLayers;
        foreach (string layer in new[] { "Player", "Enemy" })
        {
            int index = LayerMask.NameToLayer(layer);
            if (index >= 0) floor &= ~(1 << index);
        }

        lastPlace = transform.position;
        lastYaw = transform.eulerAngles.y;
    }

    private void Read(Animator from)
    {
        if (from == animator) return;

        animator = from;
        root = from.transform;
        seen = from.GetComponentsInChildren<SkinnedMeshRenderer>();
        bones.Clear();
        loose.Clear();
        Dictionary<string, Transform> named = new Dictionary<string, Transform>();
        foreach (Transform part in from.GetComponentsInChildren<Transform>(true)) named[part.name] = part;

        Bone Get(string name)
        {
            if (!named.TryGetValue(name, out Transform at)) return null;
            Bone bone = new Bone { At = at, Clip = at.localRotation, Given = at.localRotation, ClipPlace = at.localPosition, GivenPlace = at.localPosition };
            bones.Add(bone);
            return bone;
        }

        // Parents before children: every turn is laid on the one above it.
        hips = Get("Hips");
        spine = Get("Spine");
        chest = Get("Chest");
        neck = Get("Neck");
        head = Get("Head");
        shoulderL = Get("Shoulder_L");
        shoulderR = Get("Shoulder_R");
        if (chest != null) chestAhead = chest.At.InverseTransformDirection(transform.forward);
        legs.Clear();
        foreach (string name in new[] { "Thigh_L", "Thigh_R", "FThigh_L", "FThigh_R" })       // Two legs, or four.
        {
            Leg leg = new Leg { Thigh = Get(name), Shin = Get(name.Replace("Thigh", "Shin")), Foot = Get(name.Replace("Thigh", "Foot")) };
            named.TryGetValue(name.Replace("Thigh", "Toes"), out leg.Toes);
            if (leg.Thigh != null && leg.Shin != null && leg.Foot != null) legs.Add(leg);
        }

        void Hang(string name, string end, float give, float beat, float calm)
        {
            Bone bone = Get(name);
            if (bone == null) return;
            Transform tip = end != null && named.TryGetValue(end, out Transform found) ? found : null;
            loose.Add(new Loose { Bone = bone, End = tip, Give = give, Beat = beat, Calm = calm, Seed = loose.Count * 7.3f });
        }

        foreach (string side in new[] { "_L", "_R" })
        {
            foreach (string cloth in new[] { "SkirtF", "SkirtS", "SkirtB" })
            {
                Hang(cloth + "1" + side, cloth + "2" + side, 0.030f, 2.3f, 0.42f);
                Hang(cloth + "2" + side, null, 0.055f, 1.8f, 0.34f);
            }

            Hang("Wing" + side, "WingTip" + side, 0.022f, 2.2f, 0.4f);
            Hang("WingTip" + side, null, 0.040f, 1.7f, 0.32f);
        }

        Hang("Lantern", null, 0.085f, 1.55f, 0.16f);      // On a hook: it lags, swings past and takes its time to settle.
        Hang("Streamer", null, 0.075f, 1.3f, 0.28f);
        Hang("Tail1", "Tail2", 0.022f, 1.9f, 0.42f);
        Hang("Tail2", "Tail3", 0.038f, 1.6f, 0.36f);
        Hang("Tail3", null, 0.055f, 1.3f, 0.3f);
    }

    private void LateUpdate()
    {
        if (animator == null || hips == null || root == null) return;

        float delta = Time.deltaTime;
        Measure(delta);
        Camera view = Camera.main;
        bool shown = view != null && (view.transform.position - transform.position).sqrMagnitude < Near * Near && Seen();
        Restore();
        if (!shown || !animator.isActiveAndEnabled) return;

        MotionPhase phase = source != null ? source.Phase : MotionPhase.Move;
        if (phase != MotionPhase.Dead)
        {
            Steer(delta, phase);
            foreach (Leg leg in legs)          // Where the step itself puts them. Leaning and breathing happen above the feet.
            {
                leg.Place = leg.Foot.At.position;
                leg.Ball = leg.Toes != null ? leg.Toes.position : leg.Place;
                leg.Sole = leg.Foot.At.rotation;
            }

            Weight(delta);
            Breathe(delta, phase);
            Look(delta, phase);
        }

        Trail(delta);
        Feet(delta, phase);
        foreach (Bone bone in bones)
        {
            bone.Given = bone.At.localRotation;
            bone.GivenPlace = bone.At.localPosition;
        }

#if UNITY_EDITOR
        Watched?.Invoke(this);
#endif
    }

    /// <summary>Any part of him will do: the first mesh may be a weapon that is put away.</summary>
    private bool Seen()
    {
        foreach (Renderer part in seen)
        {
            if (part != null && part.isVisible) return true;
        }

        return false;
    }

#if UNITY_EDITOR
    /// <summary>For the self test: called with the finished pose of every frame.</summary>
    public static System.Action<LivingBody> Watched;

    /// <summary>For the self test: what keeps this body from living.</summary>
    public string Trouble()
    {
        Camera view = Camera.main;
        return "enabled " + isActiveAndEnabled + ", animator " + (animator == null ? "none" : animator.name + " " + animator.isActiveAndEnabled) + ", hips " + (hips != null) + ", root " + (root != null) +
            ", meshes " + seen.Length + " seen " + System.Array.FindAll(seen, part => part != null && part.isVisible).Length + ", legs " + legs.Count + ", loose " + loose.Count +
            ", camera " + (view == null ? "none" : (view.transform.position - transform.position).magnitude.ToString("0.0") + " m");
    }
#endif

    /// <summary>Back to what the clip says, whether or not the Animator has written this frame (it does not while paused).</summary>
    private void Restore()
    {
        bool written = false;
        foreach (Bone bone in bones)
        {
            if (bone.At == null) return;
            Quaternion now = bone.At.localRotation;
            Quaternion was = bone.Given;
            if (now.x == was.x && now.y == was.y && now.z == was.z && now.w == was.w) continue;
            written = true;
            break;
        }

        foreach (Bone bone in bones)
        {
            if (written)
            {
                bone.Clip = bone.At.localRotation;
                bone.ClipPlace = bone.At.localPosition;
            }
            else
            {
                bone.At.localRotation = bone.Clip;
                bone.At.localPosition = bone.ClipPlace;
            }
        }
    }

    private void Measure(float delta)
    {
        if (delta <= 0f) return;

        Vector3 now = (transform.position - lastPlace) / delta;
        lastPlace = transform.position;
        float yaw = transform.eulerAngles.y;
        float spin = Mathf.DeltaAngle(lastYaw, yaw) / delta;
        lastYaw = yaw;
        if (now.sqrMagnitude > 1600f) now = Vector3.zero;     // Moved by the story, not by legs.

        Vector3 before = pace;
        pace = Vector3.Lerp(pace, now, 1f - Mathf.Exp(-14f * delta));
        push = Vector3.Lerp(push, Vector3.ClampMagnitude((pace - before) / delta, 40f), 1f - Mathf.Exp(-18f * delta));
        turning = Mathf.Lerp(turning, Mathf.Clamp(spin, -420f, 420f), 1f - Mathf.Exp(-9f * delta));
    }

    private static void Turn(Bone bone, Vector3 axis, float degrees)
    {
        if (bone != null) bone.At.rotation = Quaternion.AngleAxis(degrees, axis) * bone.At.rotation;
    }

    /// <summary>
    /// With his eyes on an enemy he moves every way at once, but legs only step forwards. So the hips turn to where he is going and
    /// the waist turns back, as anyone does who walks sideways while watching something.
    /// </summary>
    private void Steer(float delta, MotionPhase phase)
    {
        float goal = 0f;
        Vector3 going = transform.InverseTransformDirection(pace);
        going.y = 0f;
        if ((phase == MotionPhase.Move || phase == MotionPhase.Guard) && going.sqrMagnitude > 0.36f && legs.Count == 2)
        {
            goal = Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg;
            if (motion != null && motion.Backwards) goal = Mathf.DeltaAngle(180f, goal);
            goal = Mathf.Clamp(goal, -94f, 94f);
        }

        heading = Mathf.LerpAngle(heading, goal, 1f - Mathf.Exp(-11f * delta));
        if (Mathf.Abs(heading) < 0.2f) return;
        Turn(hips, Vector3.up, heading);
        Turn(spine, Vector3.up, -heading * 0.45f);
        Turn(chest, Vector3.up, -heading * 0.55f);
    }

    /// <summary>A start pulls the chest forward, a stop throws it back a little past straight, a turn is leaned into.</summary>
    private void Weight(float delta)
    {
        Vector3 way = transform.InverseTransformDirection(push);
        Vector3 going = transform.InverseTransformDirection(pace);
        float fast = Mathf.Clamp01(new Vector2(going.x, going.z).magnitude / 6f);
        Vector3 goal = new Vector3(Mathf.Clamp(way.z * 0.75f, -13f, 13f), Mathf.Clamp(turning * 0.05f, -16f, 16f),
            Mathf.Clamp(way.x * 0.55f, -9f, 9f) + Mathf.Clamp(turning * 0.028f, -9f, 9f) * fast);
        Spring(ref lean, ref leanSpeed, goal, 2.1f, 0.52f, delta);

        Vector3 right = transform.right;
        Vector3 ahead = transform.forward;
        Turn(hips, right, lean.x * 0.22f);
        Turn(hips, ahead, -lean.z * 0.35f);
        Turn(spine, right, lean.x * 0.34f);
        Turn(spine, ahead, -lean.z * 0.35f);
        Turn(chest, right, lean.x * 0.34f);
        Turn(chest, Vector3.up, lean.y * 0.35f);
        Turn(neck, right, -lean.x * 0.45f);
        Turn(head, right, -lean.x * 0.40f);
        Turn(head, Vector3.up, lean.y * 0.65f);           // The eyes go round a corner before the feet do.
        Turn(head, ahead, lean.z * 0.45f);
    }

    private static void Spring(ref Vector3 at, ref Vector3 speed, Vector3 goal, float beat, float calm, float delta)
    {
        float w = 6.2832f * beat;
        int steps = Mathf.Clamp(Mathf.CeilToInt(delta / 0.006f), 1, 10);
        float dt = Mathf.Min(delta, 0.06f) / steps;
        for (int i = 0; i < steps; i++)
        {
            speed += ((goal - at) * (w * w) - speed * (2f * calm * w)) * dt;
            at += speed * dt;
        }
    }

    private void Breathe(float delta, MotionPhase phase)
    {
        float work = phase == MotionPhase.Windup || phase == MotionPhase.Strike ? 0.34f : phase == MotionPhase.Dodge ? 0.4f
            : pace.sqrMagnitude > 36f ? 0.11f : pace.sqrMagnitude > 9f ? 0.02f : -0.09f;
        effort = Mathf.Clamp01(effort + work * delta);
        breath += delta * Mathf.Lerp(0.27f, 0.85f, effort) * 6.2832f;
        float air = Mathf.Sin(breath) + 0.22f * Mathf.Sin(breath * 2f + 0.6f);
        float deep = Mathf.Lerp(0.55f, 3.1f, effort * effort);
        Vector3 right = transform.right;
        Turn(chest, right, -air * deep);
        Turn(neck, right, air * deep * 0.75f);
        Turn(shoulderL, transform.forward, -air * deep * 0.7f);
        Turn(shoulderR, transform.forward, air * deep * 0.7f);
    }

    private void Look(float delta, MotionPhase phase)
    {
        if (head == null) return;

        if (Time.time >= nextGaze)
        {
            nextGaze = Time.time + 0.3f;
            gaze = Whom();
        }

        Vector2 goal = Vector2.zero;
        float wish = 0f;
        if (gaze != null && gaze.gameObject.activeInHierarchy)
        {
            float tall = gaze.TryGetComponent(out CharacterController other) ? other.height * 0.86f : 1.5f;
            Vector3 to = transform.InverseTransformDirection(gaze.position + Vector3.up * tall - head.At.position);
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            if (Mathf.Abs(yaw) < 112f)            // Behind him he only listens.
            {
                goal = new Vector2(Mathf.Clamp(yaw, -64f, 64f), Mathf.Clamp(pitch, -30f, 26f));
                wish = phase == MotionPhase.Strike || phase == MotionPhase.Dodge || phase == MotionPhase.Hit ? 0.15f
                    : phase == MotionPhase.Windup ? 0.45f : phase == MotionPhase.Recover ? 0.5f : 0.8f;
            }
        }

        lookWeight = Mathf.MoveTowards(lookWeight, wish, delta * 2.6f);
        look = Vector2.Lerp(look, goal, 1f - Mathf.Exp(-7f * delta));
        if (lookWeight < 0.01f) return;

        // Only what the clip has not already turned: he looks at it, he does not add to it.
        Vector3 facing = transform.InverseTransformDirection(chest != null ? chest.At.TransformDirection(chestAhead) : transform.forward);
        float has = Mathf.Abs(facing.z) + Mathf.Abs(facing.x) > 0.3f ? Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg : 0f;
        float turn = Mathf.Clamp(look.x - has * 0.7f, -70f, 70f) * lookWeight;
        float nod = look.y * lookWeight;
        Turn(chest, Vector3.up, turn * 0.12f);
        Turn(neck, Vector3.up, turn * 0.30f);
        Turn(neck, transform.right, nod * 0.35f);
        Turn(head, Vector3.up, turn * 0.58f);
        Turn(head, transform.right, nod * 0.60f);
    }

    private Transform Whom()
    {
        if (hero != null)
        {
            if (hero.LockedTarget != null) return hero.LockedTarget;

            Transform best = null;
            float nearest = 13f * 13f;
            foreach (Collider body in Physics.OverlapSphere(transform.position, 13f, CombatUtility.EnemyMask(), QueryTriggerInteraction.Ignore))
            {
                float far = (body.transform.position - transform.position).sqrMagnitude;
                if (far >= nearest) continue;
                nearest = far;
                best = body.transform;
            }

            return best;
        }

        ActionPlayerController him = ActionPlayerController.Current;
        if (him == null) return null;
        float reach = source != null ? 16f : 4.5f;        // People on the street only look when he is close.
        return (him.transform.position - transform.position).sqrMagnitude < reach * reach ? him.transform : null;
    }

    /// <summary>Cloth, wings and tails: left behind by every change of pace, swung out by a turn, stirred by the wind.</summary>
    private void Trail(float delta)
    {
        if (loose.Count == 0) return;

        float size = Mathf.Max(0.3f, root.lossyScale.y);
        float time = Time.time;
        foreach (Loose part in loose)
        {
            Transform at = part.Bone.At;
            Vector3 along = part.End != null ? part.End.position - at.position : at.up * (0.35f * size);
            if (along.sqrMagnitude < 1e-6f) continue;

            Vector3 arm = at.position - transform.position;
            Vector3 swing = Vector3.Cross(Vector3.up, arm) * (turning * Mathf.Deg2Rad);          // How fast this spot is carried round.
            float gust = Mathf.PerlinNoise(time * 0.55f + transform.position.x * 0.05f, part.Seed) - 0.42f;
            Vector3 wind = new Vector3(0.8f, 0f, 0.35f) * (gust * 2.2f) + new Vector3(Mathf.PerlinNoise(time * 1.7f, part.Seed + 3f) - 0.5f, 0f, Mathf.PerlinNoise(time * 1.9f, part.Seed + 9f) - 0.5f) * 1.1f;
            Vector3 goal = (-push * 0.55f - pace * 0.45f - swing * 1.7f + wind) * part.Give;
            goal.y = Mathf.Clamp(-pace.y * part.Give, -0.3f, 0.5f);
            Spring(ref part.Bent, ref part.Speed, Vector3.ClampMagnitude(goal, 0.62f), part.Beat, part.Calm, delta);
            Vector3 way = along.normalized;
            at.rotation = Quaternion.FromToRotation(way, (way + part.Bent).normalized) * at.rotation;
        }
    }

    // ---------------------------------------------------------------- Feet

    private void Feet(float delta, MotionPhase phase)
    {
        if (legs.Count == 0) return;

        float size = Mathf.Max(0.3f, root.lossyScale.y);
        float reach = FootReach * size;
        float own = transform.position.y;
        bool standing = phase != MotionPhase.Dead && (mover == null || mover.isGrounded || Mathf.Abs(pace.y) < 2.5f && Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, 0.7f, floor, QueryTriggerInteraction.Ignore));
        float ease = delta > 0f ? 1f - Mathf.Exp(-16f * delta) : 0f;
        float lowest = reach;
        float most = 0f;
        foreach (Leg leg in legs)
        {
            float goal = 0f;
            Vector3 normal = Vector3.up;
            if (standing && Under(phase == MotionPhase.Dead ? leg.Foot.At.position : leg.Place, own, reach, out RaycastHit hit))
            {
                goal = Mathf.Clamp(hit.point.y - own, -reach, reach);
                normal = hit.normal.y > 0.6f ? hit.normal : Vector3.up;
            }

            leg.Ground = Mathf.Lerp(leg.Ground, goal, ease);
            leg.Normal = Vector3.Slerp(leg.Normal, normal, ease);
            if (phase == MotionPhase.Dead)
            {
                leg.Place = leg.Foot.At.position;
                leg.Sole = leg.Foot.At.rotation;
                leg.Ball = leg.Place;
            }

            most = Mathf.Max(most, Hold(leg, own, size, delta, phase, standing));
            lowest = Mathf.Min(lowest, leg.Ground);
            most = Mathf.Max(most, Mathf.Abs(leg.Ground));
        }

        // The hips go down to the lower foot; the other knee bends.
        drop = Mathf.Lerp(drop, Mathf.Clamp(lowest, -reach, reach * 0.35f), ease);
        if (Mathf.Abs(drop) < 0.002f && most < 0.002f) return;

        hips.At.position += Vector3.up * drop;
        foreach (Leg leg in legs) Plant(leg, leg.Place + Vector3.up * (leg.Ground + leg.Lift) + leg.Slip, leg.Sole, leg.Place.y - own, size);
    }

    /// <summary>
    /// A foot that is down stays down exactly where the ball of it touched, whatever the clip or the speed says; the heel may still come
    /// up over it. It lets go when the step lifts it. If the leg would have to stretch, or he stands with a foot left somewhere odd, he
    /// takes a small step instead of dragging it. Returns how far it is being held away from the clip.
    /// </summary>
    private float Hold(Leg leg, float own, float size, float delta, MotionPhase phase, bool standing)
    {
        Vector3 ball = leg.Ball;
        Vector3 went = ball + leg.Slip - leg.Was;
        leg.Was = ball + leg.Slip;
        went.y = 0f;
        float swings = delta > 0f ? went.magnitude / (delta * size) : 0f;
        float high = ball.y - own;
        leg.Lowest = Mathf.Min(leg.Lowest + (pace.sqrMagnitude > 1f ? 0.05f : 0.004f) * delta, high);
        bool down = standing && phase != MotionPhase.Dodge && phase != MotionPhase.Dead && high < leg.Lowest + (leg.Down ? 0.034f : 0.026f) * size;
        if (!down)
        {
            leg.Down = false;
            // A foot on its way somewhere clears the ground, even while one clip is still turning into another.
            float clear = standing && phase != MotionPhase.Dodge && phase != MotionPhase.Dead ? Mathf.Clamp01((swings - 0.7f) / 2.5f) * 0.065f * size : 0f;
            leg.Lift = Mathf.MoveTowards(leg.Lift, Mathf.Max(0f, clear - (high - leg.Lowest)), delta * 1.1f * size);
            leg.Stepping = 0f;
            leg.Slip *= Mathf.Exp(-13f * delta);
            return leg.Slip.magnitude + leg.Lift;
        }

        if (leg.Stepping > 0f)
        {
            leg.Stepping -= delta / leg.Takes;
            float t = 1f - Mathf.Clamp01(leg.Stepping);
            leg.Slip = Vector3.Lerp(leg.From, Vector3.zero, t * t * (3f - 2f * t));
            leg.Lift = Mathf.Sin(t * Mathf.PI) * (0.03f + 0.16f * leg.From.magnitude);
            if (leg.Stepping > 0f) return leg.Slip.magnitude + leg.Lift;
            leg.Lift = 0f;
            leg.Down = false;
        }

        if (!leg.Down)
        {
            leg.Down = true;
            leg.Pin = ball + leg.Slip;
            leg.Rests = 0f;
        }

        Vector3 slip = leg.Pin - ball;
        slip.y = 0f;
        leg.Slip = slip;
        bool still = pace.sqrMagnitude < 0.2f && (phase == MotionPhase.Move || phase == MotionPhase.Guard);
        leg.Rests = still ? leg.Rests + delta : 0f;
        bool others = false;
        foreach (Leg other in legs) others |= other != leg && other.Stepping > 0f;
        float far = slip.magnitude / size;
        if (far > 0.34f || far > 0.06f && leg.Rests > 0.10f && !others)
        {
            leg.Stepping = 1f;
            leg.From = Vector3.ClampMagnitude(slip, 0.5f * size);
            leg.Takes = still ? 0.30f : 0.15f;
        }

        return slip.magnitude;
    }

    private bool Under(Vector3 foot, float own, float reach, out RaycastHit best)
    {
        best = default;
        int count = Physics.RaycastNonAlloc(new Vector3(foot.x, own + reach + 0.05f, foot.z), Vector3.down, hits, reach * 2f + 0.1f, floor, QueryTriggerInteraction.Ignore);
        bool any = false;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.IsChildOf(transform) || any && hits[i].point.y <= best.point.y) continue;
            best = hits[i];
            any = true;
        }

        return any;
    }

    private void Plant(Leg leg, Vector3 goal, Quaternion turn, float high, float size)
    {
        Transform thigh = leg.Thigh.At, shin = leg.Shin.At, foot = leg.Foot.At;
        Vector3 hip = thigh.position;
        float a = Vector3.Distance(hip, shin.position);
        float b = Vector3.Distance(shin.position, foot.position);
        Vector3 way = goal - hip;
        float far = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.9985f);
        way.Normalize();
        Vector3 bend = Vector3.ProjectOnPlane(shin.position - hip, way);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(transform.forward, way);
        bend.Normalize();
        float cos = Mathf.Clamp((a * a + far * far - b * b) / (2f * a * far), -1f, 1f);
        Vector3 knee = hip + way * (a * cos) + bend * (a * Mathf.Sqrt(1f - cos * cos));
        thigh.rotation = Quaternion.FromToRotation(shin.position - hip, knee - hip) * thigh.rotation;
        shin.rotation = Quaternion.FromToRotation(foot.position - shin.position, hip + way * far - shin.position) * shin.rotation;

        // The sole lies on the slope while it is down, and lets go of it as the foot comes up.
        float down = 1f - Mathf.Clamp01((high - 0.10f * size) / (0.16f * size));
        foot.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, leg.Normal), down) * turn;
    }
}
