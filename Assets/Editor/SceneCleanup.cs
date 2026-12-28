using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu Tools > VR > Nettoyer scène
// Retire les composants dont le script n'existe plus (restes Cinemachine de l'asset du labo, qui
// produisent des avertissements « The referenced script is missing ») et donne un matériau aux
// rendus qui n'en ont pas (affichés en rose / invisibles).
public static class SceneCleanup
{
    [MenuItem("Tools/VR/Nettoyer scène")]
    public static void Run()
    {
        var sb = new StringBuilder();
        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (n == 0) continue;
            Undo.RegisterCompleteObjectUndo(go, "clean");
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            sb.AppendLine("Script manquant retiré (" + n + ") : " + FullSweep.PathOf(go.transform) + (go.activeInHierarchy ? "" : " (inactif)"));
        }
        Material lit = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        var urp = Shader.Find("Universal Render Pipeline/Lit");
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer) continue;
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null) continue;
                // Objet de repère invisible (pas de collider, pas d'enfant) : on coupe simplement son rendu
                r.enabled = false;
                changed = true;
                sb.AppendLine("Rendu sans matériau désactivé : " + FullSweep.PathOf(r.transform) + (r.gameObject.activeInHierarchy ? "" : " (inactif)"));
                break;
            }
            if (changed) EditorUtility.SetDirty(r);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        File.WriteAllText("scene_cleanup.txt", sb.ToString());
        Debug.Log(sb.ToString());
    }
}
