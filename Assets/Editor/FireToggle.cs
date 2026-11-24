using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Active / désactive le départ de feu (objet Fire Hazard + extincteur + étape "eteindre")
public static class FireToggle
{
    [MenuItem("Tools/VR/Disable Fire")]
    public static void DisableFire() => SetFire(false);

    [MenuItem("Tools/VR/Enable Fire")]
    public static void EnableFire() => SetFire(true);

    private static void SetFire(bool enabled)
    {
        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (!go.scene.IsValid()) continue;
            if (go.name == "Fire Hazard" || go.name == "Extincteur")
            {
                Undo.RecordObject(go, "Toggle Fire");
                go.SetActive(enabled);
            }
        }

        ScenarioManager manager = Object.FindAnyObjectByType<ScenarioManager>();
        if (manager != null)
        {
            var so = new SerializedObject(manager);
            SerializedProperty list = so.FindProperty("steps");
            int index = -1;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == "eteindre") index = i;

            if (!enabled && index >= 0) list.DeleteArrayElementAtIndex(index);
            if (enabled && index < 0)
            {
                int at = 4; // après "alarme"
                if (at > list.arraySize) at = list.arraySize;
                list.InsertArrayElementAtIndex(at);
                SerializedProperty e = list.GetArrayElementAtIndex(at);
                e.FindPropertyRelative("id").stringValue = "eteindre";
                e.FindPropertyRelative("description").stringValue = "Éteindre le départ de feu";
            }
            so.ApplyModifiedProperties();
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log(enabled ? "Feu réactivé" : "Feu désactivé");
    }
}
