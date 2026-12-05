using UnityEditor;
using UnityEngine;

// Modèles 3D du pack « Utilities Prop Pack » (Asset Store) utilisés à la place des formes simples.
// Si le pack n'est pas importé, on garde les formes simples (repli).
public static partial class SimulationBuilder
{
    // Place un modèle : mis à l'échelle à la hauteur voulue, posé au sol, centré sur le point
    private static GameObject Model(string prefab, Transform parent, Vector3 floorPos, float yaw, float targetHeight)
    {
        GameObject go = Kit.Prefab(prefab, parent, floorPos, yaw, Vector3.one);
        if (go == null) return null;
        Bounds b = Kit.Bounds(go);
        if (targetHeight > 0f && b.size.y > 0.001f) go.transform.localScale *= targetHeight / b.size.y;
        b = Kit.Bounds(go);
        go.transform.position += new Vector3(floorPos.x - b.center.x, floorPos.y - b.min.y, floorPos.z - b.center.z);
        return go;
    }

    // Collisions sur chaque maillage (pour poser des objets dessus et bloquer le joueur)
    private static void EnsureColliders(GameObject go)
    {
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
            if (mf.GetComponent<Collider>() == null && mf.sharedMesh != null)
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
    }

    // Couleur de peinture propre pour les casiers (copie du matériau du pack)
    private static void Repaint(GameObject go, string matName, Color paint)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].HasProperty("_Painted_Color")) continue;
                string path = Kit.MaterialFolder + "/" + matName + "_" + mats[i].name + ".mat";
                Material copy = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (copy == null)
                {
                    copy = new Material(mats[i]);
                    AssetDatabase.CreateAsset(copy, path);
                }
                copy.SetColor("_Painted_Color", paint);
                EditorUtility.SetDirty(copy);
                mats[i] = copy;
            }
            r.sharedMaterials = mats;
        }
    }

    // Surface (étagère, paillasse) sous un point : la hauteur réelle du modèle
    private static Vector3 OnSurface(Vector3 slot, float searchUp = 0.25f)
    {
        if (Physics.Raycast(slot + Vector3.up * searchUp, Vector3.down, out RaycastHit hit, searchUp + 0.4f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        return slot;
    }

    // Extincteur : le vrai modèle remplace les formes (le jet et les scripts restent)
    private static void UpgradeExtinguisher(GameObject extinguisher)
    {
        if (extinguisher == null) return;
        Transform existing = extinguisher.transform.Find("Modèle");
        if (existing != null) { AlignExtinguisherModel(extinguisher, existing); return; }
        bool wasActive = extinguisher.activeSelf;
        extinguisher.SetActive(true);
        Bounds old = Kit.Bounds(extinguisher);

        GameObject model = Model("Fire_Extinguisher_Base", extinguisher.transform, new Vector3(old.center.x, old.min.y, old.center.z), extinguisher.transform.eulerAngles.y, old.size.y);
        if (model != null)
        {
            model.name = "Modèle";
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (Transform child in extinguisher.transform)
                if (child.name != "Modèle" && child.name != "Buse")
                {
                    var r = child.GetComponent<Renderer>();
                    if (r != null) r.enabled = false;   // les anciennes formes deviennent invisibles (leur collider reste)
                }
            report.Add("Extincteur : modèle du pack");
        }
        extinguisher.SetActive(wasActive);
    }

    // Le modèle visible doit être exactement là où se trouve le collider qu'on saisit
    private static void AlignExtinguisherModel(GameObject extinguisher, Transform model)
    {
        bool wasActive = extinguisher.activeSelf;
        extinguisher.SetActive(true);
        Collider body = null;
        foreach (Collider c in extinguisher.GetComponentsInChildren<Collider>())
            if (!c.isTrigger && !c.transform.IsChildOf(model)) { body = c; break; }
        if (body != null)
        {
            Physics.SyncTransforms();
            Bounds bb = body.bounds;
            Bounds mb = Kit.Bounds(model.gameObject);
            model.position += new Vector3(bb.center.x - mb.center.x, bb.min.y - mb.min.y, bb.center.z - mb.center.z);
            report.Add("Extincteur " + extinguisher.name + " : modèle recalé sur le collider (" + bb.center.ToString("F2") + ")");
        }
        extinguisher.SetActive(wasActive);
    }

    private static void Decor(Transform parent)
    {
        GameObject decor = Kit.Group(parent, "Décor (pack)", Vector3.zero);
        // Local technique : caisses à outils, bacs, lampe industrielle
        Model("Toolbox_Large", decor.transform, new Vector3(-9.8f, FloorTop, -7.4f), 0f, 0.35f);
        Model("Toolbox_Small", decor.transform, new Vector3(-9.2f, FloorTop, -7.5f), 15f, 0.25f);
        Model("Storage_PlasticCrate", decor.transform, new Vector3(-5.2f, FloorTop, -7.4f), 0f, 0.4f);
        Model("CardboardBox_Large", decor.transform, new Vector3(-5.3f, FloorTop, -6.6f), 8f, 0.5f);
        Model("IndustrialLight_Wall", decor.transform, new Vector3(-7.4f, FloorTop + 2.4f, -7.8f), 0f, 0.3f);
        // Réserve : cartons et bac de stockage au sol
        Model("CardboardBox_Medium", decor.transform, new Vector3(-0.6f, FloorTop, -7.4f), -10f, 0.4f);
        Model("CardboardBox_Square", decor.transform, new Vector3(-0.6f, FloorTop + 0.4f, -7.4f), 20f, 0.3f);
        Model("Storage_PlasticCrate", decor.transform, new Vector3(-3.6f, FloorTop, -3.6f), 90f, 0.4f);
        // Panneaux
        Model("Signage_No_Smoking", decor.transform, new Vector3(0.36f, FloorTop + 1.7f, -6.5f), 270f, 0.35f);
        report.Add("Décor du pack placé");
    }
}
