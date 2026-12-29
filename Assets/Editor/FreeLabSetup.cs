using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu Tools > VR > Installer experience libre
// Crée le scénario « Free experiment » et ajoute le bouton FREE EXPERIMENT (orange) sur le panneau d'accueil.
public static class FreeLabSetup
{
    private const string AssetPath = "Assets/Scenarios/7_ExperienceLibre.asset";

    [MenuItem("Tools/VR/Installer experience libre")]
    public static void Run()
    {
        var def = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(AssetPath);
        if (def == null)
        {
            def = ScriptableObject.CreateInstance<ScenarioDefinition>();
            AssetDatabase.CreateAsset(def, AssetPath);
        }
        def.title = "Free experiment";
        def.briefing = "Free experiment: take ANY chemicals from the storeroom and mix them in the fume hood. Some mixtures are dangerous: toxic gas, fire or even an explosion can happen. React like a professional!";
        def.hazard = ScenarioDefinition.Hazard.None;
        def.isWorkday = true;
        def.timeLimit = 900f;
        def.steps = new List<ScenarioManager.Step>
        {
            new ScenarioManager.Step { id = "lunettes", description = "Locker room: put on goggles before experimenting" },
            new ScenarioManager.Step { id = "verser", description = "Storeroom: take any chemicals, pour one into the beaker (fume hood)" },
            new ScenarioManager.Step { id = "melanger", description = "Fume hood: add a second chemical and watch the reaction" },
            new ScenarioManager.Step { id = "chauffer_libre", description = "Fume hood: try heating it with the HOT PLATE panel" },
        };
        EditorUtility.SetDirty(def);
        AssetDatabase.SaveAssets();

        var director = Object.FindAnyObjectByType<ScenarioDirector>();
        var so = new SerializedObject(director);
        so.FindProperty("freeLab").objectReferenceValue = def;
        var buttons = so.FindProperty("buttons").objectReferenceValue as GameObject;
        so.ApplyModifiedPropertiesWithoutUndo();

        string log = "Scénario : " + AssetPath + "\n";
        Transform existing = buttons.transform.Find("Bouton Free experiment");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        // Sous la grille des exercices (dernière ligne à y = 1.12)
        float lowest = 10f;
        foreach (Transform t in buttons.transform)
            if (t.GetComponent<ScenarioButton>() != null) lowest = Mathf.Min(lowest, t.localPosition.y);
        Material orange = Kit.Mat("Bouton_Orange", new Color(0.93f, 0.45f, 0.08f), 0.5f, 0f, new Color(0.15f, 0.06f, 0.01f));
        GameObject button = Kit.Box(buttons, "Bouton Free experiment", new Vector3(0f, lowest - 0.175f, 0.035f), new Vector3(1.36f, 0.12f, 0.04f), orange, true);
        Kit.Label(button.transform, "FREE EXPERIMENT", new Vector3(0f, 0f, 0.52f), new Vector2(0.92f, 0.7f), Color.white, 0.06f, true);
        var sb = button.AddComponent<ScenarioButton>();
        var bso = new SerializedObject(sb);
        bso.FindProperty("director").objectReferenceValue = director;
        bso.FindProperty("scenarioIndex").intValue = ScenarioButton.FreeLab;
        bso.FindProperty("label").stringValue = "Free experiment";
        bso.ApplyModifiedPropertiesWithoutUndo();
        Kit.ConnectSelect(button, sb.Interact);
        log += "Bouton : y " + (lowest - 0.175f) + "\n";

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();

        // Photo du panneau
        Transform board = buttons.transform.parent;
        var go = new GameObject("Photo");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 50f;
        go.transform.position = board.position + board.forward * 2.4f + Vector3.up * 1.45f;
        go.transform.LookAt(board.position + Vector3.up * 1.45f);
        var rt = new RenderTexture(900, 900, 24);
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(900, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); tex.Apply();
        File.WriteAllBytes("photo_panneau.png", tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        File.WriteAllText("freelab_setup.txt", log);
    }
}
