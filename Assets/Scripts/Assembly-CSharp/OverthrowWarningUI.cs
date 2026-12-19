using UnityEngine;

// Draws the Overthrow warning above every target that is past its warning point.
public class OverthrowWarningUI : MonoBehaviour
{
    private static OverthrowWarningUI _instance;
    private GUIStyle _style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("OverthrowWarningUI");
        _instance = go.AddComponent<OverthrowWarningUI>();
        DontDestroyOnLoad(go);
    }

    private void OnGUI()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }
        Color old = GUI.color;
        foreach (OverthrowController c in OverthrowController.All)
        {
            if (c == null || !c.WarningVisible) continue;
            Vector3 sp = cam.WorldToScreenPoint(c.WarningAnchor);
            if (sp.z < 0f) continue;

            bool paused = c.State == OverthrowState.AwaitingRecovery;
            float pulse = paused ? 1f : 0.75f + 0.25f * Mathf.Sin(Time.time * 14f);
            Rect r = new Rect(sp.x - 85f, Screen.height - sp.y - 16f, 170f, 32f);

            GUI.color = new Color(1f, 1f, 1f, 0.95f);
            GUI.DrawTexture(r, UiEase.Solid(new Color(0.05f, 0.07f, 0.10f, 0.9f)));
            Rect bar = new Rect(r.x + 4f, r.yMax - 8f, (r.width - 8f) * c.WarningProgress01, 4f);
            GUI.color = paused ? new Color(0.6f, 0.6f, 0.6f) : new Color(1f, 0.35f, 0.15f, pulse);
            GUI.DrawTexture(bar, UiEase.Solid(Color.white));

            GUI.color = Color.white;
            _style.normal.textColor = paused ? new Color(0.7f, 0.7f, 0.7f) : new Color(1f, 0.85f, 0.3f, pulse);
            string t = paused ? "OVERTHROW PAUSED" : "OVERTHROW " + c.Remaining.ToString("F1") + "s";
            GUI.Label(new Rect(r.x, r.y - 3f, r.width, 24f), t, _style);
        }
        GUI.color = old;
    }
}
