using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using DG.Tweening;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Health))]
public class UnitAgent : MonoBehaviour
{
	[Header("Target Detection")]
	public float searchRadius = 15f;

	public LayerMask targetLayer;

	[Tooltip("Seconds between auto-target scans while a unit is moving.")]
	public float scanInterval = 0.2f;

	[Header("Movement Stats")]
	public float BaseMoveSpeed = 8f;

	public float BaseAcceleration = 16f;

	public float LeashDistance = 20f;

	[Header("Interruption Rules")]
	[Tooltip("Pause before reacquiring after the target disappears.")]
	public float targetLostPause = 0.5f;

	[Tooltip("Look for another target nearby when the current one is lost.")]
	public bool reacquireAfterTargetLost = true;

	[Tooltip("Pause after arriving in an empty area before returning.")]
	public float arrivePauseTime = 1.5f;

	[Tooltip("How far from the destination a partial path may end before it counts as blocked.")]
	public float blockedTolerance = 1.5f;

	[Tooltip("Seconds a troop stops to show an item it just picked up.")]
	public float pickupPauseTime = 1f;

	[Header("Gear")]
	[SerializeField]
	private Vector3 gearVisualOffset = new Vector3(0f, 2.2f, 0f);

	[Header("Overthrow Capabilities")]
	[Tooltip("Can this troop take a ring attachment point on a hostile target? Off = light (front) attacker only.")]
	[SerializeField] private bool canInitiateAttachment = true;
	[Tooltip("Can this troop be Overthrown? Keep on for every unit.")]
	[SerializeField] private bool canBeOverthrown = true;
	public bool CanInitiateAttachment => canInitiateAttachment;
	public bool CanBeOverthrown => canBeOverthrown;

	private readonly List<GameObject> _gearVisuals = new List<GameObject>();

	private Health _health;

	private NavMeshPath _reachPath;

	private UnitStateBase _currentState;

	private Dictionary<UnitState, UnitStateBase> _states = new Dictionary<UnitState, UnitStateBase>();

	private static readonly HashSet<UnitState> BusyStates = new HashSet<UnitState>
	{
		UnitState.AtFlag,
		UnitState.Carrying,
		UnitState.Interacting,
		UnitState.PickingUp,
		UnitState.Stunned,
		UnitState.Charging
	};

	public UnitState CurrentStateEnum { get; private set; }

	public static readonly List<UnitAgent> AllAgents = new List<UnitAgent>();
	private void OnEnable() { if (!AllAgents.Contains(this)) AllAgents.Add(this); }
	private void OnDisable() { AllAgents.Remove(this); }

	public bool IsChargeFrontal(Vector3 sourcePos)
	{
		return IsCharging && ((UnitChargeState)_states[UnitState.Charging]).IsFrontal(sourcePos);
	}

	public NavMeshAgent NavAgent { get; private set; }

	public PlayerUnitManager Manager { get; private set; }

	public UnitPool Pool { get; private set; }

	public Transform PlayerTransform { get; private set; }

	public Unit InternalData { get; private set; }

	public UnitType Type { get; private set; }

	public AttachableTarget ReservedTarget { get; private set; }

	public GuardFlag CurrentGuardFlag { get; private set; }

	public PickupItem CarriedPickup { get; set; }

	public static bool TestConcealMelee;
	public static bool TestFearRanged;
	public bool IsConcealed { get; private set; }
	public AttachPhase AttachmentPhase { get; set; }
	public DetachCause LastDetachCause { get; set; }
	private GameObject _concealMarker;

