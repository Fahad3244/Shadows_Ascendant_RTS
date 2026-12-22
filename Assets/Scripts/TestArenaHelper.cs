using UnityEngine;
using UnityEngine.SceneManagement;

public class TestArenaHelper : MonoBehaviour
{
    public Transform player;
    public SwarmController swarm;
    public Transform[] spawns;
    public GameObject helpPanel;
    public string[] spawnNames;   // level only: names for the Tab menu

    private bool _menu;
    private GUIStyle _tag;
    private float _vis;
    private int _sel;
    private GUIStyle _style;

    private bool HasMenu
    {
        get { return spawnNames != null && spawns != null && spawns.Length > 0 && spawnNames.Length == spawns.Length; }
    }

    private void Update()
    {
        for (int i = 0; i < spawns.Length && i < 9; i++)
            if (Input.GetKeyDown(KeyCode.F1 + i)) Teleport(spawns[i]);

        // 10th station (S9) uses 0 because F10 is taken by screen recording
        if (spawns.Length > 9 && Input.GetKeyDown(KeyCode.Alpha0)) Teleport(spawns[9]);

        if (Input.GetKeyDown(KeyCode.F12))
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        if (Input.GetKeyDown(KeyCode.N))
            foreach (EnemyBase e in FindObjectsOfType<EnemyBase>()) e.Stun(5f);

        // Test keys: J = heavy hit on the nearest enemy (staggers), I = light hit (never staggers)
        if ((Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.I)) && player != null)
        {
            bool heavy = Input.GetKeyDown(KeyCode.J);
            EnemyBase best = null;
            float bd = 25f;
            foreach (EnemyBase e in FindObjectsOfType<EnemyBase>())
            {
                float d = Vector3.Distance(e.transform.position, player.position);
                if (d < bd) { bd = d; best = e; }
            }
            Health h = best != null ? best.GetComponent<Health>() : null;
            if (h != null)
            {
                h.TakeDamage(new DamageInfo
                {
                    amount = 1f,
                    attackerReference = player,
                    type = DamageType.Normal,
                    attackType = heavy ? AttackType.Heavy : AttackType.Light,
                    interruptSeconds = heavy ? 1.5f : 0f
                });
            }
        }

        if (Input.GetKeyDown(KeyCode.C))
        {
            UnitAgent.TestConcealMelee = !UnitAgent.TestConcealMelee;
            foreach (UnitAgent u in FindObjectsOfType<UnitAgent>())
                u.SetConcealed(UnitAgent.TestConcealMelee && u.Type == UnitType.Melee);
        }

        if (Input.GetKeyDown(KeyCode.V)) UnitAgent.TestFearRanged = !UnitAgent.TestFearRanged;

        HandleMenu();
        _vis = Mathf.MoveTowards(_vis, _menu ? 1f : 0f, Time.deltaTime / 0.2f);
    }

    private void HandleMenu()
    {
        if (!HasMenu) return;
        if (Input.GetKeyDown(KeyCode.Tab)) _menu = !_menu;
        if (!_menu) return;
        if (Input.GetKeyDown(KeyCode.LeftBracket)) _sel = (_sel - 1 + spawns.Length) % spawns.Length;
        if (Input.GetKeyDown(KeyCode.RightBracket)) _sel = (_sel + 1) % spawns.Length;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            Teleport(spawns[_sel]);
            _menu = false;
        }
    }

    private void Tag(string text, float y, Color c)
    {
        if (_tag == null)
        {
            _tag = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }
        _tag.normal.textColor = c;
        Rect tr = new Rect(10f, Screen.height - y, 340f, 28f);
        GUI.DrawTexture(tr, UiEase.Solid(new Color(0.05f, 0.07f, 0.10f, 0.85f)));
        GUI.Label(tr, text, _tag);
    }

    private void OnGUI()
    {
        if (UnitAgent.TestConcealMelee) Tag("MELEE TROOPS CONCEALED (C)", 62f, new Color(0.4f, 0.9f, 1f));
        if (UnitAgent.TestFearRanged) Tag("RANGED HITS CAUSE FEAR (V)", 94f, new Color(1f, 0.85f, 0.4f));
        if (_vis <= 0f || !HasMenu) return;
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
            _style.normal.textColor = new Color(0.9f, 0.92f, 0.95f);
        }
        string t = "<b><color=#7fd1ff>STATIONS</color></b>   <color=#888888>[ ] choose   Enter go   Tab close</color>\n\n";
        for (int i = 0; i < spawnNames.Length; i++)
        {
            string key = i < 9 ? "F" + (i + 1) : "  ";
            string line = key + "   " + spawnNames[i];
            t += i == _sel ? "<color=#ffd966><b>> " + line + "</b></color>\n" : "   " + line + "\n";
        }
        float w = 380f;
        float h = _style.CalcHeight(new GUIContent(t), w - 24f) + 20f;
        float e = UiEase.OutCubic(_vis);
        Rect r = new Rect(Mathf.Lerp(-w, 10f, e), Screen.height * 0.5f - h * 0.5f, w, h);
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, _vis);
        GUI.DrawTexture(r, UiEase.Solid(new Color(0.05f, 0.07f, 0.10f, 0.92f)));
        GUI.Label(new Rect(r.x + 12f, r.y + 10f, w - 24f, h - 20f), t, _style);
        GUI.color = old;
    }

    private void Teleport(Transform spawn)
    {
        if (player == null || spawn == null) return;
        if (swarm != null) swarm.DespawnAllImmediate();
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.SetPositionAndRotation(spawn.position, spawn.rotation);
        if (cc != null) cc.enabled = true;
    }
}
