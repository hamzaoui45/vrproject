using UnityEngine;

// Le badge du joueur. Clavier : E pour le prendre (il va dans la poche).
// VR : on le saisit avec le Grip et on le passe devant le lecteur.
public class BadgeCard : MonoBehaviour, IInteractable
{
    public static bool PlayerHasBadge { get; private set; }

    [SerializeField] private GameObject highlight;   // cadre lumineux qui aide à trouver le badge

    public string Prompt => "E : prendre votre badge";

    private void Awake()
    {
        PlayerHasBadge = false;
    }

    // Clavier / souris
    public void Interact()
    {
        Take();
        gameObject.SetActive(false);   // le badge est rangé dans la poche
    }

    // VR : branchée sur selectEntered du XR Grab Interactable
    public void Take()
    {
        if (highlight != null) highlight.SetActive(false);
        if (PlayerHasBadge) return;
        PlayerHasBadge = true;
        ScenarioManager.Instance?.onFeedback.Invoke("Badge récupéré : passez-le devant le lecteur");
    }
}
