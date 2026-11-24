using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu Tools > VR > Add Mode Switch : ajoute l'objet "Mode (Desktop / VR)" dans la scène
// et le relie à l'ancien joueur, au XR Origin et au simulateur.
public static class ModeSwitchSetup
{
    [MenuItem("Tools/VR/Add Mode Switch")]
    public static void AddModeSwitch()
    {
        var scene = EditorSceneManager.GetActiveScene();
        GameObject player = null, origin = null, simulator = null;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Player") player = root;
            else if (root.name.StartsWith("XR Origin")) origin = root;
            else if (root.name == "XR Interaction Simulator") simulator = root;
        }

        if (player == null || origin == null)
        {
            Debug.LogError("Player ou XR Origin introuvable dans la scène.");
            return;
        }

        var switchObject = GameObject.Find("Mode (Desktop / VR)");
        if (switchObject == null) switchObject = new GameObject("Mode (Desktop / VR)");
        var mode = switchObject.GetComponent<ModeSwitcher>();
        if (mode == null) mode = switchObject.AddComponent<ModeSwitcher>();

        var so = new SerializedObject(mode);
        so.FindProperty("desktopMode").boolValue = true;
        so.FindProperty("desktopPlayer").objectReferenceValue = player;
        so.FindProperty("xrOrigin").objectReferenceValue = origin;
        so.FindProperty("xrSimulator").objectReferenceValue = simulator;
        so.ApplyModifiedProperties();

        // En mode édition on laisse les deux actifs/inactifs comme avant : c'est ModeSwitcher qui choisit au lancement
        player.SetActive(true);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = switchObject;
        Debug.Log("Mode Switch ajouté : cochez/décochez Desktop Mode dans l'Inspector.");
    }
}
