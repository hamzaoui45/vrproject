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
        outp.Add("---- extincteurs");
        foreach (var fe in Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool was = fe.gameObject.activeSelf; fe.gameObject.SetActive(true);
            var model = fe.transform.Find("Modèle");
            string cols = "";
            foreach (var c in fe.GetComponentsInChildren<Collider>()) cols += " [" + c.name + " " + c.bounds.center.ToString("F2") + (c.isTrigger ? " trig" : "") + "]";
            var grab = fe.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            outp.Add(fe.name + " pivot " + fe.transform.position.ToString("F2") + " modèle " + (model ? model.GetComponentInChildren<Renderer>().bounds.center.ToString("F2") : "-")
                + " attach " + (grab && grab.attachTransform ? grab.attachTransform.position.ToString("F2") : "pivot") + cols);
            fe.gameObject.SetActive(was);
        }
        outp.Add("---- murs");
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            string n = r.gameObject.name.ToLower();
            if (!(n.StartsWith("wall") || n.Contains("mur") || n.StartsWith("door") || n.Contains("window"))) continue;
            Bounds b = r.bounds;
            if (b.min.x > -9.5f && b.max.z < 16f && b.min.z > -0.6f) continue;   // seulement les murs du bord
            outp.Add(Path(r.transform) + "  min " + b.min.ToString("F2") + " max " + b.max.ToString("F2"));
        }
        File.WriteAllLines("vr_audit.txt", outp);
        Debug.Log("VR audit written");
    }

    static string Path(Transform t) { string p = t.name; while (t.parent != null) { t = t.parent; p = t.name + "/" + p; } return p; }
}
