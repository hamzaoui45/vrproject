using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static class LayoutDump
{
    [MenuItem("Tools/VR/Dump Layout")]
    public static void Dump()
    {
        var sb = new StringBuilder();
        var tri = NavMesh.CalculateTriangulation();
        Bounds nb = new Bounds(tri.vertices.Length > 0 ? tri.vertices[0] : Vector3.zero, Vector3.zero);
        foreach (var v in tri.vertices) nb.Encapsulate(v);
        sb.AppendLine("NAVMESH " + nb.min.ToString("F2") + " " + nb.max.ToString("F2"));

        foreach (string name in new[] { "wall01", "floor", "roof", "pillar", "glass_frame", "glass", "table with drawers", "shelf", "shelf showcase", "rack", "chair", "tap", "Box", "analytical_lab_instruments", "Beaker", "Erlenmeyer_flask with water", "Graduated_Cylinder with liquid" })
        {
            string[] g = AssetDatabase.FindAssets(name + " t:Prefab");
            foreach (string guid in g)
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) != name) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
                Bounds b = Bounds(inst);
                sb.AppendLine("PREFAB " + name + " size=" + b.size.ToString("F2") + " pivotToMin=" + (b.min - inst.transform.position).ToString("F2") + " rot=" + inst.transform.eulerAngles.ToString("F0") + " scale=" + inst.transform.localScale.ToString("F2"));
                Object.DestroyImmediate(inst);
            }
        }

        foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (go.transform.parent != null) continue;
            Bounds b = Bounds(go);
            var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
            sb.AppendLine((go.activeInHierarchy ? "" : "[off] ") + go.name + (src ? " <" + src.name + ">" : "") + " pos=" + go.transform.position.ToString("F2") + " rot=" + go.transform.eulerAngles.ToString("F0") + " scale=" + go.transform.localScale.ToString("F2") + " b=" + b.min.ToString("F2") + ".." + b.max.ToString("F2"));
        }
        var npc = Object.FindAnyObjectByType<NPCRoam>(FindObjectsInactive.Include);
        if (npc != null)
        {
            var so = new SerializedObject(npc);
            var exit = so.FindProperty("exitPoint").objectReferenceValue as Transform;
            sb.AppendLine("NPC exitPoint=" + (exit ? exit.name + " " + exit.position.ToString("F2") : "null"));
        }
        File.WriteAllText("layout.txt", sb.ToString());
        Debug.Log("Layout dumped");
    }

    static Bounds Bounds(GameObject go)
    {
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
        return b;
    }
}
