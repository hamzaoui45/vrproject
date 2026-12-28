using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Menu Tools > VR > Dump boutons muraux : positions de l'alarme et des boutons / appareils muraux
public static class ButtonDump
{
    [MenuItem("Tools/VR/Dump boutons muraux")]
    public static void Run()
    {
        var sb = new StringBuilder();
        var types = new[] { typeof(AlarmButton), typeof(ExtractionButton), typeof(EmergencyPhone), typeof(LightSwitch), typeof(Breaker), typeof(PowerPanel), typeof(EyewashStation), typeof(PhoneKey), typeof(BadgeReader) };
        foreach (var t in types)
            foreach (Component c in Object.FindObjectsByType(t, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>())
            {
                var rs = c.GetComponentsInChildren<Renderer>(true);
                Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(c.transform.position, Vector3.zero);
                foreach (var r in rs) b.Encapsulate(r.bounds);
                string wall = "";
                foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                    if (Physics.Raycast(b.center, d, out RaycastHit h, 0.6f, ~0, QueryTriggerInteraction.Ignore) && !h.transform.IsChildOf(c.transform))
                        wall += " mur " + d + " à " + h.distance.ToString("F2") + " (" + h.collider.name + ")";
                sb.AppendLine(t.Name + " : " + FullSweep.PathOf(c.transform) + " pos " + c.transform.position.ToString("F2") + " rot " + c.transform.eulerAngles.ToString("F0")
                    + " | centre " + b.center.ToString("F2") + " taille " + b.size.ToString("F2") + wall
                    + " | enfants : " + string.Join(", ", c.GetComponentsInChildren<Transform>(true).Skip(1).Take(8).Select(x => x.name)));
            }
        var alarm = Object.FindAnyObjectByType<AlarmButton>();
        if (alarm != null)
        {
            var so = new SerializedObject(alarm);
            var light = so.FindProperty("alarmLight").objectReferenceValue as Transform;
            sb.AppendLine("Gyrophare : " + (light ? FullSweep.PathOf(light) + " " + light.position.ToString("F2") : "-"));
            sb.AppendLine("Parent alarme : " + (alarm.transform.parent ? FullSweep.PathOf(alarm.transform.parent) : "-"));
        }
        File.WriteAllText("buttons_dump.txt", sb.ToString());
    }
}
