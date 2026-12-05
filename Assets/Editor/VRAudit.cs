using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class VRAudit
{
    [MenuItem("Tools/VR/Audit VR")]
    public static void Run()
    {
        var lines = new List<string>();
        var counts = new SortedDictionary<string, int>();
        foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b == null) continue;
            string ns = b.GetType().Namespace ?? "";
            if (!ns.Contains("XR") && !ns.Contains("Locomotion")) continue;
            string key = b.GetType().FullName;
            counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
            if (key.Contains("Teleport") || key.Contains("Socket") || key.Contains("Interactor") || key.Contains("Provider") || key.Contains("Locomotion"))
                lines.Add(key + " @ " + Path(b.transform) + (b.enabled ? "" : " [disabled]") + (b.gameObject.activeInHierarchy ? "" : " [inactive]"));
        }
        var outp = counts.Select(kv => kv.Value + "  " + kv.Key).ToList();
        outp.Add("----");
        outp.AddRange(lines);
        outp.Add("---- zones de téléportation");
        foreach (var a in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea>(FindObjectsSortMode.None))
            foreach (var c in a.colliders) if (c != null) outp.Add(Path(a.transform) + "  min " + c.bounds.min.ToString("F1") + " max " + c.bounds.max.ToString("F1"));
        outp.Add("---- sockets");
        foreach (var s in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            outp.Add(Path(s.transform) + " @ " + s.transform.position.ToString("F2") + " start=" + (s.startingSelectedInteractable != null ? s.startingSelectedInteractable.name : "-"));
        File.WriteAllLines("vr_audit.txt", outp);
        Debug.Log("VR audit written");
    }

    static string Path(Transform t) { string p = t.name; while (t.parent != null) { t = t.parent; p = t.name + "/" + p; } return p; }
}
