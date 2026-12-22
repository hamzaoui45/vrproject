using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Saisie conforme au cours (chapitre 6) : Movement Type = Velocity Tracking, l'objet tenu
// bute contre les murs et les paillasses au lieu de les traverser.
// Seul cas particulier : la saisie À DISTANCE. Tirer l'objet vers la main avec la physique le
// coinçait contre les étagères ; pendant ce court trajet il se déplace directement, puis
// repasse en Velocity Tracking dès qu'il est dans la main.
[RequireComponent(typeof(XRGrabInteractable))]
public class GrabPullAssist : MonoBehaviour
{
    [SerializeField] private float farGrabDistance = 0.25f;   // au-delà : saisie à distance
    [SerializeField] private float arrivedDistance = 0.06f;
    [SerializeField] private float maxPullTime = 0.3f;

    private XRGrabInteractable grab;
    private bool pulling;
    private float pullStart;

    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
    }

    private void OnEnable()
    {
        grab.selectEntered.AddListener(OnGrab);
        grab.selectExited.AddListener(OnRelease);
    }

    private void OnDisable()
    {
        grab.selectEntered.RemoveListener(OnGrab);
        grab.selectExited.RemoveListener(OnRelease);
    }

    private void OnGrab(SelectEnterEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return;   // le socket impose son propre mode
        float gap = Gap(args.interactorObject);
        pulling = gap > farGrabDistance;
        pullStart = Time.time;
        // Saisie à distance : l'objet arrive dans la main en une image (pas de trajet à travers le décor),
        // puis il est tenu en Velocity Tracking (il bute contre les murs)
        grab.attachEaseInTime = pulling ? 0f : 0.1f;
        grab.movementType = pulling ? XRBaseInteractable.MovementType.Instantaneous
                                    : XRBaseInteractable.MovementType.VelocityTracking;
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        pulling = false;
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
    }

    private void Update()
    {
        if (!pulling || !grab.isSelected) return;
        var hand = grab.firstInteractorSelecting;
        if (hand == null) return;
        if (Gap(hand) < arrivedDistance || Time.time - pullStart > maxPullTime)
        {
            pulling = false;
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;   // dans la main : physique
        }
    }

    private float Gap(IXRSelectInteractor hand)
    {
        Transform a = grab.GetAttachTransform(hand);
        Transform b = hand.GetAttachTransform(grab);
        return a != null && b != null ? Vector3.Distance(a.position, b.position) : 0f;
    }
}
