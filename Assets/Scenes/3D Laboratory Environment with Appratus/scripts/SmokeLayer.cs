using UnityEngine;

// Couche de fumée pendant un incendie : elle s'accumule sous le plafond puis descend.
// Elle reste au-dessus de la tête du joueur debout (2 m) : la pièce s'assombrit et un léger voile
// apparaît, il faut sortir vite. (L'accroupissement a été retiré après les tests en casque.)
public class SmokeLayer : MonoBehaviour
{
    [SerializeField] private Transform layerTop;           // plan sombre vu d'en dessous
    [SerializeField] private Transform layerBottom;        // plan vu d'au-dessus (rarement)
    [SerializeField] private Vector3 regionMin = new Vector3(-11f, -1f, -8f);
    [SerializeField] private Vector3 regionMax = new Vector3(10.5f, 5f, 17f);
    [SerializeField] private float ceiling = 4.1f;
    [SerializeField] private float lowest = 1.15f;         // la fumée descend jusqu'à 1,15 m (debout = dans la fumée)
    [SerializeField] private float descendTime = 60f;
    [SerializeField] private float clearTime = 25f;
    [SerializeField] private Color smokeColor = new Color(0.16f, 0.15f, 0.14f);
    [SerializeField] private float mistakeEvery = 10f;
    [SerializeField] private AudioClip coughClip;

    public static float Level { get; private set; }        // 0 = pas de fumée, 1 = couche au plus bas
    public static bool PlayerInSmoke { get; private set; }
    public static float Bottom { get; private set; } = 10f;
    private const float MinBottom = 2.0f;                  // jamais sous 2 m : le joueur debout reste sous la couche

    private bool savedFog;
    private Color savedColor;
    private FogMode savedMode;
    private float savedDensity;
    private bool fogTaken;
    private AudioSource cough;
    private float nextCough, nextMistake;
    private bool hinted;
    private int mistakes;

    private void Awake()
    {
        Level = 0f; PlayerInSmoke = false; Bottom = 10f;
        cough = SoundFactory.Source3D(gameObject, coughClip != null ? coughClip : SoundFactory.Noise("Toux", 0.35f, 0.45f, 0.55f), false, 3f);
        cough.spatialBlend = 0f;
        Show(false);
    }

    private void Update()
    {
        // Montée / descente de la couche
        if (FireHazard.AnyBurning && FireHazard.FireStartTime > 0f)
            Level = Mathf.MoveTowards(Level, 1f, Time.deltaTime / descendTime);
        else
            Level = Mathf.MoveTowards(Level, 0f, Time.deltaTime / clearTime);

        Bottom = Mathf.Lerp(ceiling, Mathf.Max(lowest, MinBottom), Level);
        bool visible = Level > 0.01f;
        Show(visible);
        if (visible)
        {
            if (layerTop != null) layerTop.position = new Vector3(layerTop.position.x, Bottom, layerTop.position.z);
            if (layerBottom != null) layerBottom.position = new Vector3(layerBottom.position.x, Bottom + 0.01f, layerBottom.position.z);
        }

        Camera cam = Camera.main;
        bool inside = cam != null && Inside(cam.transform.position);
        float depth = cam != null ? cam.transform.position.y - Bottom : -1f;
        PlayerInSmoke = visible && inside && depth > 0f;

        ApplyFog(visible && inside, depth);
        if (PlayerInSmoke) Breathe();
    }

    private bool Inside(Vector3 p) =>
        p.x > regionMin.x && p.x < regionMax.x && p.z > regionMin.z && p.z < regionMax.z && p.y < regionMax.y;

    private void ApplyFog(bool on, float depth)
    {
        if (on && !fogTaken)
        {
            fogTaken = true;
            savedFog = RenderSettings.fog; savedColor = RenderSettings.fogColor;
            savedMode = RenderSettings.fogMode; savedDensity = RenderSettings.fogDensity;
        }
        if (!on)
        {
            if (fogTaken)
            {
                fogTaken = false;
                RenderSettings.fog = savedFog; RenderSettings.fogColor = savedColor;
                RenderSettings.fogMode = savedMode; RenderSettings.fogDensity = savedDensity;
            }
            return;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = smokeColor;
        // Sous la fumée : léger voile. Dans la fumée : on voit à 1-2 m.
        float target = depth > 0f ? Mathf.Lerp(0.7f, 1.3f, Mathf.Clamp01(depth / 0.3f)) : 0.04f * Level;
        RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, target, Time.deltaTime * 3f);
    }

    private void Breathe()
    {
        if (Time.time >= nextCough)
        {
            cough.pitch = Random.Range(0.8f, 1.1f);
            cough.Play();
            nextCough = Time.time + Random.Range(2.5f, 4f);
        }
        if (!hinted)
        {
            hinted = true;
            nextMistake = Time.time + mistakeEvery;
            ScenarioManager.Instance?.onFeedback.Invoke("Smoke is building up! Leave the lab quickly");
        }
        else if (Time.time >= nextMistake && mistakes < 3)
        {
            mistakes++;
            nextMistake = Time.time + mistakeEvery;
            ScenarioManager.Instance?.ReportMistake("You stayed in the smoke too long: leave the lab!");
        }
    }

    private void Show(bool on)
    {
        if (layerTop != null && layerTop.gameObject.activeSelf != on) layerTop.gameObject.SetActive(on);
        if (layerBottom != null && layerBottom.gameObject.activeSelf != on) layerBottom.gameObject.SetActive(on);
    }

    private void OnDisable()
    {
        if (fogTaken) ApplyFog(false, 0f);
    }
}
