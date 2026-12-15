using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Gâchette = « appuyer » : sur un bouton (alarme, touches du téléphone, disjoncteurs, panneau d'accueil…)
// la gâchette fonctionne comme le grip, comme dans la plupart des jeux VR.
// Les objets saisissables restent au grip ; la gâchette sert alors à les utiliser (extincteur, lampe).
[RequireComponent(typeof(NearFarInteractor))]
public class TriggerPress : MonoBehaviour
{
    private NearFarInteractor hand;
    private InputAction trigger;
    private XRSimpleInteractable pressed;
    private int releaseFrame;

    private void Awake()
    {
        hand = GetComponent<NearFarInteractor>();
        bool left = transform.parent != null && transform.parent.name.Contains("Left");
        trigger = new InputAction("Gâchette", InputActionType.Button,
            left ? "<XRController>{LeftHand}/{TriggerButton}" : "<XRController>{RightHand}/{TriggerButton}");
    }

    private void OnEnable() => trigger.Enable();
    private void OnDisable() => trigger.Disable();

    private void Update()
    {
        var manager = hand.interactionManager;
        if (manager == null) return;

        // Fin du « clic » : on relâche la sélection une image plus tard
        if (pressed != null && Time.frameCount >= releaseFrame)
        {
            if (hand.IsSelecting(pressed)) manager.SelectExit(hand, (UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)pressed);
            pressed = null;
        }

        if (!trigger.WasPressedThisFrame() || hand.hasSelection || !hand.hasHover) return;
        var target = hand.interactablesHovered[0] as XRSimpleInteractable;
        if (target == null || !manager.IsSelectPossible(hand, target)) return;
        manager.SelectEnter(hand, (UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)target);
        pressed = target;
        releaseFrame = Time.frameCount + 1;
    }
}
