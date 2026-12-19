using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(TargetableEntity))]
public class AttachableTarget : MonoBehaviour
{
	[Header("Configuration")]
	[Tooltip("Optional. If set, overrides Max Attach Slots.")]
	[SerializeField]
	private AttachmentSettings settings;

	[SerializeField]
	private int maxAttachSlots = 5;

	[SerializeField]
	private float attachRadius = 1.5f;

	[SerializeField]
	private float attachPointHeight;

	[Tooltip("-1 = use Attach Point Height x Attach Radius. Otherwise the exact ring height above the pivot.")]
	[SerializeField]
	private float ringHeightOverride = -1f;

	[Header("Movement Rules")]
	[Tooltip("How many units must be attached before this object can be swept/moved? Set to 0 if immovable.")]
	[SerializeField]
	private int requiredUnitsToMove;

	[Header("Interaction")]
	[SerializeField]
	private InteractionCategory category = InteractionCategory.Breakable;

	[Tooltip("Speed with the minimum troops attached.")]
	[SerializeField]
	private float minMoveSpeed = 2f;

	[Tooltip("Speed with every slot filled.")]
	[SerializeField]
	private float maxMoveSpeed = 5f;

	[Tooltip("Damage multiplier for troops attacking from the front once all slots are full.")]
	[SerializeField]
	private float frontAttackMultiplier = 0.5f;

	[Header("Front Attack (Hostiles only)")]
	[SerializeField]
	private int maxFrontAttackers = 4;

	[SerializeField]
	private float frontRadius = 2.5f;

	[Tooltip("Total spread angle of the front arc, in degrees.")]
	[SerializeField]
	private float frontArcAngle = 90f;

	[Header("UI")]
	[SerializeField]
	private AttachPointUI uiPrefab;

	[SerializeField]
	private Vector3 uiOffset = new Vector3(0f, 2f, 0f);

	[Header("Attach Point UI")]
	[SerializeField]
	private Color requirementColor = new Color(0.6f, 0.6f, 0.6f);

	[SerializeField]
	private Color metColor = new Color(0.2f, 0.5f, 1f);

	[Tooltip("Seconds the enemy symbol stays visible after the last damage or troop leaving. 0 = hide immediately.")]
	[SerializeField]
	private float underAttackLinger = 3f;

	[Header("Small Breakables (set by BreakableObject)")]
	[SerializeField]
	private int unlimitedRingSlots = 8;

	[SerializeField]
	private float unlimitedRingSpacing = 0.8f;

	private List<UnitAgent> _attachedUnits = new List<UnitAgent>();

	private List<UnitAgent> _frontUnits = new List<UnitAgent>();

	private Dictionary<UnitAgent, int> _frontSlotIndex = new Dictionary<UnitAgent, int>();

	private Vector3 _frontAnchorDir;

	private HashSet<UnitAgent> _incomingUnits = new HashSet<UnitAgent>();

	private AttachPointUI _uiInstance;

	private TargetableEntity _baseTarget;

	private Health _health;

	private EnemyBase _enemy;

	private PlayerTargetingManager _ptm;

	private bool _hasTakenDamage;

	private string _lastLabel;

	private float _lastDamageTime = -999f;

	private float _lastHp = -1f;

	private bool _unlimitedSlots;

	private Dictionary<UnitAgent, int> _slotIndex = new Dictionary<UnitAgent, int>();

	private float RingY(float radius)
	{
		return ringHeightOverride >= 0f ? ringHeightOverride : attachPointHeight * radius;
	}

	private Vector3 SlotWorldPosition(int i)
	{
		float f = (float)i * (360f / (float)maxAttachSlots) * (MathF.PI / 180f);
		return transform.position + new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * attachRadius + Vector3.up * RingY(attachRadius);
	}

