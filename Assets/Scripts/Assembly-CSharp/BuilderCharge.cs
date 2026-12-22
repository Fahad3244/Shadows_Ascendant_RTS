using System.Collections.Generic;
using UnityEngine;

// Triggers the Builder charge. The key is configurable. TriggerCharge() can also be called by AI, UI or a command.
public class BuilderCharge : MonoBehaviour
{
    private static BuilderCharge _instance;
    private float _readyAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("BuilderCharge");
        _instance = go.AddComponent<BuilderCharge>();
        DontDestroyOnLoad(go);
    }

    public static void TriggerCharge() { if (_instance != null) _instance.Fire(); }

    private void Update()
    {
        BuilderChargeSettings s = BuilderChargeSettings.Active;
        if (s.keyEnabled && Input.GetKeyDown(s.triggerKey)) Fire();
    }

    private void Fire()
    {
        if (Time.time < _readyAt) return;
        PlayerController pc = FindObjectOfType<PlayerController>();
        UnitPool pool = FindObjectOfType<UnitPool>();
        PlayerTargetingManager ptm = FindObjectOfType<PlayerTargetingManager>();
        if (pc == null || pool == null) return;

        bool hasTarget = ptm != null && ptm.CurrentTarget != null && (ptm.CurrentTarget as Object) != null;
        Vector3 targetPos = hasTarget ? ptm.CurrentTarget.GetTransform().position : Vector3.zero;

        List<UnitAgent> builders = new List<UnitAgent>();
        foreach (UnitAgent a in pool.ActiveAgents)
            if (a != null && a.gameObject.activeInHierarchy && a.Type == UnitType.Builder
                && a.CurrentStateEnum != UnitState.Dead && a.CurrentStateEnum != UnitState.Stunned
                && a.CurrentStateEnum != UnitState.PickingUp && a.CurrentStateEnum != UnitState.Carrying
                && a.CurrentStateEnum != UnitState.AtFlag)
                builders.Add(a);
        if (builders.Count == 0) return;

        _readyAt = Time.time + BuilderChargeSettings.Active.cooldown;
        foreach (UnitAgent b in builders)
        {
            if (hasTarget)
            {
                Vector3 to = targetPos - b.transform.position;
                to.y = 0f;
                b.StartCharge(to, to.magnitude + 3f);   // each Builder aims at the target and stops just past it
            }
            else b.StartCharge(pc.transform.forward);
        }
    }
}
