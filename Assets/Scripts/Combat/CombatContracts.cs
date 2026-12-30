using System;
using UnityEngine;

/// <summary>Data describing one hit, passed from attacker to target.</summary>
public struct DamageInfo
{
    public float Damage;
    public float PoiseDamage;
    public float Knockback;       // Impulse speed in metres per second.
    public bool IsHeavy;
    public Vector3 Point;         // World-space impact point.
    public Vector3 Direction;     // From attacker towards target.
    public Transform Source;      // Attacker root (used for guard and parry).
}

public interface IDamageable
{
    /// <returns>True if the hit was applied.</returns>
    bool TakeDamage(DamageInfo info);
}

public interface IParryable
{
    void OnParried();
}

public interface IHealthBarSource
{
    float HealthNormalized { get; }
    Vector3 HealthBarAnchor { get; }
}

/// <summary>Tuning for one playable form.</summary>
[Serializable]
public sealed class FormSettings
{
    [NonSerialized] public string BodyId;   // Which being of the model library this is, for its true size.
    public string DisplayName = "Kian";
    public bool IsAwakened;
    public GameObject Prefab;
    public float Scale = 1f;
    public float SpeedMultiplier = 1f;
    public float DamageMultiplier = 1f;
    public bool CanFly;
    public bool PhaseOnRoll;
    public float RollDamage;
}