	private void AssignSlot(UnitAgent agent)
	{
		if (_slotIndex.ContainsKey(agent)) return;
		if (_unlimitedSlots || maxAttachSlots <= 0)
		{
			return;
		}
		Vector3 from = agent.transform.position;
		bool hasStart = NavMesh.SamplePosition(from, out NavMeshHit startHit, 2f, NavMesh.AllAreas);
		int best = -1;
		int bestAny = -1;
		float bestD = float.MaxValue;
		float bestAnyD = float.MaxValue;
		for (int i = 0; i < maxAttachSlots; i++)
		{
			if (_slotIndex.ContainsValue(i))
			{
				continue;
			}
			Vector3 p = SlotWorldPosition(i);
			float d = (p - from).sqrMagnitude;
			if (d < bestAnyD)
			{
				bestAnyD = d;
				bestAny = i;
			}
			if (d >= bestD || !hasStart)
			{
				continue;
			}
			NavMeshHit hit;
			if (NavMesh.SamplePosition(p, out hit, 1.5f, NavMesh.AllAreas) && !NavMesh.Raycast(startHit.position, hit.position, out _, NavMesh.AllAreas))
			{
				bestD = d;
				best = i;
			}
		}
		int chosen = ((best != -1) ? best : bestAny);
		if (chosen != -1)
		{
			_slotIndex[agent] = chosen;
		}
	}

	public bool IsLocked { get; private set; }

	public bool IsIndestructible { get; private set; }

	public void SetUnlimitedSlots(bool value)
	{
		_unlimitedSlots = value;
	}

	public void SetIndestructible(bool value)
	{
		IsIndestructible = value;
	}

	public bool IsInteractable => isActiveAndEnabled && !IsLocked && (_health == null || !_health.IsDead);

	public void SetLocked(bool locked)
	{
		IsLocked = locked;
		UpdateUI();
	}

	public int AvailableSlots => IsLocked ? 0 : (_unlimitedSlots ? 999 : maxAttachSlots - (_attachedUnits.Count + _incomingUnits.Count));

	public float AttachRadius => attachRadius;

	public int MaxSlots => maxAttachSlots;

	public bool HasFreeSlots => AvailableSlots > 0;

	public int AttachedUnitCount => _attachedUnits.Count;

	public int OccupiedCount => _attachedUnits.Count;

	public int ReservedCount => _incomingUnits.Count;

	public int FrontCount => _frontUnits.Count;

	public static event Action<AttachableTarget, UnitAgent> Attached;
	public static event Action<AttachableTarget, UnitAgent, DetachCause> Detached;
	public static event Action<AttachableTarget> FirstAttached;
	public static event Action<AttachableTarget> AllDetached;

	// Only matters against hostile units. Objects can be used by every troop.
	private bool CanTakeRingPoint(UnitAgent agent)
	{
		if (Category != InteractionCategory.Hostile) return true;
		return agent == null || agent.CanInitiateAttachment;
	}

	// Ring-attached troops only. Light attackers are not in this list.
	public IReadOnlyList<UnitAgent> AttachedUnits => _attachedUnits;
	public bool SupportsOverthrow => _enemy != null;
	public bool IsTargetStunned => _enemy != null && _enemy.IsStunned;
	public bool OverthrowEligible => _enemy != null && _enemy.CanBeOverthrown && _attachedUnits.Count > 0 && !IsTargetStunned && (_health == null || !_health.IsDead);
	public int AttachedCount => _attachedUnits.Count;

	private void NotifyDetached(UnitAgent agent, DetachCause cause)
	{
		if (agent != null)
			agent.AttachmentPhase = (cause == DetachCause.Disengaged || cause == DetachCause.Thrown) ? AttachPhase.Disengaging : AttachPhase.Detached;
		if (Detached != null) Detached(this, agent, cause);
		if (_attachedUnits.Count == 0 && AllDetached != null) AllDetached(this);
	}

	private void LogAttach(string msg)
	{
		if (!CombatDebug.Enabled || _unlimitedSlots) return;
		Debug.Log($"[Attach] {name}: {msg} | cap={maxAttachSlots} occupied={_attachedUnits.Count} reserved={_incomingUnits.Count} front={_frontUnits.Count} points={PointSummary()}");
	}

	private string DescribeEnemy(UnitAgent agent)
	{
		if (_enemy == null) return "";
		return $" aware={_enemy.IsAware} stunned={_enemy.IsStunned} dir={_enemy.GetAttackDirection(agent.transform.position)}";
	}

	public AttachmentPointState GetPointState(int i)
	{
		foreach (KeyValuePair<UnitAgent, int> kv in _slotIndex)
		{
			if (kv.Value == i)
				return _attachedUnits.Contains(kv.Key) ? AttachmentPointState.Occupied : AttachmentPointState.Reserved;
		}
		return AttachmentPointState.Available;
	}

