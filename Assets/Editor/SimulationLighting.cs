using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Éclairage précalculé (lightmaps) : plus joli (lumière qui rebondit, ombres douces) et beaucoup plus léger
// pour le casque (les plafonniers ne sont plus calculés en temps réel).
// À relancer après chaque « Build Full Simulation » (la reconstruction efface les lightmaps des objets recréés).
public static class SimulationLighting
{
    private const string Report = "lighting_bake.txt";

    [MenuItem("Tools/VR/Bake Lighting")]
    public static void Bake()
    {
        int uvFixed = GenerateLightmapUVs();
        int statics = 0, probesOnly = 0, baked = 0;
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!r.gameObject.scene.IsValid()) continue;
            bool isStatic = IsEnvironment(r.transform);
            StaticEditorFlags flags = isStatic ? StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic : 0;
            // Objets interactifs : éclairage précalculé oui, fusion des maillages non (pour pouvoir les entourer quand on les vise)
            if (isStatic && r.GetComponentInParent<XRBaseInteractable>() != null) flags &= ~(StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
            if (!isStatic) continue;
            statics++;
            // Sans 2e jeu d'UV le maillage ne peut pas recevoir de lightmap : il est éclairé par les sondes
            MeshFilter mf = r.GetComponent<MeshFilter>();
            bool hasUV2 = mf != null && mf.sharedMesh != null && mf.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1);
            r.receiveGI = hasUV2 ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
            if (!hasUV2) probesOnly++;
        }

        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!l.gameObject.scene.IsValid()) continue;
            bool bake = IsFixedLight(l);
            l.lightmapBakeType = bake ? LightmapBakeType.Baked : LightmapBakeType.Realtime;
            if (bake) baked++;
            EditorUtility.SetDirty(l);
        }

        BuildProbes();

        var settings = new LightingSettings
        {
            name = "Simulation",
            bakedGI = true,
            realtimeGI = false,
            mixedBakeMode = MixedLightingMode.IndirectOnly,
            lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
            lightmapResolution = 12f,
            lightmapPadding = 2,
            lightmapMaxSize = 1024,
            directSampleCount = 16,
            indirectSampleCount = 128,
            environmentSampleCount = 64,
            maxBounces = 2,
            lightmapCompression = LightmapCompression.NormalQuality,
            ao = true,
            aoMaxDistance = 0.6f,
            filteringMode = LightingSettings.FilterMode.Auto,
        };
        string scenePath = EditorSceneManager.GetActiveScene().path;
        string assetPath = Path.Combine(Path.GetDirectoryName(scenePath), "Lighting-Simulation.lighting").Replace("\\", "/");
        AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(settings, assetPath);
        Lightmapping.lightingSettings = settings;

        File.WriteAllText(Report, "UV de lightmap générées pour " + uvFixed + " modèles\n");
        File.AppendAllText(Report, "Précalcul lancé : " + statics + " objets statiques (" + probesOnly + " par sondes), " + baked + " lumières précalculées\n");
        float start = (float)EditorApplication.timeSinceStartup;
        Lightmapping.bakeCompleted -= OnDone;
        Lightmapping.bakeCompleted += OnDone;
        void OnDone()
        {
            Lightmapping.bakeCompleted -= OnDone;
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            File.AppendAllText(Report, "TERMINÉ en " + ((float)EditorApplication.timeSinceStartup - start).ToString("F0") + " s : "
                + LightmapSettings.lightmaps.Length + " lightmaps\n");
        }
        if (!Lightmapping.BakeAsync()) File.AppendAllText(Report, "ÉCHEC du lancement\n");
    }

    // Les modèles importés (labo, pack) n'ont pas de 2e jeu d'UV : on demande à Unity de le générer
    private static int GenerateLightmapUVs()
    {
        var paths = new System.Collections.Generic.HashSet<string>();
        foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null || mf.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1)) continue;
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || !IsEnvironment(mf.transform)) continue;
            string path = AssetDatabase.GetAssetPath(mf.sharedMesh);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/")) continue;
            paths.Add(path);
        }
        int n = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string path in paths)
            {
                if (AssetImporter.GetAtPath(path) is ModelImporter mi && !mi.generateSecondaryUV)
                {
                    mi.generateSecondaryUV = true;
                    mi.SaveAndReimport();
                    n++;
                }
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();
        return n;
    }

    // Ce qui ne bouge jamais : murs, sols, meubles, équipements fixes
    private static bool IsEnvironment(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
        {
            if (p.GetComponent<Rigidbody>() || p.GetComponent<XRGrabInteractable>() || p.GetComponent<SlidingDoor>() ||
                p.GetComponent<CeilingFan>() || p.GetComponent<Breaker>() || p.GetComponent<NPCRoam>() || p.GetComponent<PanickedColleague>() ||
                p.GetComponent<Animator>() || p.GetComponent<SmokeLayer>() || p.GetComponent<FireHazard>() || p.GetComponent<ObjectSocket>() ||
                p.GetComponent<EquipmentItem>() || p.GetComponent<Unity.XR.CoreUtils.XROrigin>() || p.GetComponent<CharacterController>() ||
                p.GetComponent<GasValve>() || p.GetComponent<LabWindow>() || p.GetComponent<ScenarioButton>() || p.GetComponent<PhoneKey>())
                return false;
            string n = p.name;
            if (n == "Battant" || n == "Liquide" || n == "Levier" || n == "Aiguille" || n == "Fumée épaisse" || n.StartsWith("Couloir enfumé")) return false;
        }
        return t.GetComponent<TMPro.TMP_Text>() == null;
    }

    // Plafonniers et lumières d'origine du labo (pas le feu, la lampe torche, les panneaux SORTIE...)
    private static bool IsFixedLight(Light l)
    {
        if (l.type == LightType.Spot || l.type == LightType.Directional) return false;   // le soleil reste en temps réel (dehors éclairé même en panne)
        for (Transform p = l.transform; p != null; p = p.parent)
        {
            if (p.GetComponent<BlackoutImmune>() || p.GetComponent<FireHazard>() || p.GetComponent<ElectricalFault>() ||
                p.GetComponent<ParticleSystem>() || p.GetComponent<Flashlight>() || p.GetComponent<BadgeCard>() || p.GetComponent<Unity.XR.CoreUtils.XROrigin>())
                return false;
            if (p.name.StartsWith("Présentoir")) return false;
        }
        return true;
    }

    // Sondes de lumière pour les objets qui bougent (personnages, objets saisis)
    private static void BuildProbes()
    {
        GameObject old = GameObject.Find("Sondes de lumière");
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject("Sondes de lumière");
        var group = go.AddComponent<LightProbeGroup>();
        var points = new System.Collections.Generic.List<Vector3>();
        for (float x = -10.5f; x <= 10f; x += 1.75f)
            for (float z = -7.5f; z <= 16.5f; z += 1.75f)
                foreach (float y in new[] { 0.4f, 1.4f, 2.6f })
                    points.Add(new Vector3(x, y, z));
        for (float x = -26f; x <= -12f; x += 3.5f)
            for (float z = -12f; z <= 14f; z += 3.5f)
                foreach (float y in new[] { 0.5f, 2f })
                    points.Add(new Vector3(x, y, z));
        group.probePositions = points.ToArray();
    }
}
