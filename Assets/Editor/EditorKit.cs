using System.IO;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Petits outils partagés par les scripts de construction (murs, boîtes, textes, matériaux, particules...)
public static class Kit
{
    public const string Root = "Assets/Scenes/3D Laboratory Environment with Appratus/";
    public const string MaterialFolder = Root + "Materials/Simulation";

    // ---------- Objets ----------

    public static GameObject Group(Transform parent, string name, Vector3 position, float yaw = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return go;
    }

    public static GameObject Box(GameObject parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool collider)
    {
        return Prim(parent, name, PrimitiveType.Cube, localPos, scale, mat, collider);
    }

    public static GameObject Prim(GameObject parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, bool collider)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent.transform, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(part.GetComponent<Collider>());
        return part;
    }

    public static BoxCollider AddBoxCollider(GameObject go, Vector3 center, Vector3 size, bool trigger = false)
    {
        var box = go.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        box.isTrigger = trigger;
        return box;
    }

    public static GameObject Prefab(string name, Transform parent, Vector3 position, float yaw, Vector3 scale)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) != name) continue;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            return go;
        }
        Debug.LogWarning("Prefab introuvable : " + name);
        return null;
    }

    // Met un objet à l'échelle et le place pour qu'il couvre exactement le rectangle XZ demandé
    public static void FitXZ(GameObject go, float minX, float maxX, float minZ, float maxZ, float topY)
    {
        Bounds b = Bounds(go);
        Vector3 s = go.transform.localScale;
        s.x *= (maxX - minX) / Mathf.Max(0.001f, b.size.x);
        s.z *= (maxZ - minZ) / Mathf.Max(0.001f, b.size.z);
        go.transform.localScale = s;
        b = Bounds(go);
        go.transform.position += new Vector3(minX - b.min.x, topY - b.max.y, minZ - b.min.z);
    }

    public static Bounds Bounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    // ---------- Texte 3D ----------

    public static TMP_Text Label(Transform parent, string text, Vector3 localPos, Vector2 size, Color color, float maxFont, bool parentScaled = false)
    {
        var go = new GameObject("Texte");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // lisible depuis l'avant (+Z) du parent
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.01f;
        tmp.fontSizeMax = maxFont * 10f;   // TextMeshPro 3D : taille 10 = environ 1 m ; l'auto-size ajuste au cadre
        tmp.fontStyle = FontStyles.Bold;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        IgnoreForNavMesh(go);   // le texte n'est pas un sol

        if (parentScaled)
        {
            Vector3 s = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            tmp.rectTransform.sizeDelta = new Vector2(s.x * size.x, s.y * size.y);
        }
        else tmp.rectTransform.sizeDelta = size;
        return tmp;
    }

    // Plaque avec texte (panneau de porte, consigne...) ; l'avant de la plaque est son +Z
    public static GameObject Sign(Transform parent, string name, Vector3 position, Vector3 facing, Vector2 size, string text, Material plate, Color textColor, float maxFont)
    {
        var sign = new GameObject(name);
        sign.transform.SetParent(parent, false);
        sign.transform.position = position;
        sign.transform.rotation = Quaternion.LookRotation(facing);
        Box(sign, "Plaque", Vector3.zero, new Vector3(size.x, size.y, 0.02f), plate, false);
        Label(sign.transform, text, new Vector3(0f, 0f, 0.012f), size * 0.9f, textColor, maxFont);
        return sign;
    }

    // ---------- Lumières, sons, particules ----------

    public static Light PointLight(GameObject parent, Vector3 localPos, Color color, float intensity, float range)
    {
        var go = new GameObject("Lumière");
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    public static ParticleSystem Particles(GameObject parent, string name, Vector3 pos, Vector3 euler,
        float lifetime, float speed, float size, float rate, Color color, float angle, float radius, float gravity, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = color;
        main.gravityModifier = gravity;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = radius;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMaterial();
        return ps;
    }

    public static ParticleSystem Sparks(GameObject parent, string name, Vector3 pos, bool loop)
    {
        ParticleSystem ps = Particles(parent, name, pos, new Vector3(-90f, 0f, 0f), 0.35f, 2.5f, 0.03f, loop ? 70f : 0f,
            new Color(1f, 0.9f, 0.5f), 60f, 0.02f, 1.5f, 200);
        var main = ps.main;
        main.loop = loop;
        main.duration = loop ? 1f : 0.3f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
        if (!loop)
        {
            var emission = ps.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
        }
        return ps;
    }

    public static void CloudLook(ParticleSystem ps, float minSize, float maxSize, float grow)
    {
        var main = ps.main;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, grow));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.7f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    public static Material ParticleMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
        if (material != null) return material;
        return AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
    }

    // ---------- Matériaux ----------

    public static Material Mat(string name, Color color, float smoothness = 0.4f, float metallic = 0f, Color emission = default)
    {
        EnsureFolder(MaterialFolder);
        string path = MaterialFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else mat.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static Material Transparent(string name, Color color)
    {
        Material mat = Mat(name, color, 0.95f);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------- Interactions ----------

    // Le Grip / la sélection VR appelle la même méthode que la touche E
    public static void ConnectSelect(GameObject target, UnityAction action)
    {
        var interactable = target.GetComponent<XRSimpleInteractable>();
        if (interactable == null) interactable = target.AddComponent<XRSimpleInteractable>();
        if (interactable.selectEntered.GetPersistentEventCount() == 0)
            UnityEventTools.AddVoidPersistentListener(interactable.selectEntered, action);
        EditorUtility.SetDirty(interactable);
    }

    public static XRGrabInteractable Grab(GameObject target, UnityAction onGrab, float mass)
    {
        var body = target.GetComponent<Rigidbody>();
        if (body == null) body = target.AddComponent<Rigidbody>();
        body.mass = mass;
        var grab = target.AddComponent<XRGrabInteractable>();
        if (onGrab != null) UnityEventTools.AddVoidPersistentListener(grab.selectEntered, onGrab);
        return grab;
    }

    public static void IgnoreForNavMesh(GameObject go)
    {
        var modifier = go.GetComponent<NavMeshModifier>();
        if (modifier == null) modifier = go.AddComponent<NavMeshModifier>();
        modifier.ignoreFromBuild = true;
    }

    // ---------- Divers ----------

    public static Vector3 FloorPoint(Vector3 point)
    {
        if (Physics.Raycast(point + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        if (NavMesh.SamplePosition(point, out NavMeshHit navHit, 3f, NavMesh.AllAreas))
            return navHit.position;
        return new Vector3(point.x, 0f, point.z);
    }

    public static Vector3 SurfacePoint(Vector3 point)
    {
        if (Physics.Raycast(point + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        return point;
    }

    public static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized;
    }

    public static void Set(Object target, string property, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(property).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetString(Object target, string property, string value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(property).stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static T First<T>() where T : Object
    {
        T[] all = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        return all.Length > 0 ? all[0] : null;
    }

    public static T[] All<T>() where T : Object
    {
        return Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    public static GameObject Find(string name)
    {
        foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (go.name == name && go.scene.IsValid()) return go;
        return null;
    }

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace("\\", "/");
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
