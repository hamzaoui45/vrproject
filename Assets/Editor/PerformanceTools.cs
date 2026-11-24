using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Menu Tools > VR > Optimize Performance : réglages pour un bon FPS (important en VR : 72-90 FPS).
public static class PerformanceTools
{
    [MenuItem("Tools/VR/Optimize Performance")]
    public static void Optimize()
    {
        int lights = 0;

        // 1. Les lampes du plafond ne projettent plus d'ombres temps réel
        //    (une lampe ponctuelle = 6 shadow maps ; 20 lampes = 120 shadow maps par image)
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (light.type == LightType.Directional || light.shadows == LightShadows.None) continue;
            Undo.RecordObject(light, "Optimize lights");
            light.shadows = LightShadows.None;
            lights++;
        }

        // 2. Le NPC tourne plus vite (il paraissait lent dans les virages)
        foreach (NavMeshAgent agent in Object.FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(agent, "Optimize agent");
            agent.angularSpeed = 360f;
            agent.acceleration = 12f;
        }

        // 3. Réglages du pipeline URP (ombres, textures inutilisées)
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
        {
            var so = new SerializedObject(urp);
            Set(so, "m_AdditionalLightShadowsSupported", 0);
            Set(so, "m_ShadowDistance", 20f);
            Set(so, "m_ShadowCascadeCount", 2);
            Set(so, "m_RequireOpaqueTexture", 0);
            Set(so, "m_MainLightShadowmapResolution", 1024);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(urp);

            // 4. Désactiver l'occlusion ambiante (SSAO), coûteuse
            string rendererPath = AssetDatabase.GetAssetPath(urp).Replace("_RPAsset", "_Renderer");
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(rendererPath))
            {
                if (asset is ScriptableRendererFeature feature && feature.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                {
                    feature.SetActive(false);
                    EditorUtility.SetDirty(feature);
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("Performance : " + lights + " lumières sans ombres, NPC plus réactif, URP allégé.");
    }

    private static void Set(SerializedObject so, string name, float value)
    {
        SerializedProperty property = so.FindProperty(name);
        if (property == null) return;
        if (property.propertyType == SerializedPropertyType.Float) property.floatValue = value;
        else if (property.propertyType == SerializedPropertyType.Boolean) property.boolValue = value != 0f;
        else property.intValue = (int)value;
    }
}
