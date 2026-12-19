using UnityEngine;

[CreateAssetMenu(fileName = "OverthrowSettings", menuName = "Combat/Overthrow Settings")]
public class OverthrowSettings : ScriptableObject
{
    [Header("Countdown (prototype values, not final)")]
    [Min(0.1f)] public float countdownSeconds = 6.5f;
    [Tooltip("Warning appears when this many seconds remain.")]
    [Min(0f)] public float warningRemainingSeconds = 1.5f;

    [Header("Damage contribution (per tick, applied to the target while the countdown runs)")]
    [Tooltip("Value of the first attacker. 0 = the first attacker only establishes the Overthrow.")]
    public float damageFirstAttacker = 0f;
    public float damagePerExtraAttacker = 3f;
    [Min(0.1f)] public float damageTickSeconds = 1f;

    [Header("Enemy Overthrow: thrown troops")]
    public float throwDamage = 15f;
    public float throwKnockback = 4f;
    public float throwStun = 2.5f;

    [Header("Player Overthrow: thrown enemies (no damage to Player)")]
    public float playerThrowKnockback = 4f;
    public float playerThrowStun = 2.5f;

    [Header("Recovery")]
    [Tooltip("Seconds before a new countdown can start on the same target after a resolve.")]
    public float postResolveCooldown = 1.5f;

    private static OverthrowSettings _active;

    // One global asset: Assets/Resources/OverthrowSettings.asset. Falls back to defaults if missing.
    public static OverthrowSettings Active
    {
        get
        {
            if (_active == null)
            {
                _active = Resources.Load<OverthrowSettings>("OverthrowSettings");
                if (_active == null)
                {
                    Debug.LogWarning("[Overthrow] No OverthrowSettings in Resources. Using defaults.");
                    _active = CreateInstance<OverthrowSettings>();
                }
            }
            return _active;
        }
    }
}
