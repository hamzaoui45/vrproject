using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

// Menu Tools > VR > Self Test > Photo HUD
// Démarre la journée, valide 2 tâches, en passe 1, affiche une alerte, photographie le panneau des
// tâches de face, puis affiche l'écran de fin et le photographie aussi.
[InitializeOnLoad]
public static class HudPhoto
{
    private const string Key = "HudPhotoMode";
    static HudPhoto()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !EditorPrefs.GetBool(Key, false)) return;
            EditorPrefs.DeleteKey(Key);
            new GameObject("HudPhoto").AddComponent<HudPhotoRunner>();
        };
    }

    [MenuItem("Tools/VR/Self Test/Photo HUD")]
    public static void Run() { EditorPrefs.SetBool(Key, true); EditorApplication.EnterPlaymode(); }
}

public class HudPhotoRunner : MonoBehaviour
{
    private IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);
        var director = FindAnyObjectByType<ScenarioDirector>();
        var sm = ScenarioManager.Instance;
        director.StartWorkday();
        yield return new WaitForSeconds(0.5f);
        sm.TryCompleteStep(sm.Steps[0].id);
        yield return new WaitForSeconds(0.3f);
        sm.TryCompleteStep(sm.Steps[1].id);
        yield return new WaitForSeconds(0.3f);
        sm.SkipCurrentStep();
        yield return new WaitForSeconds(0.3f);
        sm.onFeedback.Invoke("Wrong extinguisher! On an electrical fire, use CO2");
        var ui = FindAnyObjectByType<TaskListUI>();
        var promptUi = FindAnyObjectByType<InteractionPromptUI>();
        if (promptUi != null) promptUi.Show("Grip: take your lab coat");
        yield return new WaitForSeconds(1.2f);
        Shot(ui.transform, "hud_panel.png", -0.46f, 0.1f, 0.8f);
        Shot(ui.transform, "hud_full.png", 0f, 0f, 1.25f);

        // Écran de fin
        typeof(TaskListUI).GetMethod("ShowResult", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
        yield return new WaitForSeconds(0.6f);
        Shot(ui.transform, "hud_result.png", 0f, 0.05f, 1.1f);
        File.WriteAllText("hud_photo.txt", "ok " + Time.time);
        EditorApplication.ExitPlaymode();
    }

    // Caméra face au panneau world-space du HUD (UIDocument), décalée en x / y (mètres)
    private void Shot(Transform hud, string file, float dx, float dy, float dist)
    {
        var go = new GameObject("Photo");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 50f; cam.nearClipPlane = 0.05f;
        Vector3 c = hud.position + hud.right * dx + hud.up * dy;
        go.transform.position = c - hud.forward * dist;
        go.transform.rotation = Quaternion.LookRotation(hud.forward, hud.up);
        var rt = new RenderTexture(1280, 800, 24);
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Destroy(rt); Destroy(go);
    }
}
