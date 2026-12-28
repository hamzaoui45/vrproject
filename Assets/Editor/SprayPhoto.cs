using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;

// Menu Tools > VR > Self Test > Photo jet extincteur
// Fait jaillir chaque extincteur (poudre puis CO2) au milieu du labo et photographie le jet de côté.
[InitializeOnLoad]
public static class SprayPhoto
{
    private const string Key = "SprayPhotoMode";
    static SprayPhoto()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !EditorPrefs.GetBool(Key, false)) return;
            EditorPrefs.DeleteKey(Key);
            new GameObject("SprayPhoto").AddComponent<SprayPhotoRunner>();
        };
    }

    [MenuItem("Tools/VR/Self Test/Photo jet extincteur")]
    public static void Run() { EditorPrefs.SetBool(Key, true); EditorApplication.EnterPlaymode(); }
}

public class SprayPhotoRunner : MonoBehaviour
{
    private IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);
        var log = "";
        int i = 0;
        foreach (var ext in FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            ext.gameObject.SetActive(true);
            var rb = ext.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;
            var grab = ext.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null && grab.isSelected) grab.interactionManager.CancelInteractableSelection((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)grab);
            yield return null;
            // Tenu à hauteur de main au milieu du labo, buse vers +X
            ext.transform.SetPositionAndRotation(new Vector3(-4.5f, 0.75f, 5.2f), Quaternion.LookRotation(Vector3.right));
            yield return null;
            ext.StartSpray();
            yield return new WaitForSeconds(1.6f);
            var nozzle = ext.GetComponentInChildren<ParticleSystem>().transform;   // buse = émetteur du jet
            Vector3 dir = nozzle.forward; dir.y = 0; dir.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 mid = nozzle.position + dir * 1.4f;
            Shot("jet_" + ext.TypeName + "_cote.png", mid + side * 2.6f + Vector3.up * 0.3f, mid);
            Shot("jet_" + ext.TypeName + "_arriere.png", nozzle.position - dir * 0.9f + side * 0.35f + Vector3.up * 0.5f, mid);
            ext.StopSpray();
            yield return new WaitForSeconds(1.5f);
            Shot("jet_" + ext.TypeName + "_apres.png", mid + side * 2.6f + Vector3.up * 0.3f, mid);
            log += ext.name + " (" + ext.TypeName + ") ok\n";
            ext.transform.position += Vector3.forward * 30f;   // hors champ pour le suivant
            i++;
        }
        File.WriteAllText("spray_photo.txt", log);
        EditorApplication.ExitPlaymode();
    }

    private void Shot(string file, Vector3 from, Vector3 at)
    {
        var go = new GameObject("Photo");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 55f;
        go.transform.position = from;
        go.transform.LookAt(at);
        var rt = new RenderTexture(960, 600, 24);
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(960, 600, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 600), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Destroy(rt); Destroy(go);
    }
}
