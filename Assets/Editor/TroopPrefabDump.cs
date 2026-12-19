using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class TroopPrefabDump
{
    [MenuItem("Tools/Test Arena/Dump Troop Prefabs")]
    public static void Dump()
    {
        UnitPool pool = Object.FindObjectOfType<UnitPool>();
        if (pool == null) { Debug.LogWarning("[Dump] No UnitPool in the open scene. Open Prototype_Level first."); return; }
        SerializedProperty list = new SerializedObject(pool).FindProperty("prefabConfigs");

        Dictionary<UnitType, HashSet<string>> rootComps = new Dictionary<UnitType, HashSet<string>>();
        StringBuilder sb = new StringBuilder("[Dump] Troop prefabs\n");
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty el = list.GetArrayElementAtIndex(i);
            UnitType type = (UnitType)el.FindPropertyRelative("type").enumValueIndex;
            UnitAgent prefab = el.FindPropertyRelative("prefab").objectReferenceValue as UnitAgent;
            if (prefab == null) { sb.AppendLine(type + ": NO PREFAB"); continue; }

            HashSet<string> names = new HashSet<string>();
            sb.AppendLine("=== " + type + "  (" + AssetDatabase.GetAssetPath(prefab.gameObject) + ")");
            sb.Append("Root components: ");
            foreach (Component c in prefab.GetComponents<Component>())
                if (c != null) { names.Add(c.GetType().Name); sb.Append(c.GetType().Name + ", "); }
            sb.AppendLine();
            rootComps[type] = names;

            foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (t == prefab.transform) continue;
                sb.Append("  child " + t.name + ": ");
                foreach (Component c in t.GetComponents<Component>())
                    if (c != null && !(c is Transform)) sb.Append(c.GetType().Name + ", ");
                sb.AppendLine();
            }
        }

        // what Builder has that Melee does not, and the other way round
        if (rootComps.ContainsKey(UnitType.Builder) && rootComps.ContainsKey(UnitType.Melee))
        {
            HashSet<string> b = rootComps[UnitType.Builder], m = rootComps[UnitType.Melee];
            sb.AppendLine("\n>>> Only on Builder: " + string.Join(", ", Diff(b, m)));
            sb.AppendLine(">>> Only on Melee: " + string.Join(", ", Diff(m, b)));
        }
        Debug.Log(sb.ToString());
    }

    private static string[] Diff(HashSet<string> a, HashSet<string> b)
    {
        List<string> r = new List<string>();
        foreach (string s in a) if (!b.Contains(s)) r.Add(s);
        return r.ToArray();
    }
}
