using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Menu Tools > VR > Alarme sur le mur des urgences
// Remplace le gros modèle d'alarme (au fond du labo, près d'une étagère) par un vrai déclencheur
// manuel d'alarme incendie (boîtier rouge « PUSH HERE »), fixé au mur des commandes d'urgence,
// entre le bouton d'extraction et le téléphone d'urgence. Le script AlarmButton, son gyrophare,
// sa sirène et sa liaison VR (sélection) sont gardés.
public static class AlarmWallSetup
{
    [MenuItem("Tools/VR/Alarme sur le mur des urgences")]
    public static void Run()
    {
        var sb = new StringBuilder();
        var alarm = Object.FindAnyObjectByType<AlarmButton>();
        var extraction = Object.FindAnyObjectByType<ExtractionButton>();
        var phone = Object.FindAnyObjectByType<EmergencyPhone>();
        GameObject go = alarm.gameObject;
        Undo.RegisterFullObjectHierarchyUndo(go, "alarme");

        // Ancien visuel et anciens colliders : désactivés
        foreach (Transform child in go.transform)
            if (child.name != "Déclencheur manuel") child.gameObject.SetActive(false);
        foreach (var c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);   // anciens colliders (et celui d'un passage précédent)
        var old = go.transform.Find("Déclencheur manuel");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // Position : même mur, même hauteur, entre l'extraction et le téléphone
        Vector3 a = extraction.transform.position, b = phone.transform.position;
        go.transform.SetPositionAndRotation(new Vector3(a.x, 1.40f, (a.z + b.z) * 0.5f), extraction.transform.rotation);
        go.transform.localScale = Vector3.one;

        Material red = Kit.Mat("Alarme_Rouge", new Color(0.78f, 0.05f, 0.05f), 0.55f);
        Material white = Kit.Mat("Alarme_Blanc", new Color(0.95f, 0.95f, 0.95f), 0.3f);
        Material dark = Kit.Mat("Alarme_Noir", new Color(0.08f, 0.08f, 0.09f), 0.3f);

        var root = new GameObject("Déclencheur manuel");
        root.transform.SetParent(go.transform, false);
        // Boîtier rouge (déclencheur manuel d'alarme incendie, norme EN 54-11)
        Kit.Box(root, "Boîtier", new Vector3(0f, 0f, 0.025f), new Vector3(0.14f, 0.14f, 0.05f), red, false);
        Kit.Box(root, "Cadre", new Vector3(0f, 0f, 0.051f), new Vector3(0.105f, 0.105f, 0.004f), dark, false);
        Kit.Box(root, "Vitre", new Vector3(0f, 0f, 0.054f), new Vector3(0.095f, 0.095f, 0.004f), white, false);
        Kit.Label(root.transform, "PUSH\nHERE", new Vector3(0f, -0.012f, 0.0575f), new Vector2(0.085f, 0.05f), Color.black, 0.016f);
        Kit.Label(root.transform, "FIRE", new Vector3(0f, 0.032f, 0.0575f), new Vector2(0.085f, 0.025f), new Color(0.78f, 0.05f, 0.05f), 0.018f);
        // Plaque au-dessus
        Kit.Box(root, "Plaque", new Vector3(0f, 0.125f, 0.005f), new Vector3(0.24f, 0.07f, 0.008f), white, false);
        Kit.Label(root.transform, "FIRE ALARM", new Vector3(0f, 0.125f, 0.0105f), new Vector2(0.22f, 0.06f), new Color(0.78f, 0.05f, 0.05f), 0.04f);

        root.transform.localScale = Vector3.one * 1.5f;   // un peu plus grand qu'en vrai : plus facile à viser en VR

        // Zone de sélection (rayon / main)
        var col = Kit.AddBoxCollider(go, new Vector3(0f, 0.06f, 0.05f), new Vector3(0.3f, 0.42f, 0.12f));
        var simple = go.GetComponent<XRSimpleInteractable>();
        if (simple != null)
        {
            simple.colliders.Clear();
            simple.colliders.Add(col);
            EditorUtility.SetDirty(simple);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        sb.AppendLine("Alarme : " + go.transform.position.ToString("F2") + " rot " + go.transform.eulerAngles.ToString("F0") + " | sélection VR " + (simple != null ? simple.colliders.Count + " collider" : "ABSENTE"));
        sb.AppendLine("Extraction " + a.ToString("F2") + " | téléphone " + b.ToString("F2"));

        // Photo du mur depuis la pièce
        Vector3 facing = go.transform.forward;   // vers la pièce
        Vector3 from = go.transform.position + facing * 1.6f + Vector3.up * 0.15f;
        var camGo = new GameObject("Photo");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        camGo.transform.position = from;
        camGo.transform.LookAt(go.transform.position);
        var rt = new RenderTexture(960, 640, 24);
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(960, 640, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 640), 0, 0); tex.Apply();
        File.WriteAllBytes("photo_alarme.png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo);
        File.WriteAllText("alarm_setup.txt", sb.ToString());
    }
}
