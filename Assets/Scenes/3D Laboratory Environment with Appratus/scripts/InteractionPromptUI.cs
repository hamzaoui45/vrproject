using UnityEngine;
using UnityEngine.UIElements;

// Affiche l'indication d'interaction (ex. « E : prendre Lunettes ») avec UI Toolkit.
// Il écoute l'événement PromptChanged du PlayerInteractor.
[RequireComponent(typeof(UIDocument))]
public class InteractionPromptUI : MonoBehaviour
{
    [SerializeField] private PlayerInteractor interactor;

    private Label prompt;

    private void OnEnable()
    {
        prompt = GetComponent<UIDocument>().rootVisualElement.Q<Label>("prompt");
        ShowPrompt(null);   // caché au départ

        if (interactor != null) interactor.PromptChanged += ShowPrompt;
    }

    private void OnDisable()
    {
        if (interactor != null) interactor.PromptChanged -= ShowPrompt;
    }

    public void Show(string text)
    {
        ShowPrompt(text);
    }

    private void ShowPrompt(string text)
    {
        bool visible = !string.IsNullOrEmpty(text);

        // Afficher / masquer un élément : style.display
        prompt.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (visible) prompt.text = text;
    }
}
