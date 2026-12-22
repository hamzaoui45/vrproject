using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Une étagère avec UN SEUL collider en boîte englobe aussi les flacons posés dessus :
// le rayon des manettes s'arrête sur cette boîte invisible et n'atteint jamais le flacon.
// On remplace la boîte par des colliders qui suivent la vraie forme de l'étagère (planches et montants).
public static class ShelfColliderFix
{
    [MenuItem("Tools/VR/Corriger colliders etageres")]
    public static void Fix()
    {
        var log = new StringBuilder();
        var bottles = Object.FindObjectsByType<ChemicalBottle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (BoxCollider box in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (box.isTrigger || box.GetComponentInParent<ChemicalBottle>() != null) continue;
            if (box.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>() != null) continue;
            Bounds b = box.bounds;
            bool holdsBottle = false;
            foreach (var cb in bottles) if (b.Contains(cb.transform.position + Vector3.up * 0.1f)) holdsBottle = true;
            if (!holdsBottle) continue;

            Transform shelf = box.transform.parent != null ? box.transform.parent : box.transform;
            int made = 0;
            foreach (Renderer rr in shelf.GetComponentsInChildren<Renderer>(true))
                log.AppendLine("   " + Path(rr.transform) + " size " + rr.bounds.size.ToString("F2") + " center " + rr.bounds.center.ToString("F2") + " mf " + (rr.GetComponent<MeshFilter>() != null) + " col " + (rr.GetComponent<Collider>() != null));
            log.AppendLine("   enfants directs : " + shelf.childCount + " | parent " + (shelf.parent ? shelf.parent.name : "-"));
            foreach (MeshFilter mf in shelf.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                // Collider existant sur le maillage : on garde seulement un MeshCollider non convexe (forme exacte)
                foreach (Collider c in mf.GetComponents<Collider>())
                {
                    log.AppendLine("   collider sur " + mf.name + " : " + c.GetType().Name + (c is MeshCollider m0 ? " convexe " + m0.convex : "") + " actif " + c.enabled);
                    if (c is MeshCollider m1 && !m1.convex) continue;
                    c.enabled = false;
                }
                if (mf.GetComponent<MeshCollider>() is MeshCollider exist && !exist.convex && exist.enabled) { made++; continue; }
                if (mf.GetComponentInParent<ChemicalBottle>() != null) continue;
                var r = mf.GetComponent<Renderer>();
                if (r == null || !b.Intersects(r.bounds)) continue;
                // On ne garde que la structure (planches, montants) : pas les petits objets décoratifs posés dessus
                Vector3 s = r.bounds.size;
                bool structure = (s.x > 0.4f || s.z > 0.4f) && s.y < 0.12f || s.y > 1.0f;
                if (!structure) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                made++;
            }
            log.AppendLine(Path(box.transform) + " : boîte " + b.size.ToString("F2") + " remplacée par " + made + " colliders de forme");
            if (made > 0) box.enabled = false;
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        File.WriteAllText("shelf_fix.txt", log.Length > 0 ? log.ToString() : "aucune étagère concernée");
        Debug.Log(log.ToString());
    }

    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
