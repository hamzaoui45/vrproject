using System.IO;
using UnityEditor;
using UnityEngine;

// Photos de contrôle de la scène depuis des points de vue fixes (dossier Captures à la racine du projet)
public static class CaptureViews
{
    private static readonly (string name, Vector3 pos, Vector3 look)[] views =
    {
        ("01_accueil", new Vector3(9.3f, 1.6f, -3.2f), new Vector3(5.5f, 1.3f, -4.2f)),
        ("02_couloir", new Vector3(5.0f, 1.65f, -1.5f), new Vector3(-11f, 1.2f, -1.5f)),
        ("03_vestiaire", new Vector3(3.0f, 1.65f, -3.4f), new Vector3(3.0f, 0.9f, -8f)),
        ("04_reserve", new Vector3(-0.3f, 1.65f, -3.5f), new Vector3(-3.0f, 1.0f, -8f)),
        ("05_local_technique", new Vector3(-6.0f, 1.65f, -3.6f), new Vector3(-11f, 1.2f, -6.5f)),
        ("06_porte_labo", new Vector3(0.5f, 1.65f, -2.6f), new Vector3(0f, 1.3f, 0f)),
        ("07_entree_labo_hotte", new Vector3(1.5f, 1.65f, 1.2f), new Vector3(-6.4f, 1.2f, 2.8f)),
        ("08_labo_extracteurs", new Vector3(-9.5f, 1.8f, 15.5f), new Vector3(1f, 3.2f, 7f)),
        ("09_exterieur", new Vector3(-24f, 2.2f, -8f), new Vector3(-12f, 1.2f, -1.5f)),
        ("10_vue_dessus", new Vector3(-1f, 34f, -10f), new Vector3(-1f, 0f, 1f)),
        ("11_tableau_electrique", new Vector3(-9.2f, 1.6f, -5.0f), new Vector3(-10.9f, 1.3f, -5.5f)),
        ("13_badge_proche", new Vector3(6.6f, 1.5f, -5.0f), new Vector3(5.6f, 1.35f, -5.0f)),
        ("14_vestiaire_epi", new Vector3(3.0f, 1.6f, -3.6f), new Vector3(4.3f, 0.9f, -5.4f)),
        ("12_hotte_proche", new Vector3(-4.6f, 1.7f, 2.4f), new Vector3(-6.3f, 1.3f, 2.4f)),
        ("15_issue_secours_labo", new Vector3(-7.6f, 1.6f, 6.0f), new Vector3(-11f, 1.2f, 6.0f)),
        ("16_extincteurs", new Vector3(1.0f, 1.4f, 5.4f), new Vector3(1.0f, 0.6f, 3.6f)),
        ("17_douche_oculaire", new Vector3(-4.7f, 1.6f, 3.0f), new Vector3(-6.1f, 1.0f, 3.7f)),
        ("18_tableau_detail", new Vector3(-9.9f, 1.4f, -5.5f), new Vector3(-10.9f, 1.3f, -5.5f)),
    };

    [MenuItem("Tools/VR/Capture Views")]
    public static void Capture()
    {
        Directory.CreateDirectory("Captures");
        var go = new GameObject("CaptureCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);

        // Les extincteurs sont cachés hors incendie : on les montre pour la photo
        var hidden = new System.Collections.Generic.List<GameObject>();
        foreach (var fe in Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!fe.gameObject.activeSelf) { fe.gameObject.SetActive(true); hidden.Add(fe.gameObject); }

        foreach (var v in views)
        {
            go.transform.position = v.pos;
            go.transform.rotation = Quaternion.LookRotation(v.look - v.pos);
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes("Captures/" + v.name + ".png", tex.EncodeToPNG());
        }
        foreach (var h in hidden) h.SetActive(false);
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
        Debug.Log("Captures faites");
    }
}
