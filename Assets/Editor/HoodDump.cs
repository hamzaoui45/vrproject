using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class HoodDump
{
    [MenuItem("Tools/VR/Dump hotte")]
    public static void Dump()
    {
        var sb = new StringBuilder();
        var ms = Object.FindAnyObjectByType<MixingStation>(FindObjectsInactive.Include);
        if (ms == null) { File.WriteAllText("hood_dump.txt", "no MixingStation"); return; }
        Transform root = ms.transform;
        while (root.parent != null && root.parent.name != "Équipements du labo" && root.parent.parent != null) root = root.parent;
        sb.AppendLine("MixingStation on " + Path(ms.transform) + " pos " + ms.transform.position.ToString("F3"));
        foreach (var c in ms.GetComponents<Collider>()) sb.AppendLine(" collider " + c.GetType().Name + " trigger " + c.isTrigger + " bounds " + c.bounds.center.ToString("F3") + " " + c.bounds.size.ToString("F3"));
        Walk(root, 0, sb);
        foreach (var b in Object.FindObjectsByType<ChemicalBottle>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine("bottle " + b.name + " " + b.transform.position.ToString("F2"));
        foreach (var vs in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var f = vs.GetType().GetField("stepId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null) sb.AppendLine("step " + f.GetValue(vs) + " -> " + vs.GetType().Name + " " + Path(vs.transform) + " " + vs.transform.position.ToString("F1"));
        }
        File.WriteAllText("hood_dump.txt", sb.ToString());
    }
    static void Walk(Transform t, int d, StringBuilder sb)
    {
        if (d > 4) return;
        var r = t.GetComponent<Renderer>();
        sb.AppendLine(new string(' ', d * 2) + t.name + " pos " + t.position.ToString("F3") + (r ? " size " + r.bounds.size.ToString("F3") : "") + " comps " + string.Join(",", System.Array.ConvertAll(t.GetComponents<Component>(), c => c.GetType().Name)));
        foreach (Transform c in t) Walk(c, d + 1, sb);
    }
    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
