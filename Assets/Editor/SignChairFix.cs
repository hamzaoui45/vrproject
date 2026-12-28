using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu Tools > VR > Retirer panneau extincteurs + deplacer tabouret
// Le panneau noir sur pied devant l'issue de secours du labo masquait la porte et le tabouret
// gênait le passage vers la sortie.
public static class SignChairFix
{
    [MenuItem("Tools/VR/Dump panneau et tabourets")]
    public static void Dump()
    {
        var sb = new StringBuilder();
        var stand = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Pied panneau extincteurs");
        Vector3 c = stand != null ? stand.position : Vector3.zero;
        sb.AppendLine("Panneau : " + (stand ? FullSweep.PathOf(stand) + " " + stand.position.ToString("F2") + " actif " + stand.gameObject.activeInHierarchy : "introuvable"));
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = t.name.ToLower();
            bool chair = n.Contains("chair") || n.Contains("stool") || n.Contains("tabouret") || n.Contains("seat");
            bool door = n.Contains("door") || n.Contains("porte") || n.Contains("issue") || n.Contains("exit") || n.Contains("sortie");
            if (!chair && !door) continue;
            if (Vector3.Distance(t.position, c) > 6f) continue;
            if (chair && t.parent != null && t.parent.name.ToLower().Contains("chair")) continue;
            var r = t.GetComponentInChildren<Renderer>();
            sb.AppendLine((chair ? "SIÈGE " : "porte ") + FullSweep.PathOf(t) + " pos " + t.position.ToString("F2") + " dist " + Vector3.Distance(t.position, c).ToString("F1")
                + (r ? " taille " + r.bounds.size.ToString("F2") : "") + " actif " + t.gameObject.activeInHierarchy);
        }
        File.WriteAllText("sign_chair.txt", sb.ToString());
    }

    [MenuItem("Tools/VR/Retirer panneau extincteurs + deplacer tabouret")]
    public static void Fix()
    {
        var sb = new StringBuilder();
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var stand = all.FirstOrDefault(t => t.name == "Pied panneau extincteurs");
        if (stand != null && stand.gameObject.activeSelf) { Undo.RecordObject(stand.gameObject, "fix"); stand.gameObject.SetActive(false); sb.AppendLine("Panneau extincteurs sur pied : retiré"); }

        Physics.SyncTransforms();
        var exit = all.FirstOrDefault(t => FullSweep.PathOf(t) == "Simulation/Bâtiment (extension)/Porte du laboratoire");   // porte vue sur la capture (panneau EXIT au-dessus)
        Bounds eb = new Bounds();
        bool first = true;
        foreach (var r in exit.GetComponentsInChildren<Renderer>()) { if (first) { eb = r.bounds; first = false; } else eb.Encapsulate(r.bounds); }
        Vector3 exitPos = eb.center; exitPos.y = 0.07f;
        sb.AppendLine("Porte du labo : centre " + eb.center.ToString("F2") + " taille " + eb.size.ToString("F2"));

        // Tabourets à moins de 2,5 m de la sortie : on les écarte vers un endroit libre
        foreach (var chair in all.Where(t => t.name.StartsWith("chair") && t.gameObject.activeInHierarchy))
        {
            Vector3 p = chair.position;
            float d = Vector3.Distance(new Vector3(p.x, 0.07f, p.z), exitPos);
            if (d > 5.0f || Mathf.Abs(p.x - exitPos.x) >= 1.5f) continue;   // dans le passage vers la porte
            Bounds cb = Bounds(chair);
            Vector3 best = p; float bestScore = -1f;
            for (int a = 0; a < 24; a++)
                for (float r = 1.0f; r <= 2.6f; r += 0.4f)
                {
                    Vector3 cand = p + Quaternion.Euler(0, a * 15f, 0) * Vector3.forward * r;
                    float de = Vector3.Distance(new Vector3(cand.x, 0.07f, cand.z), exitPos);
                    // hors du couloir de passage devant la porte (porte dans le plan x, passage le long de z)
                    if (Mathf.Abs(cand.x - exitPos.x) < 1.5f) continue;
                    if (cand.z - exitPos.z < 1.0f) continue;   // côté labo
                    // sol sous le tabouret
                    if (!Physics.Raycast(cand + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y > 0.2f) continue;
                    // place libre (rien d'autre que le sol)
                    Vector3 center = cb.center - p + cand + Vector3.up * 0.05f;
                    var hits = Physics.OverlapBox(center, cb.extents * 1.15f + new Vector3(0.1f, 0f, 0.1f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => !h.transform.IsChildOf(chair) && h.bounds.max.y > 0.15f).ToList();
                    if (hits.Count > 0) continue;
                    float score = 10f - r;   // la place libre la plus proche, hors du passage
                    if (score > bestScore) { bestScore = score; best = cand; }
                }
            if (bestScore < 0f) { sb.AppendLine(chair.name + " : aucune place libre trouvée"); continue; }
            Undo.RecordObject(chair, "fix");
            chair.position = new Vector3(best.x, p.y, best.z);
            sb.AppendLine(chair.name + " : déplacé de " + p.ToString("F2") + " à " + chair.position.ToString("F2") + " (sortie à " + Vector3.Distance(new Vector3(best.x, 0.07f, best.z), exitPos).ToString("F1") + " m au lieu de " + d.ToString("F1") + " m)");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();

        // Photo : vue vers l'issue de secours depuis la pièce
        Vector3 dir = (exitPos - stand.position); dir.y = 0; dir.Normalize();
        Vector3 from = exitPos - dir * 4.0f + Vector3.up * 1.6f;
        var go = new GameObject("Photo");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f;
        go.transform.position = from;
        go.transform.LookAt(exitPos + Vector3.up * 1.0f);
        var rt = new RenderTexture(960, 600, 24);
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(960, 600, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 600), 0, 0); tex.Apply();
        File.WriteAllBytes("photo_sortie.png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        File.WriteAllText("sign_chair.txt", sb.ToString());
    }

    private static Bounds Bounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
