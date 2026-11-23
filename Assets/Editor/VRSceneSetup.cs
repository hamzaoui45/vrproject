using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Menu Tools > VR > Setup VR Scene : crée "Laboratory Scene VR" à partir de la scène du labo
// et la configure comme au chapitre 5 (XR Origin, simulateur, interactions), plus le feu,
// l'extincteur, le kit absorbant et le score.
public static class VRSceneSetup
{
    private const string Root = "Assets/Scenes/3D Laboratory Environment with Appratus/";
    private const string SourceScene = Root + "Scenes/Laboratory Scene.unity";
    private const string VrScene = Root + "Scenes/Laboratory Scene VR.unity";

    // Les matériaux des samples XRI utilisent le shader Standard (rose en URP) : on passe en URP Lit
    [MenuItem("Tools/VR/Fix Sample Materials (URP)")]
    public static void FixSampleMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Samples" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || material.shader == null || material.shader.name != "Standard") continue;

            Color color = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
            Texture texture = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
            material.shader = lit;
            material.SetColor("_BaseColor", color);
            if (texture != null) material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            count++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Matériaux convertis en URP Lit : " + count);
    }

    [MenuItem("Tools/VR/Setup VR Scene")]
    public static void Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        FixSampleMaterials();

        GameObject rigPrefab = FindPrefab("XR Origin (XR Rig)");
        GameObject simulatorPrefab = FindPrefab("XR Interaction Simulator");
        if (rigPrefab == null || simulatorPrefab == null)
        {
            Debug.LogError("Importez d'abord les samples Starter Assets et XR Interaction Simulator de XR Interaction Toolkit.");
            return;
        }

        // 1. Nouvelle scène VR (copie de la scène du labo)
        if (!File.Exists(VrScene)) AssetDatabase.CopyAsset(SourceScene, VrScene);
        var scene = EditorSceneManager.OpenScene(VrScene);
        Physics.SyncTransforms();

        // 2. Désactiver l'ancien joueur FPS (caméra, Audio Listener, scripts clavier/souris)
        Vector3 start = new Vector3(0f, 0f, 3f);
        float startYaw = 0f;
        GameObject oldPlayer = GameObject.Find("Player");
        if (oldPlayer != null)
        {
            start = oldPlayer.transform.position;
            startYaw = oldPlayer.transform.eulerAngles.y;
            oldPlayer.tag = "Untagged";
            oldPlayer.SetActive(false);
        }
        start = FloorPoint(start);

        // 3. XR Origin (XR Rig) des Starter Assets, posé au sol au point de départ
        var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
        rig.transform.SetPositionAndRotation(start, Quaternion.Euler(0f, startYaw, 0f));
        rig.tag = "Player";

        XROrigin origin = rig.GetComponent<XROrigin>();
        origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

        // Petit collider sur la tête : la flaque toxique détecte le joueur
        if (origin.Camera.GetComponent<SphereCollider>() == null)
        {
            var head = origin.Camera.gameObject.AddComponent<SphereCollider>();
            head.isTrigger = true;
            head.radius = 0.2f;
        }

        // 4. Simulateur XR et Interaction Manager
        PrefabUtility.InstantiatePrefab(simulatorPrefab, scene);
        if (Object.FindAnyObjectByType<XRInteractionManager>() == null)
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();

        // 5. Les interactions existantes passent par les manettes (Select = grip)
        foreach (var item in Object.FindObjectsByType<EquipmentItem>()) ConnectSelect(item.gameObject, item.Interact);
        foreach (var alarm in Object.FindObjectsByType<AlarmButton>()) ConnectSelect(alarm.gameObject, alarm.Interact);
        foreach (var npc in Object.FindObjectsByType<NPCRoam>()) ConnectSelect(npc.gameObject, npc.Interact);

        // 6. Nouvelles parties du scénario
        BreakableFlask flask = Object.FindAnyObjectByType<BreakableFlask>();
        Vector3 accident = flask != null ? flask.transform.position : start + Vector3.forward * 2f;
        FireHazard fire = CreateFire(FloorPoint(accident + new Vector3(0.9f, 0f, 0f)));
        if (flask != null)
        {
            UnityEventTools.AddVoidPersistentListener(flask.onBroken, fire.Ignite);
            EditorUtility.SetDirty(flask);
        }

        Vector3 right = rig.transform.right;
        Vector3 forward = rig.transform.forward;
        CreateExtinguisher(FloorPoint(start + right * 0.7f + forward * 0.6f));
        CreateAbsorbentKit(FloorPoint(start - right * 0.7f + forward * 0.6f));

        // 7. Étapes du scénario, score et chronomètre
        ScenarioManager manager = Object.FindAnyObjectByType<ScenarioManager>();
        if (manager != null)
        {
            SetSteps(manager);
            ScenarioScore score = manager.GetComponent<ScenarioScore>();
            if (score == null) score = manager.gameObject.AddComponent<ScenarioScore>();

            TaskListUI ui = Object.FindAnyObjectByType<TaskListUI>();
            if (ui != null)
            {
                var so = new SerializedObject(ui);
                so.FindProperty("score").objectReferenceValue = score;
                so.ApplyModifiedProperties();
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddSceneToBuild(VrScene);
        Debug.Log("Scène VR prête : " + VrScene);
    }

    // ---------- Interactions ----------

    private static void ConnectSelect(GameObject target, UnityAction action)
    {
        var interactable = target.GetComponent<XRSimpleInteractable>();
        if (interactable == null) interactable = target.AddComponent<XRSimpleInteractable>();
        if (interactable.selectEntered.GetPersistentEventCount() == 0)
            UnityEventTools.AddVoidPersistentListener(interactable.selectEntered, action);
        EditorUtility.SetDirty(interactable);
    }

    // ---------- Feu ----------

    private static FireHazard CreateFire(Vector3 position)
    {
        var fireObject = new GameObject("Fire Hazard");
        fireObject.transform.position = position;

        var zone = fireObject.AddComponent<SphereCollider>();
        zone.isTrigger = true;
        zone.radius = 0.6f;
        zone.center = new Vector3(0f, 0.4f, 0f);

        // Flammes (Particle System dirigé vers le haut)
        var flamesObject = new GameObject("Flames");
        flamesObject.transform.SetParent(fireObject.transform, false);
        flamesObject.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var flames = flamesObject.AddComponent<ParticleSystem>();
        var main = flames.main;
        main.playOnAwake = false;
        main.startLifetime = 0.9f;
        main.startSpeed = 1.3f;
        main.startSize = 0.45f;
        main.maxParticles = 300;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.35f, 0.05f));
        var emission = flames.emission;
        emission.rateOverTime = 80f;
        var shape = flames.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.3f;
        var colorOverLifetime = flames.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.9f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0f), 0.6f), new GradientColorKey(new Color(0.2f, 0.2f, 0.2f), 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;
        var sizeOverLifetime = flames.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
        flamesObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMaterial();

        // Lumière orange du feu
        var lightObject = new GameObject("Fire Light");
        lightObject.transform.SetParent(fireObject.transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.5f, 0.1f);
        light.intensity = 3f;
        light.range = 5f;

        var fire = fireObject.AddComponent<FireHazard>();
        var so = new SerializedObject(fire);
        so.FindProperty("flames").objectReferenceValue = flames;
        so.FindProperty("fireLight").objectReferenceValue = light;
        so.ApplyModifiedProperties();
        return fire;
    }

    // ---------- Extincteur ----------

    private static void CreateExtinguisher(Vector3 position)
    {
        Material red = SaveMaterial("Extincteur_Rouge", new Color(0.75f, 0.05f, 0.05f), 0.6f);
        Material black = SaveMaterial("Extincteur_Noir", new Color(0.05f, 0.05f, 0.05f), 0.3f);
        Material metal = SaveMaterial("Extincteur_Metal", new Color(0.7f, 0.7f, 0.72f), 0.8f);

        var root = new GameObject("Extincteur");
        root.transform.position = position;

        Part(root, "Corps", PrimitiveType.Cylinder, new Vector3(0f, 0.25f, 0f), new Vector3(0.16f, 0.22f, 0.16f), Vector3.zero, red, true);
        Part(root, "Dome", PrimitiveType.Sphere, new Vector3(0f, 0.47f, 0f), new Vector3(0.16f, 0.08f, 0.16f), Vector3.zero, red, false);
        Part(root, "Valve", PrimitiveType.Cylinder, new Vector3(0f, 0.53f, 0f), new Vector3(0.05f, 0.04f, 0.05f), Vector3.zero, metal, false);
        Part(root, "Poignee", PrimitiveType.Cube, new Vector3(0f, 0.58f, -0.03f), new Vector3(0.03f, 0.02f, 0.14f), Vector3.zero, black, false);
        Part(root, "Tuyau", PrimitiveType.Cylinder, new Vector3(0f, 0.55f, 0.1f), new Vector3(0.025f, 0.08f, 0.025f), new Vector3(90f, 0f, 0f), black, false);
        Part(root, "Etiquette", PrimitiveType.Cube, new Vector3(0f, 0.27f, 0.081f), new Vector3(0.1f, 0.14f, 0.002f), Vector3.zero, metal, false);

        var nozzle = new GameObject("Buse");
        nozzle.transform.SetParent(root.transform, false);
        nozzle.transform.localPosition = new Vector3(0f, 0.55f, 0.2f);

        // Jet blanc (Particle System vers l'avant de la buse)
        var spray = nozzle.AddComponent<ParticleSystem>();
        var main = spray.main;
        main.playOnAwake = false;
        main.startLifetime = 0.6f;
        main.startSpeed = 6f;
        main.startSize = 0.15f;
        main.startColor = new Color(0.95f, 0.95f, 1f, 0.8f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = spray.emission;
        emission.rateOverTime = 120f;
        var shape = spray.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.02f;
        var sizeOverLifetime = spray.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.3f, 1f, 3f));
        nozzle.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMaterial();
        spray.Stop();

        var body = root.AddComponent<Rigidbody>();
        body.mass = 4f;

        var extinguisher = root.AddComponent<FireExtinguisher>();
        var so = new SerializedObject(extinguisher);
        so.FindProperty("nozzle").objectReferenceValue = nozzle.transform;
        so.FindProperty("spray").objectReferenceValue = spray;
        so.ApplyModifiedProperties();

        // Saisie + gâchette (Activate) pour le jet
        var grab = root.AddComponent<XRGrabInteractable>();
        UnityEventTools.AddVoidPersistentListener(grab.activated, extinguisher.StartSpray);
        UnityEventTools.AddVoidPersistentListener(grab.deactivated, extinguisher.StopSpray);
        UnityEventTools.AddVoidPersistentListener(grab.selectExited, extinguisher.StopSpray);
    }

    // ---------- Kit absorbant ----------

    private static void CreateAbsorbentKit(Vector3 position)
    {
        GameObject box = FindPrefab("Box");
        GameObject kit;
        if (box != null)
        {
            kit = (GameObject)PrefabUtility.InstantiatePrefab(box);
            PrefabUtility.UnpackPrefabInstance(kit, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        else
        {
            kit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        }
        kit.name = "Kit absorbant";
        kit.transform.position = position;

        // Taille d'une boîte qu'on tient en main (~30 cm)
        Bounds bounds = WorldBounds(kit);
        float largest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (largest > 0.001f) kit.transform.localScale *= 0.3f / largest;
        bounds = WorldBounds(kit);
        kit.transform.position += Vector3.up * (position.y - bounds.min.y + 0.01f);

        foreach (var meshCollider in kit.GetComponentsInChildren<MeshCollider>()) meshCollider.convex = true;
        if (kit.GetComponentInChildren<Collider>() == null) kit.AddComponent<BoxCollider>();

        var body = kit.AddComponent<Rigidbody>();
        body.mass = 1f;
        kit.AddComponent<AbsorbentKit>();
        kit.AddComponent<XRGrabInteractable>();
    }

    // ---------- Scénario ----------

    private static void SetSteps(ScenarioManager manager)
    {
        string[,] steps =
        {
            { "lunettes", "Mettre les lunettes de protection" },
            { "gants", "Enfiler les gants" },
            { "blouse", "Mettre la blouse" },
            { "alarme", "Déclencher l'alarme" },
            { "eteindre", "Éteindre le départ de feu" },
            { "secourir", "Secourir le technicien" },
            { "evacuer", "Évacuer le technicien vers la sortie" },
            { "absorber", "Absorber le produit avec le kit" },
        };

        var so = new SerializedObject(manager);
        SerializedProperty list = so.FindProperty("steps");
        list.arraySize = steps.GetLength(0);
        for (int i = 0; i < steps.GetLength(0); i++)
        {
            SerializedProperty element = list.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("id").stringValue = steps[i, 0];
            element.FindPropertyRelative("description").stringValue = steps[i, 1];
        }
        so.ApplyModifiedProperties();
    }

    // ---------- Outils ----------

    private static GameObject FindPrefab(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == name)
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return null;
    }

    private static Vector3 FloorPoint(Vector3 point)
    {
        if (Physics.Raycast(point + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        if (NavMesh.SamplePosition(point, out NavMeshHit navHit, 3f, NavMesh.AllAreas))
            return navHit.position;
        return new Vector3(point.x, 0f, point.z);
    }

    private static GameObject Part(GameObject parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Vector3 euler, Material material, bool keepCollider)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent.transform, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.transform.localEulerAngles = euler;
        part.GetComponent<Renderer>().sharedMaterial = material;
        if (!keepCollider) Object.DestroyImmediate(part.GetComponent<Collider>());
        return part;
    }

    private static Material SaveMaterial(string name, Color color, float smoothness)
    {
        string path = Root + "Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material ParticleMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
        if (material != null) return material;
        return AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.3f);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    private static void AddSceneToBuild(string path)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path)) return;
        scenes.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
