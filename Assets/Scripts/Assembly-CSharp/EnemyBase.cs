using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AttachableTarget))]
[RequireComponent(typeof(Health))]
public class EnemyBase : MonoBehaviour
{
	public static readonly List<EnemyBase> All = new List<EnemyBase>();

	public enum EnemyState
	{
		Idle = 0,
		Chasing = 1,
		Attacking = 2,
		Dead = 3
	}

	[Header("Configuration")]
	[SerializeField]
	private EnemyData enemyData;

	[SerializeField]
	private LayerMask unitLayer;

	[SerializeField]
	private LayerMask playerLayer;

	[SerializeField]
	private GameObject lootPrefab;

	[Header("Overthrow Capabilities")]
	[Tooltip("Can this enemy take an attachment point on the Player? Off = it only hits with plain light attacks.")]
	[SerializeField] private bool canInitiateAttachment = true;
	[SerializeField] private bool canBeOverthrown = true;
	[Tooltip("Step 1b: this enemy may attach to troops. Off = old behaviour (plain attacks).")]
	[SerializeField] private bool attachToTroops = false;
	public bool CanInitiateAttachment => canInitiateAttachment;
	public bool CanBeOverthrown => canBeOverthrown;
	public bool AttachToTroops => attachToTroops;

	[Header("Combat Feel")]
	[SerializeField, Range(0f, 1f)] private float firstStrikeCharge = 0.7f;
	[SerializeField] private float backstabMultiplier = 3f;

	[Header("Awareness / Direction")]
	[Tooltip("Dot product above this = attacker is in front.")]
	[SerializeField] private float frontDotThreshold = 0.3f;
	[Tooltip("Dot product below this = attacker is behind.")]
	[SerializeField] private float backDotThreshold = -0.3f;

	[Header("Frontal Defense")]
	[SerializeField] private bool canCounter = true;
	[Tooltip("Troops engaged at once needed to overwhelm the counter.")]
	[SerializeField] private int overwhelmCount = 3;
	[Tooltip("After a counter, further frontal attempts get through for this long.")]
	[SerializeField] private float counterCooldown = 1.5f;
	[SerializeField] private float counterDamage = 5f;
	[SerializeField] private float counterKnockback = 2.5f;
	[SerializeField] private float counterStun = 1f;

	private float _nextCounterTime;
	public string LastDefense { get; private set; } = "";
	public float LastDefenseTime { get; private set; } = -999f;

	[Header("Player Attachment")]
	[Tooltip("Damage multiplier when the player has no free attach point.")]
	[SerializeField] private float unattachedDamageMultiplier = 0.5f;
	private int _pointIndex = -1;
	private UnitAgent _reservedTroop;

	[Header("Stealth")]
	[Tooltip("0 = off. After being hit while unaware, the enemy turns on its attacker after this many seconds.")]
	[SerializeField] private float alertAfterHit = 0f;
	private float _alertAt = -1f;

	[Header("Knockback")]
	[Tooltip("1 = full knockback. Larger enemies use a smaller value.")]
	[SerializeField] private float knockbackMultiplier = 1f;

	[Header("Wind-up Telegraph")]
	[SerializeField] private Color windUpColor = new Color(1f, 0.45f, 0.2f);
	[SerializeField] private float windUpGrow = 0.12f;

	private bool _windingUp;
	private float _windStart;
	private float _windLen;
	private float _windRingY;
	private Vector3 _baseScale = Vector3.one;
	private GameObject _windRing;
	private Material _windMat;
	private Animator _anim;
	private readonly HashSet<string> _animParams = new HashSet<string>();

	[Header("Fear (foundation: off while Hits To Flee = 0)")]
	[SerializeField] private int fearHitsToFlee = 0;
	[SerializeField] private float fearWindow = 6f;
	[SerializeField] private float fearDuration = 4f;

	private int _fearHits;
	private float _fearFirst;
	private float _fearUntil;
	private bool _wasFeared;
	private Vector3 _fleeFrom;

	[Header("Test")]
	[Tooltip("Test lanes only: enemy never targets the player, only troops.")]
	[SerializeField] private bool ignorePlayer;
	public void SetIgnorePlayer(bool v) { ignorePlayer = v; }

	[Header("Shake-off")]
	[SerializeField] private bool canShakeOff = true;
	[SerializeField] private float shakeOffDelay = 5f;
	[SerializeField] private float shakeOffTelegraph = 1.5f;
	[SerializeField] private float throwDamage = 15f;
	[SerializeField] private float knockbackDistance = 4f;
	[SerializeField] private float troopStunTime = 2.5f;
	[SerializeField] private Color telegraphColor = new Color(1f, 0.9f, 0.2f);

	[Header("Target Priority")]
	[SerializeField] private float retargetCooldown = 1.5f;

	[Header("Leash")]
	[Tooltip("Max distance from its start point an enemy keeps chasing. Past it, it walks home. 0 = unlimited (old behaviour).")]
	[SerializeField] private float chaseLeash = 20f;
	private bool _goingHome;

