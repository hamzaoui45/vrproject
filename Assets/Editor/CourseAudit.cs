using System.IO;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Vérifie la scène par rapport aux réglages demandés dans le cours (chapitres 5 et 6)
public static class CourseAudit
{
    [MenuItem("Tools/VR/Audit cours (ch5-ch6)")]
    public static void Run()
    {
        var sb = new StringBuilder();
        void L(string s) => sb.AppendLine(s);
        var all = Resources.FindObjectsOfTypeAll<Component>();

        foreach (var o in Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            L("XROrigin " + o.name + " active " + o.gameObject.activeInHierarchy + " scale " + o.transform.lossyScale + " mode " + o.RequestedTrackingOriginMode + " camYOffset " + o.CameraYOffset + " cam " + (o.Camera ? o.Camera.name : "null") + " floorOffset " + (o.CameraFloorOffsetObject ? o.CameraFloorOffsetObject.name : "null"));
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            L("Camera " + Path(c.transform) + " activeGO " + c.gameObject.activeInHierarchy + " enabled " + c.enabled + " tag " + c.tag);
        foreach (var a in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            L("AudioListener " + Path(a.transform) + " activeGO " + a.gameObject.activeInHierarchy + " enabled " + a.enabled);
        L("InteractionManagers " + Object.FindObjectsByType<XRInteractionManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);

        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = mb.GetType().Name;
            if (n == "SnapTurnProvider" || n == "ContinuousTurnProvider" || n == "DynamicMoveProvider" || n == "ContinuousMoveProvider" || n == "TeleportationProvider" || n == "GravityProvider" || n == "ControllerInputActionManager" || n == "InputActionManager" || n == "TunnelingVignetteController" || n == "XRBodyTransformer")
            {
                var so = new SerializedObject(mb);
                var it = so.GetIterator(); it.NextVisible(true);
                var props = new StringBuilder();
                while (it.NextVisible(false))
                {
                    if (it.propertyType == SerializedPropertyType.Float) props.Append(it.name + "=" + it.floatValue + " ");
                    else if (it.propertyType == SerializedPropertyType.Boolean) props.Append(it.name + "=" + it.boolValue + " ");
                    else if (it.propertyType == SerializedPropertyType.Enum) props.Append(it.name + "=" + it.enumNames[it.enumValueIndex] + " ");
                    else if (it.propertyType == SerializedPropertyType.ObjectReference) props.Append(it.name + "=" + (it.objectReferenceValue ? it.objectReferenceValue.name : "null") + " ");
                }
                L(n + " on " + Path(mb.transform) + " enabled " + mb.enabled + " activeGO " + mb.gameObject.activeInHierarchy + " :: " + props);
            }
        }

        foreach (var x in Object.FindObjectsByType<XRBaseInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            L("Interactor " + x.GetType().Name + " " + Path(x.transform) + " layers " + LayerNames(x.interactionLayers) + " active " + x.isActiveAndEnabled);
        foreach (var g in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var rb = g.GetComponent<Rigidbody>();
            L("Grab " + g.name + " layers " + LayerNames(g.interactionLayers) + " move " + g.movementType + " attach " + (g.attachTransform ? g.attachTransform.name : "null") + " dyn " + g.useDynamicAttach + " throw " + g.throwOnDetach + " rb " + (rb ? ("mass " + rb.mass + " kin " + rb.isKinematic + " grav " + rb.useGravity + " interp " + rb.interpolation) : "none"));
        }
        foreach (var t in Object.FindObjectsByType<BaseTeleportationInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            L("Teleport " + t.GetType().Name + " " + t.name + " layers " + LayerNames(t.interactionLayers) + " trigger " + t.teleportTrigger + " match " + t.matchOrientation);
        File.WriteAllText("course_audit.txt", sb.ToString());
        Debug.Log("course_audit.txt écrit");
    }

    private static string LayerNames(InteractionLayerMask m)
    {
        var s = new StringBuilder();
        for (int i = 0; i < 32; i++) if ((m.value & (1 << i)) != 0) s.Append(InteractionLayerMask.LayerToName(i) + ",");
        return m.value == -1 ? "Everything" : s.ToString();
    }

    private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