	public bool TryGetReservedPosition(UnitAgent agent, out Vector3 pos)
	{
		pos = default;
		if (_unlimitedSlots || maxAttachSlots <= 0) return false;
		if (!_slotIndex.TryGetValue(agent, out int i)) return false;
		pos = SlotWorldPosition(i);
		return true;
	}

	// Move an agent's reservation to a different free point. Returns false if none is available.
	public bool TryReassignPoint(UnitAgent agent)
	{
		if (_unlimitedSlots || maxAttachSlots <= 0) return false;
		if (!_incomingUnits.Contains(agent)) return false;
		if (!_slotIndex.TryGetValue(agent, out int old)) return false;

		Vector3 from = agent.transform.position;
		int best = -1;
		float bestD = float.MaxValue;
		for (int i = 0; i < maxAttachSlots; i++)
		{
			if (i == old || _slotIndex.ContainsValue(i)) continue;
			Vector3 p = SlotWorldPosition(i);
			if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
			if (!agent.CanReach(hit.position)) continue;
			float d = (p - from).sqrMagnitude;
			if (d < bestD) { bestD = d; best = i; }
		}
		if (best < 0) return false;
		_slotIndex[agent] = best;
		LogAttach($"REASSIGNED {agent.name} point {old}->{best}");
		return true;
	}

	private string PointSummary()
	{
		System.Text.StringBuilder sb = new System.Text.StringBuilder("[");
		for (int i = 0; i < maxAttachSlots; i++)
		{
			AttachmentPointState s = GetPointState(i);
			sb.Append(s == AttachmentPointState.Occupied ? 'O' : (s == AttachmentPointState.Reserved ? 'R' : 'A'));
		}
		return sb.Append(']').ToString();
	}

	private Color PointColor(int i)
	{
		AttachmentPointState s = GetPointState(i);
		return s == AttachmentPointState.Occupied ? Color.red : (s == AttachmentPointState.Reserved ? Color.yellow : Color.cyan);
	}

	public bool CanBeMoved
	{
		get
		{
			if (requiredUnitsToMove > 0)
			{
				return AttachedUnitCount >= requiredUnitsToMove;
			}
			return false;
		}
	}

	public TargetTeam Team => _baseTarget.Team;

	// Enemies are always Hostile, whatever the Inspector says
	public InteractionCategory Category => _baseTarget != null && _baseTarget.Team == TargetTeam.Enemy ? InteractionCategory.Hostile : category;

	public float FrontAttackMultiplier => frontAttackMultiplier;

	public int RequiredUnits => requiredUnitsToMove;

	public bool MeetsRequirement => AttachedUnitCount >= requiredUnitsToMove;

	public float FrontRadius => frontRadius;

	public bool CanJoinFront => Category == InteractionCategory.Hostile && _frontUnits.Count < maxFrontAttackers;

	public bool CanBeEngaged => HasFreeSlots || CanJoinFront;

	public bool IsFrontAttacker(UnitAgent agent) => _frontUnits.Contains(agent);

	private bool IsUnderAttack =>
		_attachedUnits.Count > 0 || _incomingUnits.Count > 0 || _frontUnits.Count > 0 ||
		Time.time - _lastDamageTime < underAttackLinger;

	private void TrackDamage()
	{
		if (_health == null)
		{
			return;
		}
		if (_lastHp >= 0f && _health.CurrentHP < _lastHp)
		{
			_lastDamageTime = Time.time;
		}
		_lastHp = _health.CurrentHP;
	}

	public bool TryPromoteFront(UnitAgent agent)
	{
		if (!_frontUnits.Contains(agent) || !HasFreeSlots || !CanTakeRingPoint(agent))
		{
			return false;
		}
		_frontUnits.Remove(agent);
		_frontSlotIndex.Remove(agent);
		_attachedUnits.Add(agent);
		AssignSlot(agent);
		UpdateUI();
		LogAttach($"PROMOTED front->ring {agent.name}");
		return true;
	}

	public float GetMoveSpeed()
	{
		int min = Mathf.Max(1, requiredUnitsToMove);
		int n = Mathf.Clamp(AttachedUnitCount, min, maxAttachSlots);
		float t = maxAttachSlots > min ? (float)(n - min) / (maxAttachSlots - min) : 1f;
		return Mathf.Lerp(minMoveSpeed, maxMoveSpeed, t);
	}

