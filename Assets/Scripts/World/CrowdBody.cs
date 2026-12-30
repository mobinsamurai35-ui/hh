using UnityEngine;

/// <summary>
/// Gives a citizen a real body. It watches how the citizen moves and plays the matching clip at the matching pace,
/// so the spawner and the walkers do not need to know about animation at all.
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
    private Vector3 last;
    private float speed;
    private float talkUntil;
    private int playing;

    /// <summary>Null when no citizen model has been set up yet; the stand-in is used then.</summary>
    public static CrowdBody Dress(GameObject person, float size, int seed)
    {
        string id = Bodies[Mathf.Abs(seed) % Bodies.Length];
        if (CharacterModelLibrary.Find(id) == null) return null;

        Transform holder = new GameObject("Body").transform;
        holder.SetParent(person.transform, false);
        float tall = id == "citizen_man" ? 1.78f : id == "citizen_woman" ? 1.67f : 1.71f;
        if (CharacterModelLibrary.Dress(holder, id, tall * size) == null) return null;

        CrowdBody body = person.AddComponent<CrowdBody>();
        body.animator = holder.GetComponentInChildren<Animator>();
        body.stride = holder.GetComponentInChildren<StrideSync>();
        if (body.animator != null)
        {
            body.animator.applyRootMotion = false;
            body.animator.cullingMode = AnimatorCullingMode.CullCompletely;
            body.animator.Play(Idle, 0, Random.value);      // Nobody breathes in step.
            LivingBody.On(person, body.animator);
        }

        return body;
    }

    public void Speak(float seconds) => talkUntil = Time.time + seconds;

    private void OnEnable() => last = transform.position;

    private void LateUpdate()
    {
        if (animator == null || Time.deltaTime <= 0f) return;

        Vector3 moved = transform.position - last;
        last = transform.position;
        moved.y = 0f;
        float now = moved.magnitude / Time.deltaTime;
        if (now > 30f) now = 0f;                            // Moved by the spawner, not by foot.
        speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-8f * Time.deltaTime));

        bool moving = speed > 0.25f;
        bool running = moving && (stride != null ? stride.Runs(speed) : speed > 2.6f);
        int wanted = running ? Run : moving ? Walk : Time.time < talkUntil ? Talk : Idle;
        if (wanted != playing && animator.HasState(0, wanted))
        {
            playing = wanted;
            animator.CrossFadeInFixedTime(wanted, 0.25f, 0);
        }

        animator.speed = moving && stride != null ? stride.Pace(speed, running) : 1f;
    }
}
