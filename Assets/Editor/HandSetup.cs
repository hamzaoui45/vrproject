using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Chapitre 6 §1.1 : remplace les modèles de contrôleurs par des mains 3D animées par le grip
public static class HandSetup
{
    const string Folder = "Assets/Models/Mains";

    [MenuItem("Tools/VR/Installer mains 3D")]
    public static void Install()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Main.mat");
        if (mat == null)
        {
            mat = new Material(lit);
            mat.SetColor("_BaseColor", new Color(0.86f, 0.68f, 0.58f));
            mat.SetFloat("_Smoothness", 0.3f);
            AssetDatabase.CreateAsset(mat, Folder + "/Main.mat");
        }
        var actions = AssetDatabase.LoadAllAssetsAtPath("Assets/Samples/XR Interaction Toolkit/3.7.0/Starter Assets/XRI Default Input Actions.inputactions");
        string report = "";
        foreach (var side in new[] { "Left", "Right" })
        {
            string p = side == "Left" ? "L" : "R";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + side + "Hand.fbx");
            var controller = BuildAnimator(model, side, p);

            Transform ctrl = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == side + " Controller" && t.parent != null && t.parent.name == "Camera Offset") ctrl = t;
            if (ctrl == null) { report += "XX " + side + " Controller introuvable\n"; continue; }

            // Masquer uniquement le visuel du contrôleur (pas le contrôleur ni ses interacteurs)
            foreach (Transform c in ctrl)
            {
                if (c.name.StartsWith("HandVisual")) continue;
                if (c.GetComponentInChildren<XRBaseInteractor>(true) != null) continue;
                if (c.GetComponentInChildren<Renderer>(true) is Renderer r && !(r is LineRenderer))
                { Undo.RecordObject(c.gameObject, "mains"); c.gameObject.SetActive(false); report += side + " : visuel masqué " + c.name + "\n"; }
            }

            Transform old = ctrl.Find("HandVisual_" + p);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var hv = new GameObject("HandVisual_" + p);
            Undo.RegisterCreatedObjectUndo(hv, "mains");
            hv.transform.SetParent(ctrl, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, hv.transform);
            // Paume tournée vers l'intérieur, poignet au niveau de la poignée de la manette
            inst.transform.localPosition = new Vector3(side == "Left" ? -0.01f : 0.01f, -0.02f, -0.04f);
            inst.transform.localRotation = Quaternion.Euler(0f, 0f, side == "Left" ? 90f : -90f);
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.sharedMaterial = mat; smr.updateWhenOffscreen = true; smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            var anim = inst.GetComponent<Animator>(); if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;

            var cha = hv.AddComponent<ControllerHandAnimator>();
            var so = new SerializedObject(cha);
            so.FindProperty("handAnimator").objectReferenceValue = anim;
            foreach (var a in actions)
                if (a is InputActionReference r && r.name == "XRI " + side + " Interaction/Select Value") so.FindProperty("gripValue").objectReferenceValue = r;
            so.ApplyModifiedPropertiesWithoutUndo();
            var glove = hv.AddComponent<HandGloveColor>();
            var gso = new SerializedObject(glove);
            gso.FindProperty("handRenderer").objectReferenceValue = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            gso.ApplyModifiedPropertiesWithoutUndo();
            report += side + " : HandVisual_" + p + " créé, grip " + (so.FindProperty("gripValue").objectReferenceValue != null) + "\n";
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        System.IO.File.WriteAllText("hand_setup.txt", report);
        Debug.Log(report);
    }

    // Deux clips (main ouverte / fermée) + Blend Tree 1D sur le paramètre Grip
    static AnimatorController BuildAnimator(GameObject model, string side, string p)
    {
        var open = new AnimationClip { name = "MainOuverte_" + p };
        var closed = new AnimationClip { name = "MainFermee_" + p };
        var curl = new Dictionary<string, float> {
            { "Proximal", 65f }, { "Intermediate", 80f }, { "Distal", 55f } };
        foreach (var t in model.GetComponentsInChildren<Transform>())
        {
            string n = t.name;
            if (!(n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") || n.Contains("Little") || n.Contains("Thumb"))) continue;
            float angle = 0f;
            foreach (var kv in curl) if (n.EndsWith(kv.Key)) angle = kv.Value;
            if (n.Contains("Thumb")) angle = n.EndsWith("Metacarpal") ? 15f : angle * 0.5f;
            if (angle == 0f) continue;
            string path = AnimationUtility.CalculateTransformPath(t, model.transform);
            Quaternion q0 = t.localRotation, q1 = t.localRotation * Quaternion.Euler(angle, 0f, 0f);
            Set(open, path, q0);
            Set(closed, path, q1);
        }
        string folder = Folder;
        AssetDatabase.DeleteAsset(folder + "/" + open.name + ".anim");
        AssetDatabase.DeleteAsset(folder + "/" + closed.name + ".anim");
        AssetDatabase.CreateAsset(open, folder + "/" + open.name + ".anim");
        AssetDatabase.CreateAsset(closed, folder + "/" + closed.name + ".anim");
        string cpath = folder + "/Main_" + p + ".controller";
        AssetDatabase.DeleteAsset(cpath);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(cpath);
        ac.AddParameter("Grip", AnimatorControllerParameterType.Float);
        var state = ac.CreateBlendTreeInController("Main", out BlendTree tree, 0);
        tree.blendParameter = "Grip";
        tree.blendType = BlendTreeType.Simple1D;
        tree.AddChild(open, 0f);
        tree.AddChild(closed, 1f);
        return ac;
    }

    static void Set(AnimationClip clip, string path, Quaternion q)
    {
        clip.SetCurve(path, typeof(Transform), "localRotation.x", AnimationCurve.Constant(0, 1, q.x));
        clip.SetCurve(path, typeof(Transform), "localRotation.y", AnimationCurve.Constant(0, 1, q.y));
        clip.SetCurve(path, typeof(Transform), "localRotation.z", AnimationCurve.Constant(0, 1, q.z));
        clip.SetCurve(path, typeof(Transform), "localRotation.w", AnimationCurve.Constant(0, 1, q.w));
    }
}