	private void Awake()
	{
		if (settings != null)
		{
			maxAttachSlots = settings.maxAttachmentPoints;
		}
		_baseTarget = GetComponent<TargetableEntity>();
		_health = GetComponent<Health>();
		_enemy = GetComponent<EnemyBase>();
		_ptm = UnityEngine.Object.FindObjectOfType<PlayerTargetingManager>();
		if (uiPrefab != null)
		{
			_uiInstance = UnityEngine.Object.Instantiate(uiPrefab, base.transform.position + uiOffset, Quaternion.identity);
			_lastLabel = null;
			UpdateUI();
		}
	}

	private void LateUpdate()
	{
		if (_uiInstance != null)
		{
			_uiInstance.transform.position = transform.position + uiOffset;
		}
	}

	private void OnEnable()
	{
		if (_uiInstance != null)
		{
			_uiInstance.gameObject.SetActive(true);
		}
	}

	private void OnDisable()
	{
		if (_uiInstance != null)
		{
			_uiInstance.gameObject.SetActive(false);
		}
	}

	private void OnDestroy()
	{
		if (_uiInstance != null)
		{
			Destroy(_uiInstance.gameObject);
		}
	}

	private void Update()
	{
		PruneInvalid();
		TrackDamage();
		UpdateUI();
		HandleVisibilityRules();
	}

	private void HandleVisibilityRules()
	{
		if (_uiInstance == null)
		{
			return;
		}
		bool isHostile = Category == InteractionCategory.Hostile;
		bool show = !_unlimitedSlots;
		if (isHostile)
		{
			bool targeted = _ptm != null && _ptm.CurrentTarget == _baseTarget;
			show = targeted || IsUnderAttack;
			if (_health != null && _health.IsDead)
			{
				show = false;
			}
			if (_health != null && _health.MaxHP > 0f)
			{
				_uiInstance.SetHealth01(_health.CurrentHP / _health.MaxHP);
			}
		}
		_uiInstance.ShowHealthBar(isHostile);
		_uiInstance.SetVisibility(show);
	}

	public bool TryReserveSlot(UnitAgent agent)
	{
		if (AvailableSlots > 0 && CanTakeRingPoint(agent))
		{
			_incomingUnits.Add(agent);
			AssignSlot(agent);
			UpdateUI();
			LogAttach($"RESERVED ring {agent.name} point={(_slotIndex.TryGetValue(agent, out int s) ? s : -1)}");
			return true;
		}
		if (CanJoinFront)
		{
			if (_frontUnits.Count == 0)
			{
				Vector3 d = agent.transform.position - transform.position;
				d.y = 0f;
				_frontAnchorDir = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
			}
			int idx = 0;
			while (_frontSlotIndex.ContainsValue(idx))
			{
				idx++;
			}
			_frontSlotIndex[agent] = idx;
			_frontUnits.Add(agent);
			LogAttach($"RESERVED front {agent.name}");
			return true;
		}
		LogAttach($"REJECTED {agent.name} (full)");
		return false;
	}

	public void ConfirmAttach(UnitAgent agent)
	{
		bool isFront = _frontUnits.Contains(agent);
		HumanPlayerTarget human = GetComponent<HumanPlayerTarget>();
		if (human != null && (isFront || _incomingUnits.Contains(agent)))
		{
			if (human.TryBlock(agent))
			{
				CancelReservation(agent);
				LogAttach($"HUMAN BLOCKED {agent.name}");
				agent.ReturnToPlayer();
				return;
			}
		}
		if (_enemy != null && (isFront || _incomingUnits.Contains(agent)))
		{
			int engaged = _attachedUnits.Count + _incomingUnits.Count + _frontUnits.Count;
			if (_enemy.TryCounter(agent, engaged))
			{
				CancelReservation(agent);
				LogAttach($"COUNTERED {agent.name}");
				return;
			}
		}
		if (isFront)
		{
			LogAttach($"LIGHT ATTACKER (not attached) {agent.name}{DescribeEnemy(agent)}");
			agent.OnAttachedToTarget(this);
			return;
		}
		if (_incomingUnits.Contains(agent))
		{
			if (!_unlimitedSlots && _attachedUnits.Count >= maxAttachSlots)
			{
				Debug.LogWarning($"[Attach] CAPACITY GUARD: {name} is full ({maxAttachSlots}), refusing {agent.name}");
				CancelReservation(agent);
				agent.ReturnToPlayer();
				return;
			}
			_incomingUnits.Remove(agent);
			_attachedUnits.Add(agent);
			AssignSlot(agent);
			LogAttach($"ATTACHED ring {agent.name}{DescribeEnemy(agent)}");
			agent.AttachmentPhase = AttachPhase.Attached;
			if (Attached != null) Attached(this, agent);
			if (_attachedUnits.Count == 1 && FirstAttached != null) FirstAttached(this);
			agent.OnAttachedToTarget(this);
			UpdateUI();
			CheckMoveState();
		}
	}