	[Header("Builder (enemy charge)")]
	[Tooltip("This enemy is a Builder: it can charge at troops. Charge numbers come from BuilderChargeSettings.")]
	[SerializeField] private bool isBuilder = false;
	[Tooltip("The AI starts charges by itself. Off = only StartCharge() triggers it.")]
	[SerializeField] private bool chargeAI = true;

	private bool _charging;
	private Vector3 _chargeDir;
	private float _chargeTimer;
	private float _chargeReadyAt;
	private float _baseAccel;
	private readonly HashSet<UnitAgent> _chargeHit = new HashSet<UnitAgent>();
	public bool IsCharging => _charging;

	[Header("Overthrow Reaction (AI)")]
	[SerializeField] private bool canReactToOverthrow = true;
	[Tooltip("Seconds after the countdown starts before the enemy reacts. The warning always triggers a reaction at once.")]
	[SerializeField] private float reactionDelay = 2f;
	[Tooltip("0 = no speed-up. 0.5 = the Overthrow completes 50% faster once the enemy reacts.")]
	[SerializeField, Range(0f, 2f)] private float reactionEffectiveness = 0.5f;
	[Tooltip("While reacting, attack the troops attached to this enemy.")]
	[SerializeField] private bool reactionFocusAttackers = true;

	private bool _reacting;
	private float _reactTimer;
	public bool IsReactingToOverthrow => _reacting;
	public float ReactionSpeedBonus => _reacting ? reactionEffectiveness : 0f;

	[Header("Debug")]
	[SerializeField]
	private EnemyState currentState;

	private Health _health;

	private NavMeshAgent _navAgent;

	private AttachableTarget _myAttachableSelf;

	private Transform _currentTarget;

	private float _attackTimer;

	private float _scanTimer;

	private Vector3 _startPos;

	private float _attachedTimer;
	private float _telegraphTimer = -1f;
	private float _stunnedUntil;
	private bool _wasStunned;
	private float _interruptedUntil;
	private bool _wasInterrupted;
	private Renderer[] _renderers;
	private MaterialPropertyBlock _mpb;

	private Transform _lastAttacker;
	private float _lastRetargetTime = -999f;

	private const float SCAN_RATE = 0.5f;

	private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
	private void OnDisable() { All.Remove(this); }

	private void Awake()
	{
		_health = GetComponent<Health>();
		_navAgent = GetComponent<NavMeshAgent>();
		_myAttachableSelf = GetComponent<AttachableTarget>();
		_startPos = base.transform.position;
		_renderers = GetComponentsInChildren<Renderer>();
		_mpb = new MaterialPropertyBlock();
		if (enemyData != null)
		{
			_health.Initialize(enemyData.maxHP);
			_navAgent.speed = enemyData.moveSpeed;
		}
		_health.OnDeath.AddListener(Die);
		_health.OnDamaged += HandleDamaged;
		_baseScale = transform.localScale;
		_anim = GetComponentInChildren<Animator>();
		if (_anim != null && _anim.runtimeAnimatorController != null)
			foreach (AnimatorControllerParameter p in _anim.parameters) _animParams.Add(p.name);
		Overthrow = GetComponent<OverthrowController>();
		if (Overthrow == null) Overthrow = gameObject.AddComponent<OverthrowController>();
		_baseAccel = _navAgent.acceleration;
	}

	private bool UpdateLeash()
	{
		if (chaseLeash <= 0f || enemyData == null) return false;
		Vector3 off = transform.position - _startPos;
		off.y = 0f;

		if (_goingHome)
		{
			if (_myAttachableSelf.AttachedCount > 0 || off.magnitude <= Mathf.Max(2f, enemyData.patrolRadius + 1f))
			{
				_goingHome = false;
				return false;
			}
			if (_navAgent.isOnNavMesh) { _navAgent.isStopped = false; _navAgent.SetDestination(_startPos); }
			return true;   // skip the AI while walking home
		}

		if (currentState == EnemyState.Chasing && off.magnitude > chaseLeash && _myAttachableSelf.AttachedCount == 0)
		{
			_goingHome = true;
			TransitionToState(EnemyState.Idle);
			AttachmentLog.Add(name + " gave up the chase, going home");
		}
		return false;
	}

	private void Update()
	{
		if (currentState == EnemyState.Dead) return;
		UpdateOverthrowReaction();
		if (IsStunned) return;
		if (IsInterrupted) return;
		if (_wasInterrupted)
		{
			_wasInterrupted = false;
			if (_navAgent.isOnNavMesh) _navAgent.isStopped = false;
		}
		if (_wasStunned)
		{
			_wasStunned = false;
			_navAgent.isStopped = false;
			_attachedTimer = 0f;
			if (CombatDebug.Enabled) Debug.Log($"[Stun] {name} recovered (attached={AttachedCount})");
			if (StunRecovered != null) StunRecovered(this);
		}
		if (IsFeared) { DoFlee(); return; }
		if (_wasFeared)
		{
			_wasFeared = false;
			_navAgent.speed = enemyData.moveSpeed;
			_attackTimer = 0f;
			TransitionToState(EnemyState.Idle);
		}
		if (!_charging) TryChargeAI();
		if (_charging) { UpdateCharge(); return; }
		if (UpdateLeash()) return;
		UpdateWindUp();
		UpdateAnimSpeed();
		HandleStateMachine();
	}

