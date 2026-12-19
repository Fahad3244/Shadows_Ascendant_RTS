using System;
using UnityEngine;

public enum OverthrowState { None, AwaitingRecovery, Countdown, Warning, Cancelled, Resolved }

// One Overthrow countdown per target. Auto-added to every EnemyBase.
[DisallowMultipleComponent]
public class OverthrowController : MonoBehaviour
{
    public static event Action<OverthrowController> Started;
    public static event Action<OverthrowController> WarningStarted;
    public static event Action<OverthrowController> Cancelled;
    public static event Action<OverthrowController> Resolved;

    public static readonly System.Collections.Generic.List<OverthrowController> All = new System.Collections.Generic.List<OverthrowController>();

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
        AttachableTarget.Detached += OnDetached;
    }

    public OverthrowState State { get; private set; } = OverthrowState.None;
    public float Remaining { get; private set; }
    public float FirstAttachTime { get; private set; }
    public int AttackerCount => _player != null ? _player.OccupiedCount() : (_troop != null ? _troop.AttachedEnemyCount : (_target != null ? _target.AttachedCount : 0));

    // True from the warning point until the Overthrow ends. Stays true (paused) while stunned.
    public bool WarningVisible
    {
        get
        {
            if (State == OverthrowState.Warning) return true;
            OverthrowSettings s = OverthrowSettings.Active;
            return State == OverthrowState.AwaitingRecovery && Remaining > 0f && Remaining <= Mathf.Min(s.warningRemainingSeconds, s.countdownSeconds);
        }
    }

    public float WarningProgress01   // 0 at the warning point, 1 at zero
    {
        get
        {
            OverthrowSettings s = OverthrowSettings.Active;
            float w = Mathf.Max(0.01f, Mathf.Min(s.warningRemainingSeconds, s.countdownSeconds));
            return Mathf.Clamp01(1f - Remaining / w);
        }
    }

    public Vector3 WarningAnchor
    {
        get
        {
            Renderer[] rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return transform.position + Vector3.up * 3f;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return new Vector3(transform.position.x, b.max.y + 1.2f, transform.position.z);
        }
    }

    private AttachableTarget _target;
    private EnemyBase _enemy;
    private Health _health;
    private PlayerAttachment _player;
    private UnitAgent _troop;
    private readonly System.Collections.Generic.List<EnemyBase> _tmpEnemies = new System.Collections.Generic.List<EnemyBase>();
    private float _cooldownUntil;
    private bool _glowOn;
    private float _dmgTimer;

    private bool TargetStunned => _troop != null ? _troop.CurrentStateEnum == UnitState.Stunned : (_enemy != null && _enemy.IsStunned);

    private void Awake()
    {
        _target = GetComponent<AttachableTarget>();
        _enemy = GetComponent<EnemyBase>();
        _health = GetComponent<Health>();
        _player = GetComponent<PlayerAttachment>();
        _troop = GetComponent<UnitAgent>();
    }

    private void OnDisable()
    {
        All.Remove(this);
        AttachableTarget.Detached -= OnDetached;
        if (State != OverthrowState.None) Cancelled?.Invoke(this);   // target removed mid-countdown
        Reset(true);
    }

    private bool Overthrowable()
    {
        if (_troop != null) return _troop.CanBeOverthrown && _troop.CurrentStateEnum != UnitState.Dead && (_health == null || !_health.IsDead);
        if (_player != null) return _player.CanBeOverthrown && (_health == null || !_health.IsDead);
        if (_target == null || _enemy == null) return false;
        if (!_enemy.CanShakeOff || !_enemy.CanBeOverthrown) return false;
        if (_enemy.State == EnemyBase.EnemyState.Dead) return false;
        return _health == null || !_health.IsDead;
    }

    private void Update()
    {
        if (_player == null && _troop == null && (_target == null || _enemy == null)) return;
        int n = AttackerCount;

        if (State == OverthrowState.None)
        {
            if (n > 0 && Time.time >= _cooldownUntil && Overthrowable()) Begin(n);
            return;
        }
        Tick(n);
    }

    private void Begin(int n)
    {
        OverthrowSettings s = OverthrowSettings.Active;
        Remaining = s.countdownSeconds;
        _dmgTimer = s.damageTickSeconds;
        FirstAttachTime = Time.time;
        State = TargetStunned ? OverthrowState.AwaitingRecovery : OverthrowState.Countdown;
        AttachmentLog.Add("OVERTHROW start on " + name + " (" + n + " attackers)" + (State == OverthrowState.AwaitingRecovery ? " [waits for stun recovery]" : ""));
        Started?.Invoke(this);
    }

    private void Tick(int n)
    {
        if (n == 0) { Cancel("all attackers detached"); return; }
        if (!Overthrowable()) { Cancel("target can no longer be overthrown"); return; }

        if (TargetStunned)
        {
            if (State != OverthrowState.AwaitingRecovery)
            {
                State = OverthrowState.AwaitingRecovery;
                ClearGlow();
                AttachmentLog.Add("OVERTHROW paused on " + name + " (stunned)");
            }
            return;
        }
        if (State == OverthrowState.AwaitingRecovery)
        {
            State = OverthrowState.Countdown;
            AttachmentLog.Add("OVERTHROW resumed on " + name + " (" + Remaining.ToString("F1") + "s left)");
        }

        Remaining -= Time.deltaTime * (1f + (_enemy != null ? _enemy.ReactionSpeedBonus : 0f));
        ApplyOverthrowDamage(n);

        OverthrowSettings s = OverthrowSettings.Active;
        float warnAt = Mathf.Min(s.warningRemainingSeconds, s.countdownSeconds);
        if (State == OverthrowState.Countdown && Remaining <= warnAt)
        {
            State = OverthrowState.Warning;
            AttachmentLog.Add("OVERTHROW WARNING on " + name);
            WarningStarted?.Invoke(this);
        }
        if (State == OverthrowState.Warning)
        {
            if (_enemy != null)
            {
                _glowOn = true;
                _enemy.WarningGlow((Mathf.Sin(Time.time * 18f) + 1f) * 0.5f);
            }
        }
        if (Remaining <= 0f) Resolve();
    }

    private void OnDetached(AttachableTarget t, UnitAgent a, DetachCause c)
    {
        if (t != _target) return;
        if (State != OverthrowState.Countdown && State != OverthrowState.Warning && State != OverthrowState.AwaitingRecovery) return;
        int left = t.AttachedCount;
        if (left > 0)
            AttachmentLog.Add("OVERTHROW " + name + ": attacker left (" + c + "), " + left + " remain, timer unchanged " + Remaining.ToString("F1") + "s");
    }

    private void Cancel(string reason)
    {
        State = OverthrowState.Cancelled;
        AttachmentLog.Add("OVERTHROW cancelled on " + name + " (" + reason + ")");
        Cancelled?.Invoke(this);
        Reset(false);
    }

    private void Resolve()
    {
        State = OverthrowState.Resolved;   // set first: an Overthrow resolves only once
        ClearGlow();
        OverthrowSettings s = OverthrowSettings.Active;
        int thrown = _player != null ? ResolveOnPlayer(s) : (_troop != null ? ResolveOnTroop(s) : ResolveOnEnemy(s));
        AttachmentLog.Add("OVERTHROW resolved on " + name + " (threw " + thrown + ")");
        Resolved?.Invoke(this);
        Reset(false);
        _cooldownUntil = Time.time + s.postResolveCooldown;
    }

    // Attackers are troops: they take throw damage + knockback + stun. The enemy itself takes nothing.
    private int ResolveOnEnemy(OverthrowSettings s)
    {
        int thrown = 0;
        foreach (UnitAgent troop in _target.GetAllAttachedUnits())   // live snapshot: recalled troops are not in it
        {
            if (troop == null || troop.CurrentStateEnum == UnitState.Dead) continue;
            Vector3 dir = troop.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            troop.GetThrown(dir.normalized, s.throwDamage, s.throwKnockback, s.throwStun, transform);
            thrown++;
        }
        return thrown;
    }

    // Attackers are enemies: knockback + stun only. The Player takes NO damage from this.
    private int ResolveOnPlayer(OverthrowSettings s)
    {
        _tmpEnemies.Clear();
        _player.GetAttachedEnemies(_tmpEnemies);   // snapshot before knockback frees the points
        foreach (EnemyBase e in _tmpEnemies)
        {
            if (e == null) continue;
            Vector3 dir = e.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            e.Stun(s.playerThrowStun);
            e.Knockback(dir.normalized, s.playerThrowKnockback);
        }
        return _tmpEnemies.Count;
    }

    // Attackers are enemies: knockback + stun, same as the Player case.
    private int ResolveOnTroop(OverthrowSettings s)
    {
        _tmpEnemies.Clear();
        _troop.GetAttachedEnemies(_tmpEnemies);
        foreach (EnemyBase e in _tmpEnemies)
        {
            if (e == null) continue;
            Vector3 dir = e.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            _troop.EnemyDetached(e);
            e.Stun(s.playerThrowStun);
            e.Knockback(dir.normalized, s.playerThrowKnockback);
        }
        return _tmpEnemies.Count;
    }

    public float DamagePerTick(int attackers)
    {
        if (attackers <= 0) return 0f;
        OverthrowSettings s = OverthrowSettings.Active;
        return s.damageFirstAttacker + s.damagePerExtraAttacker * (attackers - 1);
    }

    private Transform FirstAttacker()
    {
        if (_target == null) return null;
        foreach (UnitAgent u in _target.AttachedUnits)
            if (u != null) return u.transform;
        return null;
    }

    private void ApplyOverthrowDamage(int attackers)
    {
        if (_player != null) return;                       // Player takes no Overthrow damage
        if (_health == null || _health.IsDead) return;
        OverthrowSettings s = OverthrowSettings.Active;
        _dmgTimer -= Time.deltaTime;
        if (_dmgTimer > 0f) return;
        _dmgTimer = s.damageTickSeconds;
        float dmg = DamagePerTick(attackers);
        if (dmg <= 0f) return;
        _health.TakeDamage(new DamageInfo
        {
            amount = dmg,
            attackerReference = FirstAttacker(),
            type = DamageType.Normal,
            attackType = AttackType.Attachment
        });
    }

    private void ClearGlow()
    {
        if (!_glowOn) return;
        _glowOn = false;
        if (_enemy != null) _enemy.ClearWarningGlow();
    }

    private void Reset(bool quiet)
    {
        ClearGlow();
        State = OverthrowState.None;
        Remaining = 0f;
    }

    public string Describe()
    {
        OverthrowSettings s = OverthrowSettings.Active;
        string tag = _enemy != null && _enemy.IsReactingToOverthrow ? " | AI REACTING" : "";
        switch (State)
        {
            case OverthrowState.AwaitingRecovery: return "PAUSED (stunned) " + Remaining.ToString("F1") + "s left" + tag;
            case OverthrowState.Countdown: return "running " + (s.countdownSeconds - Remaining).ToString("F1") + "/" + s.countdownSeconds.ToString("F1") + " | +" + DamagePerTick(AttackerCount).ToString("F0") + " dmg/tick" + tag;
            case OverthrowState.Warning: return "WARNING " + Remaining.ToString("F1") + "s left | +" + DamagePerTick(AttackerCount).ToString("F0") + " dmg/tick" + tag;
            default: return AttackerCount == 0 ? "idle (no attackers)" : "ready";
        }
    }
}
