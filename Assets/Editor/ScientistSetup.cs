using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu Tools > VR > Remplacer techniciens par scientifiques
// Remplace le personnage cartoon des techniciens / du collègue par des avatars réalistes en blouse blanche
// (Microsoft Rocketbox, licence MIT). Les animations Mixamo existantes sont gardées : les deux rigs sont
// en Humanoid, Unity fait le retargeting.
public static class ScientistSetup
{
    private const string Root = "Assets/Characters/Scientifiques/";
    private static readonly string[] Models = { "Medical_Male_01", "Medical_Male_03" };
    private static readonly string[] Codes = { "m152", "m153" };
    private static readonly float[] Heights = { 1.80f, 1.75f };
    private static StringBuilder log;

    [MenuItem("Tools/VR/Remplacer techniciens par scientifiques")]
    public static void Run()
    {
        log = new StringBuilder();
        var avatars = new Avatar[2];
        var prefabs = new GameObject[2];
        for (int i = 0; i < Models.Length; i++)
        {
            ConfigureTextures(Models[i]);
            prefabs[i] = ImportModel(Models[i], Codes[i], Heights[i], out avatars[i]);
        }

        // Personnages à remplacer : Animator dont l'avatar vient de Walking.fbx (le personnage cartoon)
        var targets = new List<Animator>();
        foreach (Animator a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (a.avatar == null) continue;
            string p = AssetDatabase.GetAssetPath(a.avatar);
            if (p.EndsWith("Walking.fbx") || p.StartsWith(Root)) targets.Add(a);
        }
        L("Personnages trouvés : " + targets.Count);

        int k = 0;
        foreach (Animator a in targets.OrderBy(t => t.transform.GetSiblingIndex()))
        {
            bool colleague = a.GetComponentInParent<PanickedColleague>(true) != null;
            int m = colleague ? 1 : 0;   // technicien : blouse blanche ; collègue : blouse + chemise bleue et cravate
            Replace(a, prefabs[m], avatars[m], Heights[m], colleague);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        File.WriteAllText("scientists.txt", log.ToString());
        Debug.Log(log.ToString());
    }

    private static void ConfigureTextures(string n)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + n }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            bool changed = false;
            if (p.Contains("_normal") && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
            if (p.Contains("_opacity") && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
            if (changed) ti.SaveAndReimport();
        }
    }

    private static GameObject ImportModel(string n, string c, float height, out Avatar avatar)
    {
        string fbx = Root + n + "/" + n + ".fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        bool changed = false;
        if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; changed = true; }
        if (mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; changed = true; }
        if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
        if (changed) mi.SaveAndReimport();

        // Taille réelle : on ajuste l'échelle d'import pour obtenir la taille voulue
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        float h = Height(prefab);
        if (h > 0.01f && Mathf.Abs(h - height) > 0.05f)
        {
            mi.globalScale *= height / h;
            mi.SaveAndReimport();
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            L(n + " : taille " + h.ToString("F2") + " m -> échelle d'import " + mi.globalScale.ToString("F4") + " -> " + Height(prefab).ToString("F2") + " m");
        }
        else L(n + " : taille " + h.ToString("F2") + " m");

        avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
        L(n + " : avatar " + (avatar != null ? avatar.name + " humanoid " + avatar.isHuman + " valide " + avatar.isValid : "ABSENT"));

        // Noms d'origine des matériaux : on retire d'abord les anciens remplacements
        bool hadRemap = false;
        foreach (var kv in mi.GetExternalObjectMap())
            if (kv.Key.type == typeof(Material)) { mi.RemoveRemap(kv.Key); hadRemap = true; }
        if (hadRemap) { mi.SaveAndReimport(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx); }

