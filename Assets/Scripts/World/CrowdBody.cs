using UnityEngine;

/// <summary>
/// Gives a citizen a real body. It watches how the citizen moves and plays the matching clip at the matching pace, so the walkers do
/// not need to know about animation. What a place has done to its people shows in two things: how they walk, and what they do when
/// they do not (Settle).
/// </summary>
[DisallowMultipleComponent]
public sealed class CrowdBody : MonoBehaviour
{
    private static readonly string[] Bodies = { "citizen_man", "citizen_woman", "citizen_elder", "citizen_worker" };
    private static readonly int Idle = Animator.StringToHash("Idle");
    private static readonly int Walk = Animator.StringToHash("Walk");
    private static readonly int Run = Animator.StringToHash("Run");
    private static readonly int Talk = Animator.StringToHash("Talk");

    private Animator animator;
    private StrideSync stride;
    private LivingBody life;
    private Vector3 last;
    private float speed;
    private float talkUntil;
    private int playing;
    private int walk = Walk;
    private float walkSpeed;          // Metres a second the walk was made for. 0: the figure's own.
    private int still;                // What he does instead of standing about. 0: nothing in particular.
    private float tempo = 1f;

    /// <summary>Null when no citizen model has been set up yet; the stand-in is used then.</summary>
    public static CrowdBody Dress(GameObject person, float size, int seed) => Dress(person, Bodies[Mathf.Abs(seed) % Bodies.Length], size);

    public static CrowdBody Dress(GameObject person, string id, float size)
    {
        if (CharacterModelLibrary.Find(id) == null) return null;

        Transform holder = new GameObject("Body").transform;
        holder.SetParent(person.transform, false);
        float tall = id == "court_lord" ? 2.02f : id == "court_lady" ? 1.76f : id == "citizen_man" ? 1.78f : id == "citizen_woman" ? 1.67f : 1.71f;       // With the hat.
        if (CharacterModelLibrary.Dress(holder, id, tall * size) == null) return null;

        CrowdBody body = person.AddComponent<CrowdBody>();
        body.animator = holder.GetComponentInChildren<Animator>();
        body.stride = holder.GetComponentInChildren<StrideSync>();
        body.tempo = Random.Range(0.88f, 1.12f);
        if (body.animator != null)
        {
            body.animator.applyRootMotion = false;
            body.animator.cullingMode = AnimatorCullingMode.CullCompletely;
            body.animator.Play(Idle, 0, Random.value);      // Nobody breathes in step.
            LivingBody.On(person, body.animator);
            body.life = person.GetComponent<LivingBody>();
        }

        return body;
    }

    public void Speak(float seconds) => talkUntil = Time.time + seconds;

    /// <summary>How he goes: "Walk", "SadWalk", "HappyWalk", "ProudWalk".</summary>
    public void Gait(string clip, float metresPerSecond)
    {
        int state = Animator.StringToHash(clip);
        bool has = animator != null && animator.HasState(0, state);
        walk = has ? state : Walk;
        walkSpeed = has ? metresPerSecond : 0f;
    }

    /// <summary>Sits, lies, grieves, bows, dances: one thing, for as long as he is left alone. Null lets him go again.</summary>
    public void Settle(string clip, bool onTheGround = false)
    {
        int state = string.IsNullOrEmpty(clip) ? 0 : Animator.StringToHash(clip);
        still = state != 0 && animator != null && animator.HasState(0, state) ? state : 0;
        if (life != null) life.enabled = still == 0 || !onTheGround;       // Feet are not looked after while he lies on his side.
    }

    private void OnEnable()
    {
        last = transform.position;
        playing = 0;                  // An animator that was switched off has forgotten what it was doing.
    }

    private void LateUpdate()
    {
        if (animator == null || Time.deltaTime <= 0f) return;

        Vector3 moved = transform.position - last;
        last = transform.position;
        moved.y = 0f;
        float now = moved.magnitude / Time.deltaTime;
        if (now > 30f) now = 0f;                            // Moved by the spawner, not by foot.
        speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-8f * Time.deltaTime));

        bool moving = speed > 0.2f;
        if (still != 0 && !moving)
        {
            Play(still, 0.9f);
            animator.speed = tempo;
            return;
        }

        bool running = moving && (stride != null ? stride.Runs(speed) : speed > 2.6f);
        Play(running ? Run : moving ? walk : Time.time < talkUntil ? Talk : Idle, 0.25f);
        animator.speed = !moving || stride == null ? 1f
            : !running && walkSpeed > 0f ? Mathf.Clamp(speed / (walkSpeed * Mathf.Max(0.05f, animator.transform.lossyScale.y)), 0.45f, 1.9f) : stride.Pace(speed, running);
    }

    private void Play(int wanted, float seconds)
    {
        if (wanted == playing || !animator.HasState(0, wanted)) return;

        bool first = playing == 0;
        playing = wanted;
        if (first) animator.Play(wanted, 0, Random.value);
        else animator.CrossFadeInFixedTime(wanted, seconds, 0, wanted == still ? Random.value * 2f : 0f);
    }
}