	public bool IsFrontalToCharge(Vector3 sourcePos)
	{
		if (!_charging) return false;
		Vector3 to = sourcePos - transform.position;
		to.y = 0f;
		if (to.sqrMagnitude < 0.01f) return true;
		return Vector3.Dot(_chargeDir, to.normalized) > BuilderChargeSettings.Active.frontDotThreshold;
	}

	public void StartCharge(Vector3 dir, float maxDist = -1f)
	{
		if (currentState == EnemyState.Dead || _charging || IsStunned || IsInterrupted) return;
		if (Time.time < _chargeReadyAt || !_navAgent.isOnNavMesh) return;
		BuilderChargeSettings s = BuilderChargeSettings.Active;
		dir.y = 0f;
		_chargeDir = dir.sqrMagnitude < 0.01f ? transform.forward : dir.normalized;
		_charging = true;
		_chargeTimer = s.maxDuration;
		_chargeHit.Clear();
		EndWindUp();
		_navAgent.isStopped = false;
		_navAgent.speed = s.speed;
		_navAgent.acceleration = s.acceleration;
		Vector3 dest = transform.position + _chargeDir * (maxDist > 0f ? Mathf.Min(s.distance, maxDist) : s.distance);
		if (NavMesh.SamplePosition(dest, out NavMeshHit h, 6f, NavMesh.AllAreas)) dest = h.position;
		_navAgent.SetDestination(dest);
		AttachmentLog.Add("CHARGE start: " + name);
	}

	private void TryChargeAI()
	{
		if (!isBuilder || !chargeAI || currentState != EnemyState.Chasing || _currentTarget == null) return;
		if (_currentTarget.GetComponent<UnitAgent>() == null) return;
		BuilderChargeSettings s = BuilderChargeSettings.Active;
		Vector3 to = _currentTarget.position - transform.position;
		to.y = 0f;
		if (to.magnitude < s.aiTriggerMinRange || to.magnitude > s.aiTriggerMaxRange) return;
		StartCharge(to, to.magnitude + 1.5f);
	}