        // Matériaux URP (corps, tête, transparence des cheveux / cils)
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        var body = Mat(lit, Root + n + "/" + n + "_corps.mat", c + "_body_color.png", c + "_body_normal.png", n, false);
        var head = Mat(lit, Root + n + "/" + n + "_tete.mat", c + "_head_color.png", c + "_head_normal.png", n, false);
        bool hasAlpha = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + n + "/" + c + "_opacity_color.png") != null;
        var alpha = hasAlpha ? Mat(lit, Root + n + "/" + n + "_cheveux.mat", c + "_opacity_color.png", null, n, true) : head;
        bool hasSteth = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + n + "/" + c + "_stetoskop_color.png") != null;
        var steth = hasSteth ? Mat(lit, Root + n + "/" + n + "_stethoscope.mat", c + "_stetoskop_color.png", c + "_stetoskop_normal.png", n, false) : body;
        var remap = new Dictionary<string, Material>();
        foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            foreach (var sm in r.sharedMaterials)
            {
                if (sm == null || remap.ContainsKey(sm.name)) continue;
                string ln = sm.name.ToLowerInvariant();
                remap[sm.name] = ln.Contains("stetoskop") ? steth : ln.Contains("opacity") || ln.Contains("hair") || ln.Contains("lash") ? alpha : ln.Contains("head") ? head : body;
                L("  matériau " + sm.name + " -> " + remap[sm.name].name);
            }
        // Remplacement des matériaux importés par les nôtres (dans les réglages d'import)
        foreach (var kv in remap)
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        mi.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
    }

    private static Material Mat(Shader lit, string path, string color, string normal, string n, bool cutout)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
        m.shader = lit;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + n + "/" + color));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.2f);
        if (normal != null)
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + n + "/" + normal));
            m.EnableKeyword("_NORMALMAP");
        }
        if (cutout)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.4f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static float Height(GameObject prefab)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.position = new Vector3(0, -500, 0);
        var rs = go.GetComponentsInChildren<Renderer>(true);
        float h = 0;
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            h = b.size.y;
        }
        Object.DestroyImmediate(go);
        return h;
    }

    private static void Replace(Animator anim, GameObject prefab, Avatar avatar, float height, bool colleague)
    {
        GameObject host = anim.gameObject;
        string path = PathOf(host.transform);
        if (PrefabUtility.IsPartOfPrefabInstance(host))
            PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(host), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        // Os de l'ancien personnage -> os du nouveau (pour garder les références des scripts)
        var oldBones = new Dictionary<HumanBodyBones, Transform>();
        for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
        {
            var t = anim.GetBoneTransform(b);
            if (t != null) oldBones[b] = t;
        }

        // Enfants de l'ancien modèle : ceux qui contiennent un SkinnedMeshRenderer ou les os
        var oldChildren = new List<Transform>();
        foreach (Transform ch in host.transform)
        {
            bool model = ch.GetComponentInChildren<SkinnedMeshRenderer>(true) != null
                         || oldBones.Values.Any(bt => bt == ch || bt.IsChildOf(ch));
            if (model) oldChildren.Add(ch);
        }

        // Nouveau modèle
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var moved = new List<Transform>();
        foreach (Transform ch in inst.transform) moved.Add(ch);
        foreach (Transform ch in moved)
        {
            Vector3 lp = ch.localPosition; Quaternion lr = ch.localRotation; Vector3 ls = ch.localScale;
            ch.SetParent(host.transform, false);
            ch.localPosition = lp; ch.localRotation = lr; ch.localScale = ls;
        }
        Object.DestroyImmediate(inst);

        anim.avatar = avatar;
        anim.Rebind();
        var newBones = new Dictionary<Transform, Transform>();
        foreach (var kv in oldBones)
        {
            var nt = anim.GetBoneTransform(kv.Key);
            if (nt != null) newBones[kv.Value] = nt;
        }

        // Références des scripts de la scène vers l'ancien modèle -> nouveaux os
        int fixedRefs = 0, lostRefs = 0;
        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            var so = new SerializedObject(mb);
            var it = so.GetIterator();
            bool dirty = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                Transform t = it.objectReferenceValue is Component c ? c.transform : it.objectReferenceValue is GameObject g ? g.transform : null;
                if (t == null || !oldChildren.Any(o => t == o || t.IsChildOf(o))) continue;
                Transform repl = newBones.TryGetValue(t, out var nb) ? nb : null;
                Object val = null;
                if (repl != null)
                {
                    if (it.objectReferenceValue is GameObject) val = repl.gameObject;
                    else if (it.objectReferenceValue is Transform) val = repl;
                    else val = repl.GetComponent(it.objectReferenceValue.GetType());
                }
                if (val == null && it.objectReferenceValue is SkinnedMeshRenderer)
                    val = host.GetComponentInChildren<SkinnedMeshRenderer>(true);
                it.objectReferenceValue = val;
                dirty = true;
                if (val != null) fixedRefs++; else { lostRefs++; L("  ! référence perdue : " + mb.GetType().Name + "." + it.propertyPath + " sur " + mb.name); }
            }
            if (dirty) so.ApplyModifiedPropertiesWithoutUndo();
        }

        foreach (Transform o in oldChildren) Object.DestroyImmediate(o.gameObject);

        // Taille finale dans la scène (l'ancien personnage pouvait être mis à l'échelle)
        var rs = host.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (var r in rs) { r.updateWhenOffscreen = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
        Bounds bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
        float h = bb.size.y;
        if (h > 0.01f && Mathf.Abs(h - height) > 0.06f)
        {
            float f = height / h;
            if (host.GetComponent<UnityEngine.AI.NavMeshAgent>() == null) { host.transform.localScale *= f; L("  échelle du support corrigée x" + f.ToString("F3") + " (" + h.ToString("F2") + " m dans la scène)"); }
            else L("  ! taille dans la scène " + h.ToString("F2") + " m (support avec NavMeshAgent, non modifié)");
        }
        L(path + " -> " + prefab.name + (colleague ? " (collègue)" : "") + " ; os " + newBones.Count + "/" + oldBones.Count
          + " ; enfants retirés " + oldChildren.Count + " ; références recâblées " + fixedRefs + ", perdues " + lostRefs);
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    private static void L(string s) => log.AppendLine(s);
}
