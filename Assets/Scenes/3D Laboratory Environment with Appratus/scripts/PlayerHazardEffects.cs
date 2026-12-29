using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;

// Effets des dangers sur le joueur (ajouté au lancement par InteractionSetup).
//  - Gaz (fuite de gaz, nuage toxique de la hotte) : voile vert-jaune qui pulse sur les bords de la vue
//    (nausée, vertiges), toux ; plus on reste, plus la vision se rétrécit et s'assombrit.
//  - Trop près du feu : voile rouge-orange de chaleur, crépitement, brûlure.
//  - Exposition trop longue : malaise (fondu au noir), erreur comptée, réveil dehors près du point
//    de rassemblement.
// Aucun mouvement de caméra (en VR cela donnerait un vrai mal des transports) : seulement des effets
// visuels et sonores devant les yeux.
public class PlayerHazardEffects : MonoBehaviour
{
    [SerializeField] private float gasToPassOut = 14f;    // secondes en plein gaz avant le malaise
    [SerializeField] private float fireToPassOut = 5f;    // secondes dans les flammes
    [SerializeField] private float fireRadius = 1.3f;     // distance où la chaleur brûle

    public static float Toxic { get; private set; }       // 0..1
    public static float Heat { get; private set; }        // 0..1

    private Camera cam;
    private Transform overlayRoot;
    private Material tintMat, fadeMat;
    private AudioSource cough, burn;
    private float nextCough;
    private bool warnedGas, warnedFar, warnedFire, penalisedGas, penalisedFire, passingOut;
    private float fade;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Toxic = 0f; Heat = 0f; }

    private void Start()
    {
        cough = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Toux joueur", 0.35f, 0.6f, 0.55f), false, 3f);
        cough.spatialBlend = 0f;
        burn = SoundFactory.Source3D(gameObject, SoundFactory.Crackle("Brulure", 2f, 0.5f), true, 3f);
        burn.spatialBlend = 0f;
    }

    private void BuildOverlay()
    {
        overlayRoot = new GameObject("Effets danger (vue)").transform;
        overlayRoot.SetParent(cam.transform, false);
        overlayRoot.localPosition = new Vector3(0f, 0f, Mathf.Max(cam.nearClipPlane * 1.5f, 0.12f));
        tintMat = Quad(overlayRoot, "Voile", Vignette(), 1.6f, 4000);
        fadeMat = Quad(overlayRoot, "Fondu", Texture2D.whiteTexture, 1.6f, 4001);
        tintMat.color = Color.clear;
        fadeMat.color = Color.clear;
    }

    private static Material Quad(Transform parent, string name, Texture tex, float size, int queue)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.localScale = new Vector3(size, size, 1f);
        var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex, renderQueue = queue };
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return m;
    }

    // Texture radiale : transparente au centre, opaque sur les bords
    private static Texture2D Vignette()
    {
        const int n = 128;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, r));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    private void Update()
    {
        if (cam == null || !cam.isActiveAndEnabled)
        {
            cam = Camera.main;
            if (cam == null) return;
            if (overlayRoot != null) Destroy(overlayRoot.gameObject);
            BuildOverlay();
        }
        if (passingOut) return;

        Vector3 head = cam.transform.position;
        float dt = Time.deltaTime;

        // --- Gaz : intensité selon la distance au nuage et sa quantité ---
        float gas = 0f;
        foreach (var c in FindObjectsByType<ToxicCloud>(FindObjectsSortMode.None))
            if (c.GasInAir) gas = Mathf.Max(gas, Strength(head, c.transform.position, 2.5f + 5f * c.Level) * c.Level);
        foreach (var g in FindObjectsByType<GasLeak>(FindObjectsSortMode.None))
            if (g.GasInAir) gas = Mathf.Max(gas, Strength(head, g.transform.position, 1.5f + 5f * g.Level) * g.Level);

        // --- Feu : chaleur selon la distance aux foyers ---
        float fire = 0f;
        if (FireHazard.AnyBurning)
            foreach (var f in FindObjectsByType<FireHazard>(FindObjectsSortMode.None))
                if (f.IsBurning) fire = Mathf.Max(fire, Strength(head, f.transform.position, fireRadius));

        Toxic = gas > 0.05f ? Mathf.Min(1f, Toxic + gas * dt / gasToPassOut) : Mathf.Max(0f, Toxic - dt * 0.06f);
        Heat = fire > 0.05f ? Mathf.Min(1f, Heat + fire * dt / fireToPassOut) : Mathf.Max(0f, Heat - dt * 0.25f);

        Messages(gas, fire);
        Sounds(gas, fire);
        Visuals();

        if (Toxic >= 1f || Heat >= 1f) StartCoroutine(PassOut(Heat >= 1f));
    }

    // 1 au centre du danger, 0 à la limite du rayon (distance horizontale, la tête est en hauteur)
    private static float Strength(Vector3 head, Vector3 source, float radius)
    {
        Vector3 d = head - source; d.y = 0f;
        return Mathf.Clamp01(1f - d.magnitude / Mathf.Max(0.1f, radius));
    }

    private void Messages(float gas, float fire)
    {
        var sm = ScenarioManager.Instance;
        if (sm == null) return;
        if (gas > 0.1f && !warnedGas) { warnedGas = true; sm.onFeedback.Invoke("You breathe the gas: nausea and dizziness! Leave the area, cover your nose"); }
        if (Toxic > 0.5f && !penalisedGas) { penalisedGas = true; sm.ReportMistake("Too long in the toxic gas: you are poisoned, get to fresh air NOW"); }
        if (Toxic > 0.75f && !warnedFar) { warnedFar = true; sm.onFeedback.Invoke("Your vision is closing in... you are about to pass out!"); }
        if (fire > 0.1f && !warnedFire) { warnedFire = true; sm.onFeedback.Invoke("Too close to the fire: you are getting burned! Step back, use the extinguisher from 2 m"); }
        if (Heat > 0.3f && !penalisedFire) { penalisedFire = true; sm.ReportMistake("Burned by the fire: never stand in the flames"); }
        if (Toxic <= 0f) { warnedGas = false; warnedFar = false; }
        if (Heat <= 0f) warnedFire = false;
    }

    private void Sounds(float gas, float fire)
    {
        if (Toxic > 0.15f && Time.time >= nextCough)
        {
            cough.pitch = Random.Range(0.85f, 1.1f);
            cough.Play();
            nextCough = Time.time + Mathf.Lerp(3.5f, 1.2f, Toxic);
        }
        bool burning = fire > 0.05f;
        if (burning && !burn.isPlaying) burn.Play();
        if (!burning && burn.isPlaying) burn.Stop();
        burn.volume = Mathf.Lerp(0.3f, 1f, Heat);
    }

    private void Visuals()
    {
        if (tintMat == null) return;
        // Nausée : le voile vert pulse ; chaleur : voile rouge-orange qui vacille
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 2.2f);
        float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 6f, 0f);
        Color gasCol = new Color(0.55f, 0.75f, 0.12f, Mathf.Clamp01(Toxic * 1.6f) * 0.85f * pulse);
        Color fireCol = new Color(1f, 0.3f, 0.05f, Mathf.Clamp01(Heat * 1.8f) * 0.9f * flicker);
        tintMat.color = Heat > Toxic ? fireCol : gasCol;
        // Vision qui se rétrécit : le voile se rapproche du centre
        float closing = Mathf.Max(Toxic, Heat);
        overlayRoot.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(0.4f, 1f, closing));
        // Assombrissement juste avant le malaise
        float dark = Mathf.InverseLerp(0.7f, 1f, closing) * 0.6f;
        fadeMat.color = new Color(0f, 0f, 0f, Mathf.Max(dark, fade));
    }

    private IEnumerator PassOut(bool byFire)
    {
        passingOut = true;
        var sm = ScenarioManager.Instance;
        for (fade = 0f; fade < 1f; fade += Time.deltaTime / 1.5f) { Visuals(); yield return null; }
        fade = 1f; Visuals();
        sm?.ReportMistake(byFire ? "You collapsed from the burns. In real life this could have been fatal"
                                 : "You passed out from the toxic gas. In real life this could have been fatal");

        // Réveil dehors, à côté du point de rassemblement (sans valider l'évacuation à sa place)
        var assembly = FindAnyObjectByType<AssemblyPoint>();
        var origin = FindAnyObjectByType<XROrigin>();
        Transform rig = origin != null ? origin.transform : cam.transform.root;
        if (assembly != null)
        {
            Vector3 target = assembly.transform.position + new Vector3(3.5f, 0f, 0f);
            if (UnityEngine.AI.NavMesh.SamplePosition(target, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) target = hit.position;
            var cc = rig.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Vector3 headOffset = cam.transform.position - rig.position; headOffset.y = 0f;
            rig.position = new Vector3(target.x, rig.position.y, target.z) - headOffset;
            if (cc != null) cc.enabled = true;
        }
        Toxic = 0f; Heat = 0f;
        burn.Stop();
        yield return new WaitForSeconds(1.5f);
        sm?.onFeedback.Invoke("Colleagues carried you outside. Breathe... then join the assembly point");
        for (; fade > 0f; fade -= Time.deltaTime / 2f) { Visuals(); yield return null; }
        fade = 0f;
        warnedGas = warnedFar = warnedFire = false;
        penalisedGas = penalisedFire = false;
        passingOut = false;
    }
}