	private void UpdateCharge()
	{
		BuilderChargeSettings s = BuilderChargeSettings.Active;
		transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_chargeDir), 20f * Time.deltaTime);

		foreach (UnitAgent u in new List<UnitAgent>(UnitAgent.AllAgents))
		{
			if (u == null || u.CurrentStateEnum == UnitState.Dead || _chargeHit.Contains(u)) continue;
			Vector3 to = u.transform.position - transform.position;
			to.y = 0f;
			if (to.magnitude > s.hitRadius + 0.5f * transform.localScale.x || Vector3.Dot(_chargeDir, to.normalized) < 0f) continue;
			if (u.IsChargeFrontal(transform.position)) continue;   // head-on with a charging Builder: no damage, no interrupt
			_chargeHit.Add(u);                                       // one impact per troop per charge
			u.GetThrown(_chargeDir, s.enemyImpactDamage, s.knockback, s.stunSeconds, transform);
			AttachmentLog.Add("CHARGE hit " + u.name + " (by " + name + ")");
		}

		_chargeTimer -= Time.deltaTime;
		bool arrived = !_navAgent.pathPending && _navAgent.remainingDistance <= _navAgent.stoppingDistance + 0.2f;
		if (_chargeTimer <= 0f || arrived) EndCharge("finished");
	}

	private void EndCharge(string why)
	{
		if (!_charging) return;
		_charging = false;
		_chargeReadyAt = Time.time + BuilderChargeSettings.Active.cooldown;
		if (enemyData != null) _navAgent.speed = enemyData.moveSpeed;
		_navAgent.acceleration = _baseAccel;
		AttachmentLog.Add("CHARGE end: " + name + " (" + why + ")");
		TransitionToState(EnemyState.Idle);
	}

	private void UpdateOverthrowReaction()
	{
		OverthrowState st = Overthrow != null ? Overthrow.State : OverthrowState.None;
		bool threat = canReactToOverthrow && enemyData != null && !enemyData.passive && !IsStunned
		              && (st == OverthrowState.Countdown || st == OverthrowState.Warning);
		if (!threat)
		{
			if (_reacting) { _reacting = false; AttachmentLog.Add("AI " + name + " stops reacting"); }
			_reactTimer = 0f;
			return;
		}
		if (_reacting) return;
		_reactTimer += Time.deltaTime;
		if (st == OverthrowState.Warning || _reactTimer >= reactionDelay)
		{
			_reacting = true;
			AttachmentLog.Add("AI " + name + " REACTS (" + (st == OverthrowState.Warning ? "warning" : "delay") + ")");
		}
	}

	private Transform PickAttachedAttacker()
	{
		Transform best = null;
		float bd = float.MaxValue;
		foreach (UnitAgent u in _myAttachableSelf.AttachedUnits)
		{
			if (u == null || u.CurrentStateEnum == UnitState.Dead || !u.CanBeAttackedBy(this)) continue;
			float d = (u.transform.position - transform.position).sqrMagnitude;
			if (d < bd) { bd = d; best = u.transform; }
		}
		return best;
	}

	private void HandleStateMachine()
	{
		switch (currentState)
		{
		case EnemyState.Idle:
			HandleIdleState();
			break;
		case EnemyState.Chasing:
			HandleChasingState();
			break;
		case EnemyState.Attacking:
			HandleAttackingState();
			break;
		}
	}

	private void HandleIdleState()
	{
		if (_alertAt >= 0f && Time.time >= _alertAt)
		{
			_alertAt = -1f;
			if (_lastAttacker != null && IsTargetStillValid(_lastAttacker) && AssignTarget(_lastAttacker))
			{
				TransitionToState(EnemyState.Chasing);
				return;
			}
		}
		Patrol();
		HandleTargetScan();
	}

	private PlayerAttachment GetPlayerAttach(Transform t)
	{
		return t != null ? t.GetComponentInParent<PlayerAttachment>() : null;
	}

	private void ReleasePoint()
	{
		if (_pointIndex >= 0 && PlayerAttachment.Instance != null)
		{
			PlayerAttachment.Instance.Release(this);
			_pointIndex = -1;
		}
	}

	private void DetachFromTroop() { if (_reservedTroop != null) _reservedTroop.EnemyDetached(this); }

	private bool AssignTarget(Transform t)
	{
		UnitAgent troop = t != null ? t.GetComponent<UnitAgent>() : null;
		if (troop != null && troop != _reservedTroop && !troop.TryReserveAttacker(this)) return false;
		if (_reservedTroop != null && _reservedTroop != troop) _reservedTroop.ReleaseAttacker(this);
		_reservedTroop = troop;
		ReleasePoint();
		_currentTarget = t;
		return true;
	}

	private void ReleaseTroop()
	{
		if (_reservedTroop != null) _reservedTroop.ReleaseAttacker(this);
		_reservedTroop = null;
	}

	private void HandleTargetScan()
	{
		if (enemyData.passive) return;
		_scanTimer += Time.deltaTime;
		if (_scanTimer <= SCAN_RATE) return;
		_scanTimer = 0f;

		Transform best = ChooseTarget();
		if (best == null) return;

		if (best != _currentTarget)
		{
			bool current = _currentTarget != null && IsTargetStillValid(_currentTarget);
			if (current && Time.time - _lastRetargetTime < retargetCooldown) return;
			if (!AssignTarget(best)) return;
			_lastRetargetTime = Time.time;
			if (CombatDebug.Enabled) Debug.Log("[Enemy] " + name + " target -> " + best.name);
			if (currentState == EnemyState.Attacking) TransitionToState(EnemyState.Chasing);
		}
		if (currentState == EnemyState.Idle) TransitionToState(EnemyState.Chasing);
	}

	private void HandleDamaged(DamageInfo info)
	{
		AnimTrigger("Hit");
		bool frontalCharge = false;
		if (_charging && info.attackerReference != null)
		{
			frontalCharge = IsFrontalToCharge(info.attackerReference.position);
			if (!frontalCharge) EndCharge("interrupted from side/rear");
		}
		if (info.causesFear && fearHitsToFlee > 0) RegisterFear(info.attackerReference);
		// Only a true Heavy hit staggers. Light never does, and Attachment never does (it hits every second).
		if (info.attackType == AttackType.Heavy && info.interruptSeconds > 0f && !(frontalCharge && !BuilderChargeSettings.Active.frontalHeavyCanStun)) Interrupt(info.interruptSeconds);
		if (info.attackerReference == null) return;
		_lastAttacker = info.attackerReference;
		if (alertAfterHit > 0f && currentState == EnemyState.Idle && _alertAt < 0f)
			_alertAt = Time.time + alertAfterHit;
	}

	private Transform ChooseTarget()
	{
		// 1. carts
		Transform cart = null;
		float cartD = enemyData.aggroRange;
		foreach (MovableObject m in MovableObject.Carts)
		{
			if (m == null || !m.isActiveAndEnabled) continue;
			Health h = m.GetComponent<Health>();
			if (h == null || h.IsDead) continue;
			float d = Vector3.Distance(transform.position, m.transform.position);
			if (d <= cartD) { cartD = d; cart = m.transform; }
		}
		if (cart != null) return cart;

		if (_reacting && reactionFocusAttackers)
		{
			Transform a = PickAttachedAttacker();
			if (a != null) return a;
		}

		// 2. keep the current target while attacking it
		if (currentState == EnemyState.Attacking && IsTargetStillValid(_currentTarget)) return _currentTarget;

		// 3. nearest
		return FindNearestTarget();
	}

	private void HandleChasingState()
	{
		if (!_navAgent.isOnNavMesh) return;
		HandleTargetScan();
		if (!IsTargetStillValid(_currentTarget))
		{
			TransitionToState(EnemyState.Idle);
			return;
		}

		PlayerAttachment pa = GetPlayerAttach(_currentTarget);
		if (pa != null)
		{
			if (_pointIndex < 0) pa.TryReserve(this, out _pointIndex);
			if (_pointIndex >= 0 && pa.GetPointPosition(_pointIndex, out Vector3 p))
			{
				Vector3 flat = p - transform.position;
				flat.y = 0f;
				if (flat.magnitude <= 0.7f)
				{
					pa.Confirm(this);
					TransitionToState(EnemyState.Attacking);
					return;
				}
				_navAgent.isStopped = false;
				_navAgent.SetDestination(p);
				return;
			}
		}

		if (Vector3.Distance(base.transform.position, _currentTarget.position) <= enemyData.attackRange)
		{
			TransitionToState(EnemyState.Attacking);
			return;
		}
		_navAgent.isStopped = false;
		_navAgent.SetDestination(_currentTarget.position);
	}

	private void HandleAttackingState()
	{
		if (!_navAgent.isOnNavMesh) return;
		HandleTargetScan();
		if (currentState != EnemyState.Attacking) return;
		if (!IsTargetStillValid(_currentTarget))
		{
			TransitionToState(EnemyState.Idle);
			return;
		}

		PlayerAttachment pa = GetPlayerAttach(_currentTarget);
		if (pa != null && _pointIndex < 0 && pa.TryReserve(this, out _pointIndex))
		{
			TransitionToState(EnemyState.Chasing);
			return;
		}

		if (Vector3.Distance(base.transform.position, _currentTarget.position) > enemyData.attackRange + 0.5f)
		{
			TransitionToState(EnemyState.Chasing);
			return;
		}
		if (attachToTroops && canInitiateAttachment && _reservedTroop != null && !IsStunned && _currentTarget == _reservedTroop.transform)
			_reservedTroop.ConfirmEnemyAttach(this);
		_navAgent.isStopped = true;
		Vector3 normalized = (_currentTarget.position - base.transform.position).normalized;
		normalized.y = 0f;
		if (normalized != Vector3.zero)
		{
			base.transform.rotation = Quaternion.Slerp(base.transform.rotation, Quaternion.LookRotation(normalized), 10f * Time.deltaTime);
		}
		_attackTimer += Time.deltaTime;
		float wu = WindUpTime;
		if (_attackTimer > enemyData.attackInterval - wu) BeginWindUp(wu);
		if (_attackTimer > enemyData.attackInterval)
		{
			_attackTimer = 0f;
			EndWindUp();
			PerformAttack();
		}
	}

	private void TransitionToState(EnemyState newState)
	{
		currentState = newState;
		if (newState != EnemyState.Attacking) { EndWindUp(); DetachFromTroop(); }
		if (newState == EnemyState.Attacking)
		{
			_attackTimer = enemyData.attackInterval * firstStrikeCharge;
		}
		if (newState == EnemyState.Idle)
		{
			_navAgent.isStopped = false;
			ReleasePoint();
			ReleaseTroop();
			_currentTarget = null;
		}
	}

	public bool IsStunned => Time.time < _stunnedUntil;
	public bool IsInterrupted => Time.time < _interruptedUntil;

	public static event System.Action<EnemyBase> StunStarted;
	public static event System.Action<EnemyBase> StunRecovered;

	public string OverthrowStatus
	{
		get
		{
			if (Overthrow == null || Overthrow.State == OverthrowState.None)
				return _myAttachableSelf != null && _myAttachableSelf.AttachedCount > 0 ? "waiting (not eligible)" : "no attackers";
			return Overthrow.State.ToString().ToUpper() + " (" + Overthrow.AttackerCount + " attached)";
		}
	}

	public event System.Action<EnemyBase> OnFeared;
	public bool IsFeared => Time.time < _fearUntil;

	private void RegisterFear(Transform from)
	{
		if (currentState == EnemyState.Dead || IsFeared) return;
		if (_fearHits == 0 || Time.time - _fearFirst > fearWindow) { _fearHits = 0; _fearFirst = Time.time; }
		_fearHits++;
		if (_fearHits < fearHitsToFlee) return;
		_fearHits = 0;
		_fearUntil = Time.time + fearDuration;
		_wasFeared = true;
		_fleeFrom = from != null ? from.position : transform.position - transform.forward;
		_telegraphTimer = -1f;
		EndWindUp();
		EndGlow();
		ReleasePoint();
		if (OnFeared != null) OnFeared(this);
		if (CombatDebug.Enabled) Debug.Log($"[Fear] {name} is fleeing for {fearDuration}s");
	}

	private void DoFlee()
	{
		if (!_navAgent.isOnNavMesh) return;
		Vector3 away = transform.position - _fleeFrom;
		away.y = 0f;
		if (away.sqrMagnitude < 0.01f) away = -transform.forward;
		Vector3 dest = transform.position + away.normalized * 8f;
		if (NavMesh.SamplePosition(dest, out NavMeshHit h, 6f, NavMesh.AllAreas)) dest = h.position;
		_navAgent.isStopped = false;
		_navAgent.speed = enemyData.moveSpeed * 1.4f;
		_navAgent.SetDestination(dest);
	}

	public void Interrupt(float seconds)
	{
		if (currentState == EnemyState.Dead || IsStunned) return;
		EndCharge("interrupted");
		_interruptedUntil = Mathf.Max(_interruptedUntil, Time.time + seconds);
		_wasInterrupted = true;
		_attackTimer = 0f;
		_telegraphTimer = -1f;
		EndWindUp();
		AnimTrigger("Interrupt");
		_attachedTimer = 0f;
		EndGlow();
		if (_navAgent.isOnNavMesh) _navAgent.isStopped = true;
		if (CombatDebug.Enabled) Debug.Log($"[Interrupt] {name} staggered for {seconds}s");
	}

	private void AnimTrigger(string n)
	{
		if (_anim != null && _animParams.Contains(n)) _anim.SetTrigger(n);
	}

	private void AnimBool(string n, bool v)
	{
		if (_anim != null && _animParams.Contains(n)) _anim.SetBool(n, v);
	}

	private void UpdateAnimSpeed()
	{
		if (_anim != null && _animParams.Contains("Speed") && _navAgent != null)
			_anim.SetFloat("Speed", _navAgent.velocity.magnitude);
	}

	private float WindUpTime
	{
		get
		{
			if (enemyData == null) return 0f;
			float w = enemyData.attackWindUp;
			if (enemyData.heavyAttack) w *= 1.3f;
			if (enemyData.category == EnemyCategory.Miniboss) w *= 1.3f;
			else if (enemyData.category == EnemyCategory.Boss) w *= 1.6f;
			return Mathf.Min(w, enemyData.attackInterval * 0.5f);
		}
	}

	private void BeginWindUp(float len)
	{
		if (_windingUp || len <= 0f) return;
		_windingUp = true;
		_windStart = Time.time;
		_windLen = len;
		AnimTrigger("Attack");
		AnimBool("WindUp", true);
		if (enemyData.category == EnemyCategory.Standard) return;

		float gy = transform.position.y;
		bool found = false;
		foreach (RaycastHit h in Physics.RaycastAll(transform.position + Vector3.up * 5f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
		{
			if (h.collider.transform.IsChildOf(transform)) continue;
			if (!found || h.point.y < gy) { gy = h.point.y; found = true; }
		}
		_windRingY = gy + 0.1f;
		_windRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
		Collider c = _windRing.GetComponent<Collider>();
		if (c != null) Destroy(c);
		_windMat = new Material(Shader.Find("Sprites/Default"));
		_windRing.GetComponent<Renderer>().material = _windMat;
	}

	private void UpdateWindUp()
	{
		if (!_windingUp) return;
		float t = Mathf.Clamp01((Time.time - _windStart) / Mathf.Max(0.01f, _windLen));
		transform.localScale = _baseScale * (1f + windUpGrow * Mathf.Sin(t * Mathf.PI * 0.5f));
		if (_telegraphTimer < 0f) SetGlow(Color.Lerp(Color.white, windUpColor, t));
		if (_windRing != null)
		{
			float d = (enemyData.attackRange + 1f) * 2f;
			_windRing.transform.position = new Vector3(transform.position.x, _windRingY, transform.position.z);
			_windRing.transform.localScale = new Vector3(d, 0.02f, d);
			_windMat.color = new Color(1f, 0.25f, 0.1f, Mathf.Lerp(0.1f, 0.5f, t));
		}
	}

	private void EndWindUp()
	{
		if (!_windingUp) return;
		_windingUp = false;
		transform.localScale = _baseScale;
		if (_telegraphTimer < 0f) EndGlow();
		AnimBool("WindUp", false);
		if (_windRing != null) { Destroy(_windRing); _windRing = null; }
		if (_windMat != null) { Destroy(_windMat); _windMat = null; }
	}

	public void Knockback(Vector3 dir, float distance)
	{
		if (currentState == EnemyState.Dead) return;
		if (_charging)
		{
			if (Vector3.Dot(_chargeDir, -dir.normalized) > BuilderChargeSettings.Active.frontDotThreshold) return;   // frontal: no knockback while charging
			EndCharge("knocked from side/rear");
		}
		ReleasePoint();
		DetachFromTroop();
		StartCoroutine(KnockbackRoutine(dir.normalized, distance * knockbackMultiplier));
	}

	private System.Collections.IEnumerator KnockbackRoutine(Vector3 dir, float distance)
	{
		float left = distance;
		while (left > 0f && currentState != EnemyState.Dead)
		{
			float step = Mathf.Min(14f * Time.deltaTime, left);
			if (_navAgent != null && _navAgent.isOnNavMesh) _navAgent.Move(dir * step);
			left -= step;
			yield return null;
		}
	}

	public float StunRemaining => Mathf.Max(0f, _stunnedUntil - Time.time);
	public int AttachedCount => _myAttachableSelf != null ? _myAttachableSelf.GetAllAttachedUnits().Count : 0;
	public int FrontCount => _myAttachableSelf != null ? _myAttachableSelf.FrontCount : 0;
	public int Capacity => _myAttachableSelf != null ? _myAttachableSelf.MaxSlots : 0;
	public bool CanShakeOff => canShakeOff;
	public OverthrowController Overthrow { get; private set; }

	public void WarningGlow(float k)
	{
		_telegraphTimer = 1f;   // the warning owns the tint, the wind-up tint backs off
		SetGlow(Color.Lerp(Color.white, telegraphColor, k));
	}

	public void ClearWarningGlow()
	{
		_telegraphTimer = -1f;
		EndGlow();
	}

	public bool CanStartOverthrow => currentState != EnemyState.Dead && !IsStunned;

	public string OverthrowTimerState
	{
		get { return Overthrow != null ? Overthrow.Describe() : "n/a"; }
	}

	public bool IsUnaware => currentState == EnemyState.Idle;

	public EnemyState State => currentState;
	public EnemyData Data => enemyData;
	public bool IsAware => currentState == EnemyState.Chasing || currentState == EnemyState.Attacking;

	public AttackDirection GetAttackDirection(Vector3 attackerPos)
	{
		Vector3 to = attackerPos - transform.position;
		to.y = 0f;
		if (to.sqrMagnitude < 0.01f) return AttackDirection.Front;
		Vector3 fwd = transform.forward;
		fwd.y = 0f;
		float dot = Vector3.Dot(fwd.normalized, to.normalized);
		if (dot > frontDotThreshold) return AttackDirection.Front;
		if (dot < backDotThreshold) return AttackDirection.Back;
		return AttackDirection.Side;
	}

	// Returns true if the attach attempt was countered (troop must not attach)
	public bool TryCounter(UnitAgent troop, int engagedCount)
	{
		AttackDirection dir = GetAttackDirection(troop.transform.position);
		string result;
		bool countered = false;

		if (!canCounter) result = "NO COUNTER (disabled)";
		else if (IsStunned) result = "BYPASS: STUNNED";
		else if (troop.IsConcealed) result = "BYPASS: CONCEALED";
		else if (!IsAware) result = "BYPASS: UNAWARE";
		else if (dir != AttackDirection.Front) result = "BYPASS: " + dir.ToString().ToUpper();
		else if (engagedCount >= overwhelmCount) result = "OVERWHELMED (" + engagedCount + " troops)";
		else if (Time.time < _nextCounterTime) result = "BYPASS: RECOVERING";
		else
		{
			countered = true;
			result = "COUNTERED";
			_nextCounterTime = Time.time + counterCooldown;
			Vector3 d = troop.transform.position - transform.position;
			d.y = 0f;
			if (d.sqrMagnitude < 0.01f) d = transform.forward;
			troop.GetThrown(d.normalized, counterDamage, counterKnockback, counterStun, transform);
		}

		LastDefense = result;
		LastDefenseTime = Time.time;
		if (CombatDebug.Enabled) Debug.Log($"[Defense] {name} vs {troop.name}: {result} (dir={dir}, engaged={engagedCount})");
		return countered;
	}

	public void Stun(float seconds)
	{
		if (currentState == EnemyState.Dead) return;
		EndCharge("stunned");
		bool already = IsStunned;
		_stunnedUntil = Mathf.Max(_stunnedUntil, Time.time + seconds);
		_wasStunned = true;
		_telegraphTimer = -1f;
		EndWindUp();
		AnimTrigger("Stun");
		EndGlow();
		if (_navAgent.isOnNavMesh) _navAgent.isStopped = true;
		if (!already && CombatDebug.Enabled) Debug.Log($"[Stun] {name} stunned for {seconds}s (attached={AttachedCount})");
		if (!already && StunStarted != null) StunStarted(this);
	}

	public float GetDamageMultiplierFrom(Vector3 attackerPos)
	{
		float m = 1f;
		if (IsUnaware && GetAttackDirection(attackerPos) == AttackDirection.Back)
			m *= backstabMultiplier;
		return m;
	}


	private void SetGlow(Color c)
	{
		_mpb.SetColor("_BaseColor", c);
		_mpb.SetColor("_Color", c);
		foreach (Renderer r in _renderers) if (r != null) r.SetPropertyBlock(_mpb);
	}

	private void EndGlow()
	{
		foreach (Renderer r in _renderers) if (r != null) r.SetPropertyBlock(null);
	}

	private void Patrol()
	{
		if (!_navAgent.isOnNavMesh) return;
		if (!_navAgent.pathPending && _navAgent.remainingDistance < 0.5f)
		{
			SetRandomPatrolPoint();
		}
	}

	private Transform FindNearestTarget()
	{
		if (alertAfterHit <= 0f && _myAttachableSelf.AttachedUnitCount > 0)
		{
			UnitAgent priorityAttachedUnit = _myAttachableSelf.GetPriorityAttachedUnit();
			if (priorityAttachedUnit != null && priorityAttachedUnit.CanBeAttackedBy(this))
			{
				return priorityAttachedUnit.transform;
			}
		}
		float num = float.MaxValue;
		Collider collider = null;
		Collider[] array = Physics.OverlapSphere(base.transform.position, enemyData.aggroRange, unitLayer);
		foreach (Collider collider2 in array)
		{
			float num2 = Vector3.Distance(base.transform.position, collider2.transform.position);
			if (num2 < num - 0.5f || (Mathf.Abs(num2 - num) <= 0.5f && collider2.transform == _lastAttacker))
			{
				UnitAgent component = collider2.GetComponent<UnitAgent>();
				if (!(component == null) && component.CurrentStateEnum != UnitState.Dead && component.CanBeAttackedBy(this))
				{
					num = num2;
					collider = collider2;
				}
			}
		}
		array = ignorePlayer ? new Collider[0] : Physics.OverlapSphere(base.transform.position, enemyData.aggroRange, playerLayer);
		foreach (Collider collider3 in array)
		{
			float num3 = Vector3.Distance(base.transform.position, collider3.transform.position);
			if (num3 < num - 0.5f || (Mathf.Abs(num3 - num) <= 0.5f && collider3.transform == _lastAttacker))
			{
				Health component2 = collider3.GetComponent<Health>();
				if (!(component2 == null) && !component2.IsDead)
				{
					num = num3;
					collider = collider3;
				}
			}
		}
		return collider != null ? collider.transform : null;
	}

	private void SetRandomPatrolPoint()
	{
		if (NavMesh.SamplePosition(Random.insideUnitSphere * enemyData.patrolRadius + _startPos, out var hit, enemyData.patrolRadius, 1))
		{
			_navAgent.SetDestination(hit.position);
		}
	}

	private void PerformAttack()
	{
		if (_currentTarget == null)
		{
			return;
		}
		Health component = _currentTarget.GetComponent<Health>();
		TargetableEntity component2 = _currentTarget.GetComponent<TargetableEntity>();
		TargetTeam targetTeam = ((component2 != null) ? component2.Team : TargetTeam.Friendly);
		if (!CombatValidation.IsValidTarget(component, TargetTeam.Enemy, targetTeam))
		{
			ReleaseTroop();
			_currentTarget = null;
			return;
		}
		Debug.Log("Enemy hits " + _currentTarget.name + "!");
		UnitAgent component3 = _currentTarget.GetComponent<UnitAgent>();
		if (component3 != null)
		{
			component3.ReceiveAggro(_myAttachableSelf);
		}
		PlayerAttachment pa = GetPlayerAttach(_currentTarget);
		bool onPlayer = pa != null;
		bool attached = onPlayer && _pointIndex >= 0;
		DamageInfo info = new DamageInfo
		{
			amount = enemyData.attackDamage * ((onPlayer && !attached) ? unattachedDamageMultiplier : 1f),
			attackerReference = base.transform,
			type = DamageType.Normal,
			attackType = (onPlayer && !attached) ? AttackType.Light : (onPlayer ? AttackType.Attachment : AttackType.Light)
		};
		if (enemyData.heavyAttack && component3 != null)
		{
			Vector3 hd = component3.transform.position - transform.position;
			hd.y = 0f;
			if (hd.sqrMagnitude < 0.01f) hd = transform.forward;
			component3.GetThrown(hd.normalized, info.amount, enemyData.heavyKnockback, enemyData.heavyInterrupt, transform);
			return;
		}
		component.TakeDamage(info);
	}

	private bool IsTargetStillValid(Transform targetTransform)
	{
		if (targetTransform == null || !targetTransform.gameObject.activeInHierarchy)
		{
			return false;
		}
		Health component = targetTransform.GetComponent<Health>();
		if (component != null)
		{
			return !component.IsDead;
		}
		return false;
	}

	private void Die()
	{
		_charging = false;
		EndWindUp();
		AnimTrigger("Die");
		ReleaseTroop();
		ReleasePoint();
		currentState = EnemyState.Dead;
		_navAgent.isStopped = true;
		_myAttachableSelf.EjectAllUnits();
		if (lootPrefab != null)
		{
			Object.Instantiate(lootPrefab, base.transform.position, Quaternion.identity);
		}
		Object.Destroy(base.gameObject, 0.5f);
	}

	private void OnDestroy()
	{
		if (_windRing != null) Destroy(_windRing);
		ReleaseTroop();
		ReleasePoint();
		_health.OnDeath.RemoveListener(Die);
		_health.OnDamaged -= HandleDamaged;
	}

	private void OnDrawGizmosSelected()
	{
		if (enemyData != null)
		{
			Gizmos.color = Color.red;
			Gizmos.DrawWireSphere(base.transform.position, enemyData.aggroRange);
		}
		Vector3 f = transform.forward;
		f.y = 0f;
		f.Normalize();
		Vector3 o = transform.position + Vector3.up * 0.3f;
		float frontAng = Mathf.Acos(Mathf.Clamp(frontDotThreshold, -1f, 1f)) * Mathf.Rad2Deg;
		float backAng = Mathf.Acos(Mathf.Clamp(backDotThreshold, -1f, 1f)) * Mathf.Rad2Deg;
		Gizmos.color = Color.green;
		Gizmos.DrawRay(o, f * 5f);
		Gizmos.DrawRay(o, Quaternion.Euler(0f, frontAng, 0f) * f * 4f);
		Gizmos.DrawRay(o, Quaternion.Euler(0f, -frontAng, 0f) * f * 4f);
		Gizmos.color = Color.red;
		Gizmos.DrawRay(o, Quaternion.Euler(0f, backAng, 0f) * f * 4f);
		Gizmos.DrawRay(o, Quaternion.Euler(0f, -backAng, 0f) * f * 4f);
	}
}
