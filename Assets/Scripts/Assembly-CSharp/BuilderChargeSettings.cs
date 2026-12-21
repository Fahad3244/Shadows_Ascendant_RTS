using UnityEngine;

[CreateAssetMenu(fileName = "BuilderChargeSettings", menuName = "Combat/Builder Charge Settings")]
public class BuilderChargeSettings : ScriptableObject
{
    [Header("Trigger (not final: keep configurable)")]
    public bool keyEnabled = true;
    public KeyCode triggerKey = KeyCode.T;

    [Header("Charge (prototype values)")]
    public float speed = 14f;
    public float acceleration = 80f;
    public float distance = 18f;
    public float maxDuration = 3f;
    public float cooldown = 4f;

    [Header("Impact on units hit")]
    public float hitRadius = 2.2f;
    public float knockback = 5f;
    public float stunSeconds = 2f;

    [Header("Direction rules")]
    [Tooltip("Dot product above this = attack is frontal. Below = side/rear and interrupts the charge.")]
    [Range(-1f, 1f)] public float frontDotThreshold = 0.3f;
    [Tooltip("UNCONFIRMED by design: should a frontal heavy hit still stun the charging Builder? Off = no stun, no knockback.")]
    public bool frontalHeavyCanStun = false;

    [Header("Enemy Builder (AI)")]
    public float aiTriggerMinRange = 6f;
    public float aiTriggerMaxRange = 16f;
    [Tooltip("Enemy charge damage to troops hit. Spec only asks for knockback + stun, so 0.")]
    public float enemyImpactDamage = 0f;

    private static BuilderChargeSettings _active;
    public static BuilderChargeSettings Active
    {
        get
        {
            if (_active == null)
            {
                _active = Resources.Load<BuilderChargeSettings>("BuilderChargeSettings");
                if (_active == null)
                {
                    Debug.LogWarning("[Charge] No BuilderChargeSettings in Resources. Using defaults.");
                    _active = CreateInstance<BuilderChargeSettings>();
                }
            }
            return _active;
        }
    }
}
