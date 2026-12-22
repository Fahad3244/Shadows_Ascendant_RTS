using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class UnitChargeState : UnitStateBase
{
    private Vector3 _dir = Vector3.forward;
    private float _maxDist = -1f;
    private float _timer;
    private bool _ending;
    private readonly HashSet<EnemyBase> _hit = new HashSet<EnemyBase>();
    private Health _health;
    private static readonly List<EnemyBase> _tmp = new List<EnemyBase>();

    public Vector3 Direction { get { return _dir; } }

    public UnitChargeState(UnitAgent agent) : base(agent) { }

    public void Setup(Vector3 dir, float maxDist = -1f)
    {
        _maxDist = maxDist;
        dir.y = 0f;
        _dir = dir.sqrMagnitude < 0.01f ? _agent.transform.forward : dir.normalized;
    }

    public bool IsFrontal(Vector3 sourcePos)
    {
        Vector3 to = sourcePos - _agent.transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.01f) return true;
        return Vector3.Dot(_dir, to.normalized) > BuilderChargeSettings.Active.frontDotThreshold;
    }

    public override void Enter()
    {
        BuilderChargeSettings s = BuilderChargeSettings.Active;
        _hit.Clear();
        _ending = false;
        _timer = s.maxDuration;
        NavMeshAgent nav = _agent.NavAgent;
        nav.isStopped = false;
        nav.stoppingDistance = 0.1f;
        _agent.ApplyMovementDynamics(s.speed, s.acceleration);

        Vector3 dest = _agent.transform.position + _dir * (_maxDist > 0f ? Mathf.Min(s.distance, _maxDist) : s.distance);
        if (NavMesh.SamplePosition(dest, out NavMeshHit h, 6f, NavMesh.AllAreas)) dest = h.position;
        if (nav.isOnNavMesh) nav.SetDestination(dest);

        _health = _agent.GetComponent<Health>();
        if (_health != null) _health.OnDamaged += OnDamaged;
        AttachmentLog.Add("CHARGE start: " + _agent.name);
    }

    public override void Update()
    {
        if (_ending) return;
        _agent.transform.rotation = Quaternion.Slerp(_agent.transform.rotation, Quaternion.LookRotation(_dir), 20f * Time.deltaTime);
        ApplyImpacts();

        _timer -= Time.deltaTime;
        NavMeshAgent nav = _agent.NavAgent;
        bool arrived = !nav.pathPending && nav.remainingDistance <= nav.stoppingDistance + 0.2f;
        if (_timer <= 0f || arrived) EndCharge("finished");
    }

    private void ApplyImpacts()
    {
        BuilderChargeSettings s = BuilderChargeSettings.Active;
        Vector3 p = _agent.transform.position;
        _tmp.Clear();
        _tmp.AddRange(EnemyBase.All);
        foreach (EnemyBase e in _tmp)
        {
            if (e == null || e.State == EnemyBase.EnemyState.Dead || _hit.Contains(e)) continue;
            Vector3 to = e.transform.position - p;
            to.y = 0f;
            float reach = s.hitRadius + 0.5f * e.transform.localScale.x;
            if (to.magnitude > reach || Vector3.Dot(_dir, to.normalized) < 0f) continue;
            if (e.IsFrontalToCharge(p)) continue;   // enemy Builder charging at us: we're in its front arc, no impact either way
            _hit.Add(e);   // one impact per unit per charge
            e.Stun(s.stunSeconds);
            e.Knockback(_dir, s.knockback);
            AttachmentLog.Add("CHARGE hit " + e.name);
        }
    }

    // Any hit from the side or rear interrupts. Frontal hits only cost health.
    private void OnDamaged(DamageInfo info)
    {
        if (_ending || info.attackerReference == null) return;
        if (IsFrontal(info.attackerReference.position)) return;
        EndCharge("interrupted from side/rear");
    }

    private void EndCharge(string why)
    {
        if (_ending) return;
        _ending = true;
        AttachmentLog.Add("CHARGE end: " + _agent.name + " (" + why + ")");
        _agent.ReturnToPlayer();
    }

    public override void Exit()
    {
        if (!_ending) AttachmentLog.Add("CHARGE end: " + _agent.name + " (interrupted: stunned or hit from side/rear)");
        if (_health != null) _health.OnDamaged -= OnDamaged;
        _health = null;
        _agent.ApplyMovementDynamics();
    }
}
