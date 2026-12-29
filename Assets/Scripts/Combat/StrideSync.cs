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
    [Tooltip("The model itself. Its size in the world scales both speeds.")]
    public Transform figure;

    private float Size => Mathf.Max(0.05f, figure != null ? figure.lossyScale.y : transform.lossyScale.y);

    /// <summary>Changes over where both clips would be equally far from their own pace.</summary>
    public bool Runs(float speed) => speed > Mathf.Sqrt(walkSpeed * runSpeed) * Size;

    public float Pace(float speed, bool running) =>
        Mathf.Clamp(speed / ((running ? runSpeed : walkSpeed) * Size), 0.45f, 1.9f);
}
