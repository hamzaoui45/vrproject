using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// En VR : affiche ce que fait l'objet visé (même texte qu'au clavier, avec les boutons de la manette).
// On regarde chaque image ce que vise la main droite (sinon la gauche) : le texte ne disparaît plus
// quand l'autre main quitte un objet.
public class VRHoverPrompts : MonoBehaviour
{
    [SerializeField] private InteractionPromptUI promptUI;

    private NearFarInteractor right, left;
    private string shown;

    private void Start()
    {
        foreach (NearFarInteractor nf in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
        {
            string path = nf.transform.parent != null ? nf.transform.parent.name : nf.name;
            if (path.Contains("Right")) right = nf; else left = nf;
        }
    }

    private void Update()
    {
        if (promptUI == null) return;
        string text = PromptOf(right) ?? PromptOf(left);
        if (text == shown) return;
        shown = text;
        promptUI.Show(text);
    }

    private static string PromptOf(NearFarInteractor hand)
    {
        if (hand == null || !hand.isActiveAndEnabled) return null;
        // Objet tenu : on montre ce qu'on peut faire avec ; sinon le premier objet survolé (le meilleur choix)
        IXRInteractable target = null;
        if (hand.hasSelection) target = hand.interactablesSelected[0];
        else if (hand.hasHover) target = hand.interactablesHovered[0];
        if (target == null) return null;
        var interactable = (target as Component)?.GetComponentInParent<IInteractable>();
        string text = interactable?.Prompt;
        if (string.IsNullOrEmpty(text)) return null;
        return text.Replace("Left click", "Trigger").Replace("E:", "Grip:").Replace("| E", "| Grip");
    }
}
