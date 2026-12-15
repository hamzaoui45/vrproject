using UnityEngine;

// Mains virtuelles : couleur de peau, puis gants bleus (nitrile) une fois l'étape « gants » faite.
// Le stagiaire voit ainsi sur ses propres mains qu'il porte bien ses EPI.
public class HandGloveColor : MonoBehaviour
{
    [SerializeField] private Renderer handRenderer;
    [SerializeField] private Color skin = new Color(0.86f, 0.68f, 0.58f);
    [SerializeField] private Color glove = new Color(0.25f, 0.45f, 0.95f);

    private Material material;
    private bool gloved;
    private float nextCheck;

    private void Start()
    {
        if (handRenderer == null) handRenderer = GetComponentInChildren<Renderer>();
        if (handRenderer != null) { material = handRenderer.material; material.SetColor("_BaseColor", skin); }
    }

    private void Update()
    {
        if (material == null || Time.time < nextCheck) return;
        nextCheck = Time.time + 0.5f;
        ScenarioManager sm = ScenarioManager.Instance;
        bool g = sm != null && sm.IsDone("gants");
        if (g == gloved) return;
        gloved = g;
        material.SetColor("_BaseColor", gloved ? glove : skin);
    }
}