	public void CancelReservation(UnitAgent agent)
	{
		bool flag = false;
		bool wasRing = false;
		if (_incomingUnits.Contains(agent))
		{
			_incomingUnits.Remove(agent);
			_slotIndex.Remove(agent);
			flag = true;
		}
		else if (_attachedUnits.Contains(agent))
		{
			_attachedUnits.Remove(agent);
			_slotIndex.Remove(agent);
			flag = true;
			wasRing = true;
			CheckMoveState();
		}
		else if (_frontUnits.Remove(agent))
		{
			_frontSlotIndex.Remove(agent);
			flag = true;
		}
		if (flag)
		{
			UpdateUI();
			LogAttach($"RELEASED {agent.name}");
		}
		if (wasRing) NotifyDetached(agent, agent != null ? agent.LastDetachCause : DetachCause.Other);
	}

	private void CheckMoveState()
	{
		if (_baseTarget.Team == TargetTeam.Object && _ptm != null && _ptm.CurrentTarget == _baseTarget)
		{
			if (CanBeMoved)
			{
				GlobalEvents.OnReadyToMove.Invoke(base.gameObject);
			}
			else
			{
				GlobalEvents.OnReadyToMove.Invoke(null);
			}
		}
	}

	public Vector3 GetAttachmentPosition(UnitAgent agent)
	{
		int num = _attachedUnits.IndexOf(agent);
		int assigned;
		if (num != -1 && !_unlimitedSlots && _slotIndex.TryGetValue(agent, out assigned))
		{
			num = assigned;
		}
		if (num == -1 && _frontSlotIndex.TryGetValue(agent, out int frontSlot))
		{
			float t = maxFrontAttackers > 1 ? (float)frontSlot / (maxFrontAttackers - 1) : 0.5f;
			float angle = Mathf.Lerp(-frontArcAngle * 0.5f, frontArcAngle * 0.5f, t);
			Vector3 dir = Quaternion.Euler(0f, angle, 0f) * _frontAnchorDir;
			return transform.position + dir * frontRadius + Vector3.up * attachPointHeight;
		}
		if (num == -1)
		{
			return base.transform.position;
		}
		if (_unlimitedSlots)
		{
			int ring = num / unlimitedRingSlots;
			int inRing = num % unlimitedRingSlots;
			float a = ((float)inRing * (360f / (float)unlimitedRingSlots) + (float)ring * 22.5f) * (MathF.PI / 180f);
			float r = attachRadius + (float)ring * unlimitedRingSpacing;
			return transform.position + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r + Vector3.up * RingY(r);
		}
		return SlotWorldPosition(num);
	}

	public UnitAgent GetPriorityAttachedUnit()
	{
		if (_incomingUnits.Count > 0)
		{
			using HashSet<UnitAgent>.Enumerator enumerator = _incomingUnits.GetEnumerator();
			if (enumerator.MoveNext())
			{
				return enumerator.Current;
			}
		}
		return null;
	}

