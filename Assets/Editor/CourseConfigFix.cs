using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

// Applique dans la scène les réglages demandés par le cours (chapitres 5 et 6)
public static class CourseConfigFix
{
    const int Flacon = 1, Extincteur = 2, Lampe = 3;   // couches d'interaction XRI (Interaction Layers)

    [MenuItem("Tools/VR/Appliquer config cours")]
    public static void Apply()
    {
        var log = new StringBuilder();
        void L(string s) { log.AppendLine(s); }

        // 1. Une seule caméra / un seul Audio Listener : le joueur clavier est désactivé dans la scène VR
        foreach (var ms in Object.FindObjectsByType<ModeSwitcher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(ms);
            bool desktop = so.FindProperty("desktopMode").boolValue;
            var player = so.FindProperty("desktopPlayer").objectReferenceValue as GameObject;
            if (!desktop && player != null && player.activeSelf) { Undo.RecordObject(player, "cfg"); player.SetActive(false); L("Joueur clavier désactivé (une seule caméra VR active)"); }
        }

        // 2. Rotation par pas 45° (continue désactivée), vitesse de marche confortable
        foreach (var t in Object.FindObjectsByType<ContinuousTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { Undo.RecordObject(t, "cfg"); t.enabled = false; L("Continuous Turn Provider désactivé"); }
        foreach (var s in Object.FindObjectsByType<SnapTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { Undo.RecordObject(s, "cfg"); s.enabled = true; s.turnAmount = 45f; s.debounceTime = 0.3f; s.enableTurnAround = false; s.enableTurnLeftRight = true; L("Snap Turn 45°, debounce 0.3 s, demi-tour désactivé"); }
        foreach (var m in Object.FindObjectsByType<ContinuousMoveProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { Undo.RecordObject(m, "cfg"); m.moveSpeed = 1.5f; m.enableStrafe = true; m.enableFly = false; L("Move Speed 1.5 m/s (était 3.5)"); }

        foreach (var j in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump.JumpProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (j.gameObject.activeSelf) { Undo.RecordObject(j.gameObject, "cfg"); j.gameObject.SetActive(false); L("Saut (bouton A) désactivé : A/X = passer une tâche"); }

        // 3. Couches d'interaction : chaque socket n'accepte que son type d'objet
        var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/XRI/Settings/Resources/InteractionLayerSettings.asset");
        if (settings != null)
        {
            var so = new SerializedObject(settings);
            var names = so.FindProperty("m_LayerNames");
            names.GetArrayElementAtIndex(Flacon).stringValue = "Flacon";
            names.GetArrayElementAtIndex(Extincteur).stringValue = "Extincteur";
            names.GetArrayElementAtIndex(Lampe).stringValue = "Lampe";
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            L("Interaction Layers créées : Flacon, Extincteur, Lampe");
        }
        foreach (var g in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            int layer = g.GetComponent<ChemicalBottle>() ? Flacon : g.GetComponent<FireExtinguisher>() ? Extincteur : g.GetComponent<Flashlight>() ? Lampe : 0;
            Undo.RecordObject(g, "cfg");
            g.interactionLayers = 1 << layer;
            g.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            if (g.GetComponent<GrabPullAssist>() == null) Undo.AddComponent<GrabPullAssist>(g.gameObject);
            L("Grab " + g.name + " -> couche " + InteractionLayerMask.LayerToName(layer) + ", Velocity Tracking");
        }
        foreach (var s in Object.FindObjectsByType<XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = s.name.ToLowerInvariant();
            int layer = n.Contains("flacon") ? Flacon : n.Contains("extincteur") ? Extincteur : n.Contains("lampe") ? Lampe : -1;
            if (layer < 0) continue;
            Undo.RecordObject(s, "cfg");
            s.interactionLayers = 1 << layer;
            L("Socket " + s.name + " n'accepte que " + InteractionLayerMask.LayerToName(layer));
        }
        foreach (var nf in Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(nf, "cfg");
            nf.interactionLayers = (1 << 0) | (1 << Flacon) | (1 << Extincteur) | (1 << Lampe);
            nf.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractorFarAttachMode.Near;
            L("Near-Far " + nf.transform.parent.name + " : Default + Flacon + Extincteur + Lampe, Far Attach Mode = Near");
        }

        // 4. Confort : vignette pendant les déplacements (réduit le mal des transports)
        var origin = Object.FindAnyObjectByType<XROrigin>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.7.0/Starter Assets/TunnelingVignette/TunnelingVignette.prefab");
        if (origin != null && origin.Camera != null && prefab != null && origin.Camera.GetComponentInChildren<TunnelingVignetteController>(true) == null)
        {
            var v = (GameObject)PrefabUtility.InstantiatePrefab(prefab, origin.Camera.transform);
            v.transform.localPosition = Vector3.zero;
            v.transform.localRotation = Quaternion.identity;
            Undo.RegisterCreatedObjectUndo(v, "cfg");
            var ctrl = v.GetComponent<TunnelingVignetteController>();
            var list = new List<LocomotionVignetteProvider>();
            foreach (var p in origin.GetComponentsInChildren<LocomotionProvider>(true))
                if (p is ContinuousMoveProvider || p is SnapTurnProvider || p is TeleportationProvider)
                    list.Add(new LocomotionVignetteProvider { locomotionProvider = p, enabled = true });
            ctrl.locomotionVignetteProviders = list;
            EditorUtility.SetDirty(ctrl);
            L("Tunneling Vignette ajoutée sur la caméra (" + list.Count + " déplacements)");
        }

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        File.WriteAllText("course_fix.txt", log.ToString());
        Debug.Log(log.ToString());
    }
}
