using System;
using UnityEngine;

/// <summary>
/// Sits on a character prefab and says how fast its walk and run clips cover ground, so its feet do not slide.
/// CombatMotion plays them faster or slower to match the real speed. Without this, clips play at their own pace.
/// </summary>
[DisallowMultipleComponent]
public sealed class StrideSync : MonoBehaviour
{
    [Tooltip("Metres per second of the walk clip, at the model's own size.")]
    [Min(0.1f)] public float walkSpeed = 1.4f;
    [Tooltip("Metres per second of the run clip, at the model's own size.")]
    [Min(0.1f)] public float runSpeed = 4f;
    [Tooltip("Metres per second of the sprint clip. 0: it has none, and the run is played faster.")]
    [Min(0f)] public float sprintSpeed;
    [Tooltip("The model itself. Its size in the world scales both speeds.")]
    public Transform figure;

    [Tooltip("How far the body goes forward during each blow, sampled evenly over its clip. The feet are planted for exactly this.")]
    public Travel[] blows = new Travel[0];

    /// <summary>The path of one blow, in metres at the model's own size.</summary>
    [Serializable]
    public struct Travel
    {
        public string clip;
        public float[] metres;
    }

    /// <summary>Metres gone by this moment of a blow, 0 to 1. False when the clip has no path of its own.</summary>
    public bool TryGetTravel(int clip, float time, out float metres)
    {
        metres = 0f;
        foreach (Travel blow in blows)
        {
            if (Animator.StringToHash(blow.clip) != clip || blow.metres == null || blow.metres.Length < 2) continue;

            float at = Mathf.Clamp01(time) * (blow.metres.Length - 1);
            int i = Mathf.Min((int)at, blow.metres.Length - 2);
            metres = Mathf.Lerp(blow.metres[i], blow.metres[i + 1], at - i) * Size;
            return true;
        }

        return false;
    }

    private float Size => Mathf.Max(0.05f, figure != null ? figure.lossyScale.y : transform.lossyScale.y);

    /// <summary>Changes over where both clips would be equally far from their own pace.</summary>
    public bool Runs(float speed) => speed > Mathf.Sqrt(walkSpeed * runSpeed) * Size;

    public bool Sprints(float speed) => sprintSpeed > 0f && speed > Mathf.Sqrt(runSpeed * sprintSpeed) * Size;
    public float SprintPace(float speed) => Mathf.Clamp(speed / (sprintSpeed * Size), 0.6f, 1.5f);

    public float Pace(float speed, bool running) =>
        Mathf.Clamp(speed / ((running ? runSpeed : walkSpeed) * Size), 0.45f, 1.9f);
}
