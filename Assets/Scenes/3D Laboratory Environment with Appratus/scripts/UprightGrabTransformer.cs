using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

// « Grab transformer » XRI : décide où va l'objet tenu.
// Pour l'extincteur : on le porte comme un vrai, par la poignée, le corps vertical sous la main ;
// il ne tourne qu'avec la direction du joueur (pas avec chaque inclinaison de la manette, qui le
// faisait basculer, tourner et venir devant la caméra). Le jet (buse) part là où pointe la main.
// Dans un support (socket), l'objet est placé normalement.
public class UprightGrabTransformer : XRBaseGrabTransformer
{
    public Transform aim;               // buse : orientée comme la main
    private Quaternion aimRest;
    private bool aimRestRead;
    private XRGrabInteractable grab;

    protected override void Start()
    {
        base.Start();
        grab = GetComponent<XRGrabInteractable>();
        if (aim != null) { aimRest = aim.localRotation; aimRestRead = true; }
        if (grab != null) grab.selectExited.AddListener(_ => { if (aim != null && aimRestRead) aim.localRotation = aimRest; });
    }

    public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase, ref Pose targetPose, ref Vector3 localScale)
    {
        var interactor = grabInteractable.firstInteractorSelecting;
        if (interactor == null) return;
        Transform target = interactor.GetAttachTransform(grabInteractable);
        Transform grip = grabInteractable.GetAttachTransform(interactor);
        if (target == null || grip == null) return;

        // Point de prise exprimé dans le repère de l'objet
        Quaternion gripLocalRot = Quaternion.Inverse(transform.rotation) * grip.rotation;
        Vector3 gripLocalPos = Vector3.Scale(transform.InverseTransformPoint(grip.position), transform.lossyScale);

        bool inHand = !(interactor is XRSocketInteractor);
        Quaternion rot;
        if (inHand)
        {
            Vector3 flat = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.ProjectOnPlane(target.up, Vector3.up);
            if (flat.sqrMagnitude < 0.0001f) flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            rot = Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Inverse(gripLocalRot);
        }
        else rot = target.rotation * Quaternion.Inverse(gripLocalRot);

        targetPose = new Pose(target.position - rot * gripLocalPos, rot);

        // Buse : orientée vers où pointe la main (repère du parent après le déplacement de l'objet)
        if (inHand && aim != null && aim.parent != null)
        {
            Quaternion parentAfter = rot * Quaternion.Inverse(transform.rotation) * aim.parent.rotation;
            aim.localRotation = Quaternion.Inverse(parentAfter) * Quaternion.LookRotation(target.forward, Vector3.up);
        }
    }
}
