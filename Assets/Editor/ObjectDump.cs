using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Menu Tools > VR > Dump objets : état des PNJ et des objets saisissables (diagnostic)
public static class ObjectDump
{
    [MenuItem("Tools/VR/Dump objets")]
    public static void Run()
    {
        var sb = new StringBuilder();
        foreach (var npc in Object.FindObjectsByType<NPCAnimator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Dump(sb, npc.gameObject, 0, 3);
            var anim = npc.GetComponentInChildren<Animator>(true);
            sb.AppendLine("  animator " + anim.name + " rootMotion " + anim.applyRootMotion + " culling " + anim.cullingMode + " avatar " + (anim.avatar ? anim.avatar.name : "-") + " ctrl " + (anim.runtimeAnimatorController ? anim.runtimeAnimatorController.name : "-"));
            var ag = npc.GetComponent<UnityEngine.AI.NavMeshAgent>();
            sb.AppendLine("  agent baseOffset " + ag.baseOffset + " height " + ag.height + " radius " + ag.radius + " speed " + ag.speed);
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            sb.AppendLine("  hips local " + hips.localPosition + " world y " + hips.position.y + " root y " + npc.transform.position.y);
        }
        foreach (var g in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var rb = g.GetComponent<Rigidbody>();
            sb.AppendLine("GRAB " + g.name + " move " + g.movementType + " attach " + (g.attachTransform ? g.attachTransform.name + " " + g.attachTransform.localPosition + " " + g.attachTransform.localEulerAngles : "-")
                + " dynAttach " + g.useDynamicAttach + " matchPos " + g.matchAttachPosition + " matchRot " + g.matchAttachRotation + " snapColl " + g.snapToColliderVolume
                + " ease " + g.attachEaseInTime + " smoothPos " + g.smoothPosition + "/" + g.smoothPositionAmount + " smoothRot " + g.smoothRotation + " throw " + g.throwOnDetach
                + " trackRot " + g.trackRotation + " rb mass " + (rb ? rb.mass + " interp " + rb.interpolation + " kin " + rb.isKinematic : "-")
                + " scale " + g.transform.lossyScale + " comps " + string.Join(",", g.GetComponents<Component>().Select(c => c.GetType().Name)));
        }
        File.WriteAllText("object_dump.txt", sb.ToString());
        Debug.Log("object_dump.txt écrit");
    }

    private static void Dump(StringBuilder sb, GameObject go, int depth, int max)
    {
        sb.AppendLine(new string(' ', depth * 2) + go.name + (go.activeSelf ? "" : " (inactif)") + " pos " + go.transform.localPosition + " scale " + go.transform.localScale + " : "
            + string.Join(",", go.GetComponents<Component>().Select(c => c ? c.GetType().Name : "null")));
        if (depth >= max) return;
        foreach (Transform t in go.transform) Dump(sb, t.gameObject, depth + 1, max);
    }
}
