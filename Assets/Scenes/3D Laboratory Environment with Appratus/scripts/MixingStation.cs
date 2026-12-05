using System.Collections.Generic;
using UnityEngine;

// La hotte : on y verse deux produits dans le bécher.
// HCl + NaOH = neutralisation (le travail demandé).
// Eau de Javel + acide ou ammoniaque = gaz toxique -> urgence provoquée par le joueur.
public class MixingStation : MonoBehaviour, IInteractable
{
    [SerializeField] private Transform liquid;              // cylindre du liquide dans le bécher
    [SerializeField] private Renderer liquidRenderer;
    [SerializeField] private ParticleSystem steam;
    [SerializeField] private ToxicCloud toxicCloud;
    [SerializeField] private ScenarioDirector director;
    [SerializeField] private ScenarioDefinition toxicScenario;
    [SerializeField] private string stepId = "melange";
    [SerializeField] private float fullHeight = 0.08f;

    private readonly List<ChemicalBottle> poured = new List<ChemicalBottle>();
    private AudioSource pourSound;
    private bool finished;

    public string Prompt
    {
        get
        {
            if (finished) return "Expérience terminée";
            if (ChemicalBottle.Carried.Count > 0) return "E : verser " + ChemicalBottle.Carried[0].DisplayName;
            return "Hotte : apportez les produits de la réserve";
        }
    }

    private void Awake()
    {
        pourSound = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Versement", 1f, 0.15f, 0.8f), false, 6f);
        SetLevel(0, Color.clear);
    }

    // Clavier : on verse le premier produit du panier
    public void Interact()
    {
        if (finished) return;
        if (ChemicalBottle.Carried.Count == 0)
        {
            ScenarioManager.Instance?.onFeedback.Invoke("Allez chercher les produits à la réserve");
            return;
        }
        Pour(ChemicalBottle.Carried[0]);
    }

    // VR : le flacon tenu en main entre dans la zone au-dessus du bécher
    private void OnTriggerEnter(Collider other)
    {
        ChemicalBottle bottle = other.GetComponentInParent<ChemicalBottle>();
        if (bottle != null && !bottle.Poured && !finished) Pour(bottle);
    }

    // VR : flacon posé dans un support (socket) de la hotte
    public void PourBottle(ChemicalBottle bottle)
    {
        if (bottle != null && !bottle.Poured && !finished) Pour(bottle);
    }

    private void Pour(ChemicalBottle bottle)
    {
        bottle.MarkPoured();
        poured.Add(bottle);
        pourSound.Play();
        SetLevel(poured.Count, bottle.LiquidColor);
        ScenarioManager.Instance?.onFeedback.Invoke("Vous versez : " + bottle.DisplayName);

        if (poured.Count >= 2) Evaluate();
    }

    private bool Has(Chemical chemical)
    {
        foreach (ChemicalBottle b in poured)
            if (b.Chemical == chemical) return true;
        return false;
    }

    private void Evaluate()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        bool ventilated = VentilationSystem.Instance != null && VentilationSystem.Instance.Running;

        // 1. Mélange interdit : dégagement de gaz toxique (chlore / chloramine)
        if (Has(Chemical.Javel) && (Has(Chemical.HCl) || Has(Chemical.Ammoniaque)))
        {
            finished = true;
            SetLevel(2, new Color(0.75f, 0.9f, 0.2f));
            if (toxicCloud != null) toxicCloud.Release();
            sm?.ReportMistake("Mélange interdit ! Eau de Javel + acide/ammoniaque = gaz toxique");
            if (director != null && toxicScenario != null) director.TriggerEmergency(toxicScenario);
            return;
        }

        // 2. Le bon protocole : neutralisation acide + base
        if (Has(Chemical.HCl) && Has(Chemical.NaOH))
        {
            finished = true;
            SetLevel(2, new Color(0.85f, 0.92f, 1f));
            if (steam != null) steam.Play();
            if (!ventilated) sm?.ReportMistake("Manipulation sans ventilation ! Allumez-la au local technique");
            sm?.onFeedback.Invoke("Neutralisation réussie : HCl + NaOH donne NaCl + eau");
            sm?.Log("Neutralisation HCl + NaOH réalisée", true);
            sm?.CompleteWhenCurrent(stepId);
            return;
        }

        // 3. Autre mélange : erreur de protocole, on recommence
        sm?.ReportMistake("Mauvais mélange : relisez le protocole sur la hotte");
        Invoke(nameof(ResetMix), 2f);
    }

    private void ResetMix()
    {
        foreach (ChemicalBottle b in poured) b.ReturnToShelf();
        poured.Clear();
        SetLevel(0, Color.clear);
        ScenarioManager.Instance?.onFeedback.Invoke("Bécher nettoyé : les flacons sont retournés à la réserve");
    }

    private void SetLevel(int count, Color color)
    {
        if (liquid == null) return;
        liquid.gameObject.SetActive(count > 0);
        Vector3 s = liquid.localScale;
        s.y = fullHeight * 0.5f * Mathf.Clamp(count, 0, 2) * 0.5f + 0.0001f;
        liquid.localScale = s;
        if (liquidRenderer != null && count > 0)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            liquidRenderer.SetPropertyBlock(block);
        }
    }
}
