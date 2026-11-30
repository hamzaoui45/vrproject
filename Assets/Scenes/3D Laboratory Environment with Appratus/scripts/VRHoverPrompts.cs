using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// En VR : quand le rayon d'une manette survole un objet, on affiche ce qu'il fait
// (le même texte qu'au clavier, avec les boutons de la manette).
public class VRHoverPrompts : MonoBehaviour
{
    [SerializeField] private InteractionPromptUI promptUI;

    private void Start()
    {
        foreach (XRBaseInteractable interactable in FindObjectsByType<XRBaseInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            XRBaseInteractable target = interactable;
            target.hoverEntered.AddListener(_ => Show(target));
            target.hoverExited.AddListener(_ => promptUI.Show(null));
        }
    }

    private void Show(XRBaseInteractable target)
    {
        IInteractable interactable = target.GetComponentInParent<IInteractable>();
        string text = interactable != null ? interactable.Prompt : null;
        if (string.IsNullOrEmpty(text)) return;

        text = text.Replace("Clic gauche", "Gâchette").Replace("E :", "Grip :").Replace("| E", "| Grip");
        promptUI.Show(text);
    }
}