	// Technical condition for stealth / camouflage. Phase 3 abilities will call this.
	public void SetConcealed(bool value)
	{
		IsConcealed = value;
		if (value && _concealMarker == null)
		{
			_concealMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
			Destroy(_concealMarker.GetComponent<Collider>());
			_concealMarker.transform.SetParent(transform, false);
			_concealMarker.transform.localPosition = new Vector3(0f, 3.6f, 0f);
			_concealMarker.transform.localScale = Vector3.one * 0.45f;
			_concealMarker.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.4f, 0.9f, 1f) };
		}
		if (_concealMarker != null) _concealMarker.SetActive(value);
	}

	private readonly HashSet<EnemyBase> _attackers = new HashSet<EnemyBase>();
	private readonly HashSet<EnemyBase> _attachedEnemies = new HashSet<EnemyBase>();

	public int AttachedEnemyCount
	{
		get { _attachedEnemies.RemoveWhere(e => e == null || e.State == EnemyBase.EnemyState.Dead); return _attachedEnemies.Count; }
	}

	public void GetAttachedEnemies(List<EnemyBase> into)
	{
		_attachedEnemies.RemoveWhere(e => e == null || e.State == EnemyBase.EnemyState.Dead);
		into.AddRange(_attachedEnemies);
	}

	// Only enemies that already hold one of this troop's attacker slots can be attached
	public void ConfirmEnemyAttach(EnemyBase e) { if (_attackers.Contains(e)) _attachedEnemies.Add(e); }
	public void EnemyDetached(EnemyBase e) { _attachedEnemies.Remove(e); }

	public int AttackerCapacity => Manager != null ? Manager.SlotsFor(Type) : 1;

	public int AttackerCount
	{
		get
		{
			_attackers.RemoveWhere(e => e == null);
			return _attackers.Count;
		}
	}

	public bool CanBeAttackedBy(EnemyBase e)
	{
		return _attackers.Contains(e) || AttackerCount < AttackerCapacity;
	}

	public bool TryReserveAttacker(EnemyBase e)
	{
		if (_attackers.Contains(e)) return true;
		if (AttackerCount >= AttackerCapacity) return false;
		_attackers.Add(e);
		return true;
	}

	public void ReleaseAttacker(EnemyBase e)
	{
		_attackers.Remove(e);
		_attachedEnemies.Remove(e);
	}

	public bool IsReturning => CurrentStateEnum == UnitState.Returning;
	public bool IsCharging => CurrentStateEnum == UnitState.Charging;

	public void StartCharge(Vector3 dir, float maxDist = -1f)
	{
		if (CurrentStateEnum == UnitState.Dead || CurrentStateEnum == UnitState.Stunned || IsCharging) return;
		ClearReservation();
		((UnitChargeState)_states[UnitState.Charging]).Setup(dir, maxDist);
		ChangeState(UnitState.Charging);
	}

	public float ScanSuppressedUntil { get; private set; }

	public void SuppressScan(float seconds)
	{
		ScanSuppressedUntil = Time.time + seconds;
	}

	public float GearDamageBonus => 0f; // gear damage on hold until the client confirms

	public void EquipGear(string gearName, float damageBonus, GameObject visualPrefab)
	{
		if (InternalData == null)
		{
			return;
		}
		InternalData.gearCount++;
		InternalData.gearName = gearName;
		InternalData.damageBonus += damageBonus;
		InternalData.gearVisualPrefabs.Add(visualPrefab);
		RefreshGearVisual();
		if (Manager != null) Manager.NotifyGearChanged();
	}

	public void RefreshGearVisual()
	{
		foreach (GameObject g in _gearVisuals)
			if (g != null) Destroy(g);
		_gearVisuals.Clear();
		if (InternalData == null) return;

		for (int i = 0; i < InternalData.gearVisualPrefabs.Count; i++)
		{
			GameObject prefab = InternalData.gearVisualPrefabs[i];
			GameObject v;
			if (prefab != null)
			{
				v = Instantiate(prefab, transform);
			}
			else
			{
				v = GameObject.CreatePrimitive(PrimitiveType.Cube);
				Destroy(v.GetComponent<Collider>());
				v.transform.SetParent(transform, false);
				v.transform.localScale = Vector3.one * 0.3f;
				v.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = Color.cyan };
			}
			v.transform.localPosition = gearVisualOffset + new Vector3((i - 1.5f) * 0.4f, 0f, 0f);
			_gearVisuals.Add(v);
		}
	}

	public void Initialize(Unit data, UnitType type, PlayerUnitManager manager, UnitPool pool, Transform player)
	{
		_attackers.Clear();
		_attachedEnemies.Clear();
		AttachmentPhase = AttachPhase.None;
		LastDetachCause = DetachCause.Other;
		InternalData = data;
		Type = type;
		Manager = manager;
		Pool = pool;
		PlayerTransform = player;
		ApplyMovementDynamics();
		_health.Initialize(data.health);
		_health.OnDeath.RemoveListener(HandleDeath);
		_health.OnDeath.AddListener(HandleDeath);
		ChangeState(UnitState.Idle);
		RefreshGearVisual();
		SetConcealed(TestConcealMelee && type == UnitType.Melee);
	}

	public void ResetHealth()
	{
		if (InternalData != null)
		{
			_health.Initialize(InternalData.health);
		}
	}

	private void Awake()
	{
		NavAgent = GetComponent<NavMeshAgent>();
		_health = GetComponent<Health>();
		_states.Add(UnitState.Idle, new UnitIdleState(this));
		_states.Add(UnitState.Moving, new UnitMoveState(this));
		_states.Add(UnitState.Returning, new UnitReturnState(this));
		_states.Add(UnitState.Interacting, new UnitInteractState(this));
		_states.Add(UnitState.AtFlag, new UnitGuardState(this));
		_states.Add(UnitState.Carrying, new UnitCarryState(this));
		_states.Add(UnitState.Dead, new UnitDeadState(this));
		_states.Add(UnitState.Sweeping, new UnitSweepState(this));
		_states.Add(UnitState.PickingUp, new UnitPickupState(this));
		_states.Add(UnitState.Stunned, new UnitStunnedState(this));
		_states.Add(UnitState.Charging, new UnitChargeState(this));
		if (GetComponent<OverthrowController>() == null) gameObject.AddComponent<OverthrowController>();
	}

	private void Update()
	{
		if (_currentState != null)
		{
			_currentState.Update();
		}
	}

	public void ApplyMovementDynamics(float? speedOverride = null, float? accelOverride = null)
	{
		NavAgent.speed = speedOverride ?? BaseMoveSpeed;
		NavAgent.acceleration = accelOverride ?? BaseAcceleration;
	}

	public void ChangeState(UnitState newStateEnum)
	{
		if (_states.ContainsKey(newStateEnum) && CurrentStateEnum != UnitState.Dead && (CurrentStateEnum != newStateEnum || _currentState == null))
		{
			CurrentStateEnum = newStateEnum;
			if (AttachmentPhase == AttachPhase.Disengaging && newStateEnum != UnitState.Returning && newStateEnum != UnitState.Stunned)
				AttachmentPhase = AttachPhase.Detached;
			_currentState?.Exit();
			_currentState = _states[newStateEnum];
			_currentState.Enter();
		}
	}

	public void MoveTo(Vector3 destination, float? speedOverride = null, float? accelOverride = null)
	{
		ClearReservation();
		if (CurrentStateEnum != UnitState.Moving)
		{
			ChangeState(UnitState.Moving);
		}
		UnitMoveState obj = (UnitMoveState)_states[UnitState.Moving];
		obj.SetMovementOverrides(speedOverride, accelOverride);
		obj.SetDestination(destination);
	}

	public void MoveToTarget(AttachableTarget target, bool auto = false)
	{
		if (ReservedTarget != target)
		{
			ClearReservation();
		}
		ChangeState(UnitState.Moving);
		((UnitMoveState)_states[UnitState.Moving]).SetTarget(target, auto);
	}

	public void ExecuteSweep(List<Vector3> pathNodes, ITargetable finalTarget)
	{
		ClearReservation();
		ChangeState(UnitState.Sweeping);
		((UnitSweepState)_states[UnitState.Sweeping]).SetSweepCommand(pathNodes, finalTarget);
	}

	public void ReturnToPlayer()
	{
		ClearReservation(DetachCause.Disengaged);
		ChangeState(UnitState.Returning);
	}

	public void GetThrown(Vector3 direction, float damage, float knockback, float stunSeconds, Transform source)
	{
		if (CurrentStateEnum == UnitState.Dead) return;
		if (CurrentStateEnum == UnitState.Charging)
		{
			UnitChargeState cs = (UnitChargeState)_states[UnitState.Charging];
			BuilderChargeSettings bs = BuilderChargeSettings.Active;
			if (source != null && cs.IsFrontal(source.position) && !bs.frontalHeavyCanStun)
			{
				// frontal hit while charging: no knockback, no stun, no interrupt. Health still goes down.
				if (damage > 0f) _health.TakeDamage(new DamageInfo { amount = damage, attackerReference = source, type = DamageType.Normal, attackType = AttackType.Heavy });
				return;
			}
		}
		ClearReservation(DetachCause.Thrown);
		((UnitStunnedState)_states[UnitState.Stunned]).Setup(direction, knockback, stunSeconds);
		ChangeState(UnitState.Stunned);
		if (damage > 0f) _health.TakeDamage(new DamageInfo { amount = damage, attackerReference = source, type = DamageType.Normal, attackType = AttackType.Heavy });
	}

	public void Despawn()
	{
		if (CarriedPickup != null)
		{
			CarriedPickup.Deliver();
			CarriedPickup = null;
		}
		Manager.ReturnUnit(InternalData);
		Pool.ReturnAgent(this);
	}

	public void ClearReservation(DetachCause cause = DetachCause.Other)
	{
		LastDetachCause = cause;
		if (ReservedTarget != null)
		{
			ReservedTarget.CancelReservation(this);
			ReservedTarget = null;
		}
		LastDetachCause = DetachCause.Other;
	}

	public void SetReservedTarget(AttachableTarget target)
	{
		ReservedTarget = target;
	}

	public void OnAttachedToTarget(AttachableTarget target)
	{
		PickupItem pickup = target.GetComponent<PickupItem>();
		if (pickup != null)
		{
			target.CancelReservation(this);
			if (pickup.TryCollect(this))
			{
				CarriedPickup = pickup;
			}
			ChangeState(UnitState.PickingUp);
			return;
		}
		if (target.GetComponent<ResourceSource>() != null)
		{
			target.CancelReservation(this);
			ChangeState(UnitState.Carrying);
		}
		else if (CurrentStateEnum != UnitState.Interacting)
		{
			ChangeState(UnitState.Interacting);
			((UnitInteractState)_states[UnitState.Interacting]).SetTarget(target);
		}
	}

	public void OnDetachedFromTarget()
	{
		if (CurrentStateEnum == UnitState.Interacting)
		{
			ChangeState(UnitState.Moving);
		}
	}

	private void AssignGuardFlag(GuardFlag flag)
	{
		CurrentGuardFlag = flag;
	}

	public void EnterGuardMode(GuardFlag flag)
	{
		AssignGuardFlag(flag);
		flag.AddUnit(this);
		ChangeState(UnitState.AtFlag);
		((UnitGuardState)_states[UnitState.AtFlag]).SetFlag(flag);
	}

	public void ReacquireOrReturn()
	{
		ClearReservation();
		if (reacquireAfterTargetLost)
		{
			AttachableTarget next = FindClosestTarget();
			if (next != null && next.TryReserveSlot(this))
			{
				SetReservedTarget(next);
				MoveToTarget(next);
				return;
			}
		}
		ReturnToPlayer();
	}

	public void ReceiveAggro(AttachableTarget enemyTarget)
	{
		if (IsBusy() || CurrentStateEnum == UnitState.Sweeping || CurrentStateEnum == UnitState.Returning || CurrentStateEnum == UnitState.Dead) return;
		if (CurrentStateEnum == UnitState.Moving && ReservedTarget != null) return;
		if (enemyTarget.TryReserveSlot(this))
		{
			SetReservedTarget(enemyTarget);
			MoveToTarget(enemyTarget);
		}
	}

	public AttachableTarget FindClosestTarget()
	{
		Collider[] array = Physics.OverlapSphere(base.transform.position, searchRadius, targetLayer);
		AttachableTarget closestEnemy = null;
		float closestEnemyDist = float.MaxValue;
		AttachableTarget closestObject = null;
		float closestObjectDist = float.MaxValue;
		for (int i = 0; i < array.Length; i++)
		{
			AttachableTarget componentInParent = array[i].GetComponentInParent<AttachableTarget>();
			if (componentInParent == null || !componentInParent.CanBeEngaged)
			{
				continue;
			}
			Health targetHealth = componentInParent.GetComponent<Health>();
			if (targetHealth != null && targetHealth.IsDead) continue;
			if (componentInParent.IsIndestructible) continue;
			float dist = Vector3.Distance(base.transform.position, componentInParent.transform.position);
			if (componentInParent.Team == TargetTeam.Enemy)
			{
				if (dist < closestEnemyDist && CanReach(componentInParent.transform.position)) { closestEnemyDist = dist; closestEnemy = componentInParent; }
			}
			else if (componentInParent.Team == TargetTeam.Object)
			{
				MovableObject mv = componentInParent.GetComponent<MovableObject>();
				if (mv != null && mv.IsCart) continue;
				if (dist < closestObjectDist && CanReach(componentInParent.transform.position)) { closestObjectDist = dist; closestObject = componentInParent; }
			}
		}
		return closestEnemy != null ? closestEnemy : closestObject;
	}

	public bool CanReach(Vector3 worldPos)
	{
		if (NavAgent == null || !NavAgent.isOnNavMesh) return true;
		if (!NavMesh.SamplePosition(worldPos, out NavMeshHit hit, 3f, NavMesh.AllAreas)) return false;
		if (_reachPath == null) _reachPath = new NavMeshPath();
		return NavMesh.CalculatePath(transform.position, hit.position, NavMesh.AllAreas, _reachPath)
			&& _reachPath.status == NavMeshPathStatus.PathComplete;
	}

	public bool IsBusy()
	{
		return BusyStates.Contains(CurrentStateEnum);
	}

	private void HandleDeath()
	{
		ClearReservation(DetachCause.AttackerDied);
		if (CarriedPickup != null)
		{
			CarriedPickup.Drop(transform.position);
			CarriedPickup = null;
		}
		if (Pool != null)
		{
			Pool.ActiveAgents.Remove(this);
		}
		Manager.ProcessUnitDeath(this);
		ChangeState(UnitState.Dead);
		PlayDeathEffect();
	}

	private void PlayDeathEffect()
	{
		if (UnitLossNotificationUI.Instance != null)
		{
			UnitLossNotificationUI.Instance.ShowMessage($"{Type} Lost!");
		}
		UnitDeathVisual deathVisual = GetComponent<UnitDeathVisual>();
		if (deathVisual != null)
		{
			deathVisual.PlayDeath(() => Object.Destroy(gameObject));
			return;
		}
		Sequence sequence = DOTween.Sequence();
		sequence.Join(transform.DOScale(Vector3.zero, 0.4f).SetEase(Ease.InBack));
		sequence.OnComplete(delegate
		{
			Object.Destroy(gameObject);
		});
	}

	public void PlayDespawnEffect(System.Action onComplete)
	{
		transform.DOScale(Vector3.zero, 0.25f).SetEase(Ease.InQuad).OnComplete(delegate
		{
			transform.localScale = Vector3.one;
			onComplete?.Invoke();
		});
	}

	private void OnDestroy()
	{
		if (_health != null)
		{
			_health.OnDeath.RemoveListener(HandleDeath);
		}
	}
}