	private void PruneInvalid()
	{
		int ringBefore = _attachedUnits.Count;
		_attachedUnits.RemoveAll(a => a == null || !a.gameObject.activeInHierarchy);
		int removedRing = ringBefore - _attachedUnits.Count;
		if (removedRing > 0)
		{
			for (int k = 0; k < removedRing; k++) if (Detached != null) Detached(this, null, DetachCause.Other);
			if (_attachedUnits.Count == 0 && AllDetached != null) AllDetached(this);
		}
		_incomingUnits.RemoveWhere(a => a == null || !a.gameObject.activeInHierarchy);
		for (int i = _frontUnits.Count - 1; i >= 0; i--)
		{
			UnitAgent a = _frontUnits[i];
			if (a == null || !a.gameObject.activeInHierarchy)
			{
				_frontUnits.RemoveAt(i);
				if ((object)a != null)
				{
					_frontSlotIndex.Remove(a);
				}
			}
		}
		if (_slotIndex.Count > _attachedUnits.Count + _incomingUnits.Count)
		{
			List<UnitAgent> stale = new List<UnitAgent>();
			foreach (KeyValuePair<UnitAgent, int> kv in _slotIndex)
			{
				if (kv.Key == null || (!_attachedUnits.Contains(kv.Key) && !_incomingUnits.Contains(kv.Key)))
				{
					stale.Add(kv.Key);
				}
			}
			foreach (UnitAgent k in stale)
			{
				_slotIndex.Remove(k);
			}
		}
	}

	private void UpdateUI()
	{
		if (_unlimitedSlots)
		{
			return;
		}
		if (!_uiInstance)
		{
			return;
		}
		string label;
		Color color;
		if (Category == InteractionCategory.Hostile)
		{
			_uiInstance.UpdateCount(AvailableSlots);
			return;
		}
		if (IsLocked)
		{
			label = Category == InteractionCategory.Interactable ? "Done" : "Placed";
			color = Color.cyan;
		}
		else if (requiredUnitsToMove > 0)
		{
			int remaining = requiredUnitsToMove - AttachedUnitCount;
			label = remaining.ToString();
			color = remaining <= 0 ? metColor : requirementColor;
		}
		else
		{
			_uiInstance.UpdateCount(AvailableSlots);
			return;
		}
		string key = label + "|" + ColorUtility.ToHtmlStringRGB(color);
		if (key == _lastLabel)
		{
			return;
		}
		_lastLabel = key;
		_uiInstance.SetText(label, color);
	}

	public void ReleaseAllUnits()
	{
		List<UnitAgent> all = new List<UnitAgent>(_attachedUnits);
		all.AddRange(_incomingUnits);
		all.AddRange(_frontUnits);
		foreach (UnitAgent a in all)
		{
			CancelReservation(a);
			if (a != null)
			{
				a.ReturnToPlayer();
			}
		}
	}

	// Ring-attached troops only. Front attackers are light attackers and do not count as attached.
	public List<UnitAgent> GetAllAttachedUnits()
	{
		return new List<UnitAgent>(_attachedUnits);
	}

	public void RegisterDamage()
	{
		_hasTakenDamage = true;
	}

	public void EjectAllUnits()
	{
		UnitAgent[] array = _attachedUnits.ToArray();
		foreach (UnitAgent agent in array)
		{
			if (agent != null) agent.LastDetachCause = DetachCause.TargetDied;
			CancelReservation(agent);
			if (agent != null) agent.LastDetachCause = DetachCause.Other;
		}
		array = _incomingUnits.ToArray();
		foreach (UnitAgent agent2 in array)
		{
			CancelReservation(agent2);
		}
		foreach (UnitAgent agent3 in _frontUnits.ToArray())
		{
			CancelReservation(agent3);
		}
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.yellow;
		Vector3 vector = base.transform.position + uiOffset;
		Gizmos.DrawLine(base.transform.position, vector);
		Gizmos.DrawWireCube(vector, new Vector3(0.5f, 0.2f, 0.1f));
		Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
		Gizmos.DrawWireSphere(base.transform.position, attachRadius);
		if (maxAttachSlots > 0)
		{
			float num = 360f / (float)maxAttachSlots;
			for (int i = 0; i < maxAttachSlots; i++)
			{
				float f = (float)i * num * (MathF.PI / 180f);
				Vector3 vector2 = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * attachRadius + Vector3.up * RingY(attachRadius);
				Vector3 vector3 = base.transform.position + vector2;
				Gizmos.color = Application.isPlaying ? PointColor(i) : Color.cyan;
				Gizmos.DrawSphere(vector3, 0.25f);
				Gizmos.color = new Color(Gizmos.color.r, Gizmos.color.g, Gizmos.color.b, 0.5f);
				Gizmos.DrawLine(base.transform.position, vector3);
			}
		}
	}
}
