using System.Collections.Generic;
using TMPro;
using UnityEngine;

// La hotte : un bécher posé sur une plaque chauffante.
// On y verse des produits (flacons de la réserve) puis on peut chauffer.
// Chimie simplifiée mais réaliste :
//   HCl + NaOH            -> neutralisation (NaCl + eau), exothermique (+7 °C), pH 7  = protocole demandé
//   Javel + HCl            -> chlore Cl2 (toxique)                       -> urgence « dégagement toxique »
//   Javel + ammoniaque     -> chloramines (toxiques)                     -> urgence
//   Javel + éthanol        -> chloroforme + chaleur (toxique)            -> urgence
//   HCl + ammoniaque       -> fumées blanches de NH4Cl (irritant)        -> erreur
// Chauffage :
//   éthanol >= 78 °C (ébullition) : les vapeurs s'enflamment sur la plaque -> INCENDIE
//   javel >= 40 °C : décomposition, chlore -> urgence toxique
//   ammoniaque >= 35 °C : dégagement d'ammoniac (irritant ; toxique sans ventilation)
//   HCl non neutralisé >= 50 °C : vapeurs corrosives
//   solution >= 100 °C : ébullition, projections ; 15 s plus tard le bécher éclate
//   solution neutralisée chauffée à 60 °C puis plaque éteinte = test de chauffage réussi
// Un indicateur universel colore le liquide selon le pH (rouge acide, vert neutre, violet basique).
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

    [Header("Plaque chauffante et affichage")]
    [SerializeField] private string heatStepId = "chauffer";
    [SerializeField] private Renderer plateTop;               // dessus de la plaque (rougeoie quand elle chauffe)
    [SerializeField] private TMP_Text display;                // écran : contenu, température, pH, plaque
    [SerializeField] private Transform knob;                  // bouton de la plaque (tourne selon la puissance)

    private static readonly string[] HeaterNames = { "OFF", "LOW (70 °C)", "HIGH (150 °C)" };

    private readonly List<ChemicalBottle> poured = new List<ChemicalBottle>();
    private readonly HashSet<string> once = new HashSet<string>();
    private AudioSource pourSound, boilSound;
    private bool neutralized, failed;
    private float boilingSince = -1f;
    private string lastEvent = "Pour HCl then NaOH (neutralisation)";
    private Color lastEventColor = new Color(0.75f, 0.9f, 1f);
    private float nextDisplay;
    private Material plateMat;

    // Mode « expérience libre » (bouton du panneau d'accueil) : n'importe quel mélange, réactions aléatoires
    public static bool FreeMode;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => FreeMode = false;

    // Commande de la plaque bien visible et affichage géant de la température (créés au lancement)
    public Transform HeatControl { get; private set; }
    private TextMeshPro heatLabel, readout;
    private Transform readoutRoot;
    private Renderer beakerRenderer;
    private bool shattered;

    public float Temperature { get; private set; } = 20f;
    public int HeaterLevel { get; private set; }
    public bool Neutralized => neutralized;
    public bool Failed => failed;
    public float PH => ComputePH();
    public string LastEvent => lastEvent;

    public string Prompt
    {
        get
        {
            if (failed) return "Failed experiment: press RINSE to start again";
            if (ChemicalBottle.Carried.Count > 0) return "E: pour " + ChemicalBottle.Carried[0].DisplayName;
            if (poured.Count == 0) return "Fume hood: bring the chemicals from the storeroom";
            return "Beaker: " + Contents() + "  |  " + Mathf.RoundToInt(Temperature) + " °C";
        }
    }

    private void Awake()
    {
        pourSound = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Versement", 1f, 0.15f, 0.8f), false, 6f);
        boilSound = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Ebullition", 2f, 0.25f, 0.5f), true, 6f);
        if (plateTop != null) plateMat = plateTop.material;
        var beakerT = transform.Find("Bécher");
        if (beakerT != null) beakerRenderer = beakerT.GetComponentInChildren<Renderer>();
        BuildHeatControls();
        SetLevel(0, Color.clear);
        UpdateDisplay();
    }

    // ---------------- Commande de chauffe et affichage visibles ----------------
    // Le petit bouton de la plaque était dur à viser et l'écran latéral peu lisible :
    // un panneau « HOT PLATE » sur le devant de la hotte et une grande température au-dessus du bécher.
    private void BuildHeatControls()
    {
        Vector3 beaker = liquid != null ? liquid.position : transform.position + Vector3.up;
        // Direction de la pièce (là où se tient le joueur) : point du sol navigable le plus proche
        Vector3 toRoom = -transform.right;
        if (UnityEngine.AI.NavMesh.SamplePosition(new Vector3(beaker.x, 0f, beaker.z), out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas))
        {
            Vector3 d = hit.position - beaker; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) toRoom = d.normalized;
        }
        Vector3 side = Vector3.Cross(Vector3.up, toRoom);
        Quaternion face = Quaternion.LookRotation(-toRoom, Vector3.up);   // face avant vers le joueur

        // Panneau de commande (navy + jaune sécurité)
        var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = "Commande plaque chauffante";
        panel.transform.SetParent(transform, true);
        panel.transform.SetPositionAndRotation(beaker + toRoom * 0.42f + side * 0.5f - Vector3.up * 0.04f, face);
        panel.transform.localScale = Vector3.one;
        panel.GetComponent<MeshFilter>().sharedMesh = null;
        Destroy(panel.GetComponent<MeshRenderer>());
        var box = panel.GetComponent<BoxCollider>();
        box.size = new Vector3(0.26f, 0.16f, 0.06f);
        AddQuad(panel.transform, "Fond", new Vector3(0f, 0f, -0.031f), new Vector2(0.26f, 0.16f), new Color(0.043f, 0.075f, 0.12f));
        AddQuad(panel.transform, "Liseré", new Vector3(0f, 0.072f, -0.032f), new Vector2(0.26f, 0.016f), new Color(1f, 0.78f, 0.17f));
        heatLabel = AddText(panel.transform, new Vector3(0f, -0.006f, -0.033f), new Vector2(0.24f, 0.13f), 0.32f);
        var knob = panel.AddComponent<HotPlateKnob>();
        knob.Bind(this);
        var simple = panel.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
        simple.selectEntered.AddListener(_ => knob.Interact());
        HeatControl = panel.transform;

        // Grande température au-dessus du bécher (toujours tournée vers le joueur)
        readoutRoot = new GameObject("Température (affichage)").transform;
        readoutRoot.SetParent(transform, true);
        readoutRoot.position = beaker + Vector3.up * 0.38f + toRoom * 0.05f;
        readout = AddText(readoutRoot, Vector3.zero, new Vector2(0.6f, 0.22f), 0.75f);
        readout.outlineWidth = 0.25f;
        readout.outlineColor = new Color32(5, 10, 20, 255);
    }

    private static void AddQuad(Transform parent, string name, Vector3 localPos, Vector2 size, Color color)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.localPosition = localPos;
        q.transform.localRotation = Quaternion.identity;
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", color);
        q.GetComponent<MeshRenderer>().sharedMaterial = m;
    }

    private static TextMeshPro AddText(Transform parent, Vector3 localPos, Vector2 size, float fontSize)
    {
        var go = new GameObject("Texte");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        var t = go.AddComponent<TextMeshPro>();
        t.rectTransform.sizeDelta = size;
        t.fontSize = fontSize;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.richText = true;
        t.color = Color.white;
        return t;
    }

    private void LateUpdate()
    {
        if (readoutRoot == null) return;
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 look = readoutRoot.position - cam.transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.001f) readoutRoot.rotation = Quaternion.LookRotation(look, Vector3.up);
        }
        bool show = poured.Count > 0 || HeaterLevel > 0 || Temperature > 21f;
        if (readoutRoot.gameObject.activeSelf != show) readoutRoot.gameObject.SetActive(show);
    }

    private void UpdateHeatTexts()
    {
        string[] lv = { "OFF", "LOW", "HIGH" };
        string[] col = { "#9FB3C8", "#FFC72C", "#FF6A3D" };
        if (heatLabel != null)
            heatLabel.text = "<size=70%><color=#FFC72C>HOT PLATE</color></size>\n<b><color=" + col[HeaterLevel] + ">" + lv[HeaterLevel] + "</color></b>\n<size=55%>press: OFF > LOW > HIGH</size>";
        if (readout != null)
        {
            int t = Mathf.RoundToInt(Temperature);
            string c = Temperature >= 78f ? "#FF5A4A" : Temperature >= 50f ? "#FFB347" : "#FFFFFF";
            string goal = ScenarioManager.Instance != null && ScenarioManager.Instance.IsCurrentStep(heatStepId) ? "   <size=60%><color=#9FEFFF>target 60 °C, then OFF</color></size>" : "";
            readout.text = "<color=" + c + "><b>" + t + " °C</b></color>" + goal + "\n<size=55%>hot plate <color=" + col[HeaterLevel] + ">" + lv[HeaterLevel] + "</color></size>";
        }
    }

    // Clavier : on verse le premier produit du panier
    public void Interact()
    {
        if (failed) { Say("Failed experiment: press RINSE to start again", false); return; }
        if (ChemicalBottle.Carried.Count == 0)
        {
            ScenarioManager.Instance?.onFeedback.Invoke("Get the chemicals from the storeroom");
            return;
        }
        Pour(ChemicalBottle.Carried[0]);
    }

    // VR : le flacon tenu en main entre dans la zone au-dessus du bécher
    private void OnTriggerEnter(Collider other)
    {
        ChemicalBottle bottle = other.GetComponentInParent<ChemicalBottle>();
        if (bottle != null && !bottle.Poured && !failed) Pour(bottle);
    }

    // VR : flacon posé dans un support (socket) de la hotte
    public void PourBottle(ChemicalBottle bottle)
    {
        if (bottle != null && !bottle.Poured && !failed) Pour(bottle);
    }

    private void Pour(ChemicalBottle bottle)
    {
        if (poured.Count >= 4) { Say("The beaker is full: rinse it first", false); return; }
        bottle.MarkPoured();
        poured.Add(bottle);
        pourSound.Play();
        Say("You pour: " + bottle.DisplayName, true, false);
        React();
        SetLevel(poured.Count, IndicatorColor());
        UpdateDisplay();
    }

    private bool Has(Chemical chemical)
    {
        foreach (ChemicalBottle b in poured)
            if (b.Chemical == chemical) return true;
        return false;
    }

    // ---------------- Réactions au mélange ----------------
    private void React()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (FreeMode) { FreeReact(); return; }

        if (Has(Chemical.Javel) && Has(Chemical.HCl)) { Toxic("CHLORINE GAS! Bleach + acid releases toxic chlorine (Cl2)"); return; }
        if (Has(Chemical.Javel) && Has(Chemical.Ammoniaque)) { Toxic("CHLORAMINE GAS! Bleach + ammonia gives toxic chloramines"); return; }
        if (Has(Chemical.Javel) && Has(Chemical.Ethanol)) { Toxic("Bleach + ethanol makes chloroform and heat: toxic vapour"); return; }

        if (!neutralized && Has(Chemical.HCl) && Has(Chemical.NaOH))
        {
            neutralized = true;
            Temperature += 7f;   // réaction exothermique
            if (steam != null) steam.Play();
            bool ventilated = VentilationSystem.Instance != null && VentilationSystem.Instance.Running;
            if (!ventilated) Mistake("vent", "Working without ventilation! Turn it on in the technical room");
            Say("Neutralisation: HCl + NaOH -> NaCl + water. Exothermic (+7 °C), pH 7", true);
            sm?.Log("HCl + NaOH neutralisation done", true);
            sm?.CompleteWhenCurrent(stepId);
            return;
        }

        if (Has(Chemical.HCl) && Has(Chemical.Ammoniaque))
        {
            Temperature += 5f;
            Mistake("nh4cl", "White fumes of ammonium chloride (NH4Cl): irritating, not the protocol");
            return;
        }

        if (poured.Count >= 2 && !neutralized && !once.Contains("wrong"))
            Mistake("wrong", "Not the protocol: read the instructions on the fume hood, then RINSE");
    }

    // ---------------- Plaque chauffante ----------------
    public void CycleHeater() => SetHeater((HeaterLevel + 1) % 3);

    public void SetHeater(int level)
    {
        HeaterLevel = Mathf.Clamp(level, 0, 2);
        if (knob != null) knob.localRotation = Quaternion.Euler(HeaterLevel * 90f, 0f, 0f);
        Say("Hot plate: " + HeaterNames[HeaterLevel], true, false);
        if (FreeMode && HeaterLevel > 0 && poured.Count > 0) ScenarioManager.Instance?.CompleteWhenCurrent("chauffer_libre");
        bool ventilated = VentilationSystem.Instance != null && VentilationSystem.Instance.Running;
        if (HeaterLevel > 0 && poured.Count > 0 && !ventilated) Mistake("heatvent", "Heating without ventilation! Switch it on first");

        // Test de chauffage réussi : solution neutre chauffée à 60 °C puis plaque coupée avant l'ébullition
        if (HeaterLevel == 0 && neutralized && !failed && Temperature >= 58f && Temperature < 100f && !once.Contains("heatok"))
        {
            once.Add("heatok");
            Say("Heating test OK: the salt solution stays stable. Never heat bleach, ammonia or ethanol!", true);
            ScenarioManager.Instance?.Log("Heating test on the neutral solution done safely", true);
            ScenarioManager.Instance?.CompleteWhenCurrent(heatStepId);
        }
        UpdateDisplay();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        bool hasLiquid = poured.Count > 0;
        float boilPoint = Has(Chemical.Ethanol) ? 78f : 100f;

        if (HeaterLevel > 0 && hasLiquid)
        {
            float rate = HeaterLevel == 1 ? 1.5f : 4f;            // °C par seconde
            float plate = HeaterLevel == 1 ? 70f : 150f;
            if (Temperature < plate) Temperature = Mathf.Min(Temperature + rate * dt, Mathf.Min(plate, boilPoint));
        }
        else if (Temperature > 20f) Temperature = Mathf.Max(20f, Temperature - 0.5f * dt);

        if (plateMat != null)
        {
            float glow = HeaterLevel == 0 ? 0f : HeaterLevel == 1 ? 0.5f : 1f;
            plateMat.SetColor("_BaseColor", Color.Lerp(new Color(0.08f, 0.08f, 0.09f), new Color(0.6f, 0.12f, 0.05f), glow));
        }

        if (hasLiquid && !failed) CheckHeat(boilPoint);

        bool boiling = hasLiquid && Temperature >= boilPoint - 0.5f && HeaterLevel > 0;
        if (boiling && !boilSound.isPlaying) boilSound.Play();
        if (!boiling && boilSound.isPlaying) boilSound.Stop();
        if (steam != null && boiling && !steam.isPlaying) steam.Play();

        if (Time.time >= nextDisplay) { nextDisplay = Time.time + 0.25f; UpdateDisplay(); }
    }

    private void CheckHeat(float boilPoint)
    {
        bool ventilated = VentilationSystem.Instance != null && VentilationSystem.Instance.Running;
        if (FreeMode && FreeHeat()) return;

        if (Has(Chemical.Ethanol))
        {
            if (Temperature >= 60f) Warn("etoh60", "Ethanol vapour is building up above the hot plate (flash point 13 °C)!");
            if (Temperature >= 78f) { Fire("FIRE! Ethanol boils at 78 °C: its vapour ignited on the hot plate"); return; }
        }
        if (Has(Chemical.Javel) && Temperature >= 40f) { Toxic("Heated bleach decomposes and releases chlorine gas"); return; }
        if (Has(Chemical.Ammoniaque) && Temperature >= 35f)
        {
            if (!ventilated) { Toxic("Heated ammonia releases NH3 gas: toxic without ventilation"); return; }
            Mistake("nh3heat", "Heated ammonia releases irritating NH3 gas: never heat ammonia");
        }
        if (Has(Chemical.HCl) && !neutralized && Temperature >= 50f)
        {
            if (!ventilated) { Toxic("Hot hydrochloric acid gives off corrosive HCl fumes"); return; }
            Mistake("hclheat", "Hot HCl gives off corrosive fumes: do not heat a concentrated acid");
        }
        if (neutralized && Temperature >= 60f && HeaterLevel > 0) Warn("at60", "60 °C reached: switch the hot plate OFF now");

        // Ébullition de la solution aqueuse
        if (Temperature >= boilPoint - 0.5f && HeaterLevel > 0)
        {
            if (boilingSince < 0f)
            {
                boilingSince = Time.time;
                bool goggles = ScenarioManager.Instance != null && ScenarioManager.Instance.IsDone("lunettes");
                Mistake("boil", goggles ? "Boiling! Hot splashes hit your goggles: switch the hot plate off"
                                         : "Boiling! Hot splashes and no goggles: risk for your eyes");
            }
            else if (Time.time - boilingSince > 15f)
            {
                Fail("The beaker boiled dry and cracked: never leave a hot plate unattended");
            }
        }
        else boilingSince = -1f;
    }

    // ---------------- Expérience libre : réactions aléatoires mais plausibles ----------------
    private static bool Chance(float p) => Random.value < p;

    private void FreeReact()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        sm?.CompleteWhenCurrent("verser");
        if (poured.Count < 2) { Say("You pour " + poured[0].DisplayName + ". Add another chemical to see how they react", true); return; }
        sm?.CompleteWhenCurrent("melanger");
        bool ventilated = VentilationSystem.Instance != null && VentilationSystem.Instance.Running;
        Chemical added = poured[poured.Count - 1].Chemical;

        if (poured.Count >= 3)
        {
            float r = Random.value;
            if (r < 0.35f) { Explosion("UNKNOWN MIXTURE! Three chemicals reacted violently: the beaker exploded"); return; }
            if (r < 0.7f) { Toxic("UNKNOWN MIXTURE! Toxic gas is coming out of the beaker"); return; }
            Fire("UNKNOWN MIXTURE! The reaction got so hot that it caught fire");
            return;
        }
        if (Has(Chemical.Javel) && Has(Chemical.HCl)) { Toxic("CHLORINE GAS! Bleach + acid releases toxic chlorine (Cl2)"); return; }
        if (Has(Chemical.Javel) && Has(Chemical.Ammoniaque)) { Toxic("CHLORAMINE GAS! Bleach + ammonia gives toxic chloramines"); return; }
        if (Has(Chemical.Javel) && Has(Chemical.Ethanol))
        {
            if (Chance(0.4f)) Explosion("Bleach + ethanol reacted violently: the beaker burst and the vapour ignited");
            else Toxic("Bleach + ethanol makes chloroform: toxic vapour");
            return;
        }
        if (Has(Chemical.HCl) && Has(Chemical.NaOH))
        {
            float r = Random.value;
            if (r < 0.5f)
            {
                neutralized = true;
                Temperature += 7f;
                if (steam != null) steam.Play();
                Say("Neutralisation: HCl + NaOH -> NaCl + water. Exothermic (+7 °C), pH 7", true);
                return;
            }
            if (r < 0.8f)
            {
                neutralized = true;
                Temperature += 45f;
                if (steam != null) steam.Play();
                bool goggles = ScenarioManager.Instance != null && ScenarioManager.Instance.IsDone("lunettes");
                Mistake("spatter", goggles ? "Concentrated acid + base: violent reaction, hot corrosive splashes hit your goggles!"
                                           : "Concentrated acid + base: hot corrosive splashes and NO GOGGLES: rinse your eyes at the eyewash!");
                return;
            }
            Fail("The neutralisation got so hot that the beaker cracked: corrosive liquid on the bench");
            Shatter();
            return;
        }
        if (Has(Chemical.HCl) && Has(Chemical.Ammoniaque))
        {
            Temperature += 5f;
            if (!ventilated && Chance(0.5f)) { Toxic("Dense white NH4Cl fumes and no ventilation: the lab fills with irritant gas"); return; }
            Mistake("nh4cl", "White fumes of ammonium chloride (NH4Cl): irritating");
            return;
        }
        if (Has(Chemical.Ethanol))
        {
            Warn("etohmix", "No visible reaction, but the mixture contains ethanol: it is flammable. Careful with heat!");
            return;
        }
        Say("No visible reaction between " + Contents() + ". Try heating it, or rinse and try another mix", true);
    }

    // Chauffe en expérience libre : l'issue dépend du mélange, avec une part de hasard
    private bool FreeHeat()
    {
        if (Has(Chemical.Ethanol) && Temperature >= 70f && HeaterLevel == 2 && Chance(Time.deltaTime * 0.6f))
        {
            Explosion("Ethanol vapour exploded on the HIGH hot plate!");
            return true;
        }
        if (poured.Count >= 2 && !neutralized && Temperature >= 60f && !once.Contains("freehot"))
        {
            once.Add("freehot");
            float r = Random.value;
            if (r < 0.3f) { Toxic("The heated mixture decomposed and released toxic gas"); return true; }
            if (r < 0.45f) { Explosion("Pressure built up in the hot mixture: the beaker exploded"); return true; }
            Warn("freehotwarn", "The mixture is getting hot and smells strange: switch the hot plate OFF");
        }
        return false;
    }

    // Explosion du bécher : éclair, détonation, éclats, puis le liquide inflammable prend feu
    private void Explosion(string message)
    {
        if (failed) return;
        Vector3 at = liquid != null ? liquid.position : transform.position + Vector3.up;
        Shatter();

        var fx = new GameObject("Explosion");
        fx.transform.position = at;
        var flashGo = new GameObject("Éclair");
        flashGo.transform.SetParent(fx.transform, false);
        var flash = flashGo.AddComponent<Light>();
        flash.type = LightType.Point; flash.color = new Color(1f, 0.7f, 0.35f); flash.range = 8f; flash.intensity = 12f;
        Destroy(flashGo, 0.25f);   // on détruit l'objet entier (URP ajoute un composant lié à la lumière)
        var boom = SoundFactory.Source3D(fx, SoundFactory.Noise("Explosion", 1.2f, 1f, 0.92f), false, 30f);
        boom.spatialBlend = 0.6f; boom.volume = 1f; boom.Play();

        var ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false; main.duration = 0.5f; main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.35f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.6f, 0.2f), new Color(0.25f, 0.22f, 0.2f));
        main.gravityModifier = 0.6f;
        var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 120) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.05f;
        var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.dampen = 0.6f; col.bounce = 0.2f;
        var steamR = steam != null ? steam.GetComponent<ParticleSystemRenderer>() : null;
        if (steamR != null) fx.GetComponent<ParticleSystemRenderer>().sharedMaterial = steamR.sharedMaterial;
        ps.Play();
        Destroy(fx, 4f);

        Fire(message);   // le contenu inflammable s'enflamme : urgence incendie
    }

    private void Shatter()
    {
        shattered = true;
        if (beakerRenderer != null) beakerRenderer.enabled = false;
        if (liquid != null) liquid.gameObject.SetActive(false);
    }

    // ---------------- Issues ----------------
    private void Toxic(string message)
    {
        if (failed) return;
        Fail(message);
        SetLevel(poured.Count, new Color(0.75f, 0.9f, 0.2f));
        if (toxicCloud != null) toxicCloud.Release();
        if (director != null && toxicScenario != null) director.TriggerEmergency(toxicScenario);
    }

    private void Fire(string message)
    {
        if (failed) return;
        Fail(message);
        var fire = FindAnyObjectByType<FireHazard>(FindObjectsInactive.Include);
        ScenarioDefinition fireScenario = null;
        if (director != null)
            foreach (var s in director.Scenarios) if (s != null && s.hazard == ScenarioDefinition.Hazard.Fire) fireScenario = s;
        if (director != null && fireScenario != null) director.TriggerPlayerEmergency(fireScenario);
        if (fire != null)
        {
            for (Transform t = fire.transform; t != null; t = t.parent)          // le feu est rangé dans un groupe désactivé hors incendie
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            Vector3 spot = liquid != null ? liquid.position + Vector3.up * 0.1f : transform.position + Vector3.up;
            fire.IgniteAt(spot, FireHazard.FireClass.Solvent, 0.2f);
        }
    }

    private void Fail(string message)
    {
        failed = true;
        HeaterLevel = 0;
        ScenarioManager.Instance?.ReportMistake(message);
        lastEvent = message;
        lastEventColor = new Color(1f, 0.35f, 0.3f);
        UpdateDisplay();
    }

    private void Mistake(string key, string message)
    {
        if (!once.Add(key)) return;
        ScenarioManager.Instance?.ReportMistake(message);
        lastEvent = message;
        lastEventColor = new Color(1f, 0.6f, 0.25f);
    }

    private void Warn(string key, string message)
    {
        if (!once.Add(key)) return;
        Say(message, false);
    }

    private void Say(string message, bool good, bool remember = true)
    {
        ScenarioManager.Instance?.onFeedback.Invoke(message);
        if (!remember) return;
        lastEvent = message;
        lastEventColor = good ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.85f, 0.3f);
    }

    // Rincer le bécher : les flacons retournent à la réserve, on peut recommencer un test
    public void Rinse()
    {
        if (poured.Count == 0 && !failed) { Say("The beaker is already empty", false, false); return; }
        foreach (ChemicalBottle b in poured) b.ReturnToShelf();
        poured.Clear();
        once.Clear();
        neutralized = false;
        failed = false;
        shattered = false;
        if (beakerRenderer != null) beakerRenderer.enabled = true;
        boilingSince = -1f;
        HeaterLevel = 0;
        Temperature = 20f;
        if (steam != null) steam.Stop();
        SetLevel(0, Color.clear);
        Say("Beaker rinsed: the bottles went back to the storeroom", true);
        UpdateDisplay();
    }

    // ---------------- Affichage ----------------
    private string Contents()
    {
        if (poured.Count == 0) return "empty";
        var names = new List<string>();
        foreach (ChemicalBottle b in poured) names.Add(Short(b.Chemical));
        return string.Join(" + ", names);
    }

    private static string Short(Chemical c) => c == Chemical.Javel ? "Bleach" : c == Chemical.Ammoniaque ? "NH3" : c == Chemical.Ethanol ? "Ethanol" : c.ToString();

    private float ComputePH()
    {
        if (poured.Count == 0) return 7f;
        if (neutralized && !Has(Chemical.Javel) && !Has(Chemical.Ammoniaque)) return 7f;
        if (Has(Chemical.HCl)) return Has(Chemical.Ammoniaque) ? 5f : 1f;
        if (Has(Chemical.NaOH)) return 13f;
        if (Has(Chemical.Javel)) return 12f;
        if (Has(Chemical.Ammoniaque)) return 11f;
        return 7f;
    }

    // Indicateur universel : rouge (acide) -> vert (neutre) -> violet (basique)
    private Color IndicatorColor()
    {
        float ph = ComputePH();
        if (ph <= 2f) return new Color(0.9f, 0.15f, 0.12f);
        if (ph <= 5f) return new Color(0.95f, 0.6f, 0.1f);
        if (ph <= 8f) return new Color(0.3f, 0.8f, 0.3f);
        if (ph <= 11f) return new Color(0.2f, 0.4f, 0.9f);
        return new Color(0.5f, 0.2f, 0.75f);
    }

    private void UpdateDisplay()
    {
        UpdateHeatTexts();
        if (display == null) return;
        string t = Mathf.RoundToInt(Temperature) + " °C";
        string tColor = Temperature >= 78f ? "#FF5A4A" : Temperature >= 50f ? "#FFB347" : "#FFFFFF";
        display.text =
            "<b>BEAKER (universal indicator)</b>\n" +
            "Contents: " + Contents() + "\n" +
            "Temperature: <color=" + tColor + ">" + t + "</color>    pH: " + (poured.Count == 0 ? "-" : Mathf.RoundToInt(ComputePH()).ToString()) + "\n" +
            "Hot plate: " + HeaterNames[HeaterLevel] + "\n" +
            "<color=#" + ColorUtility.ToHtmlStringRGB(lastEventColor) + ">" + lastEvent + "</color>";
    }

    private void SetLevel(int count, Color color)
    {
        if (liquid == null) return;
        if (shattered) { liquid.gameObject.SetActive(false); return; }   // bécher éclaté : plus de liquide
        liquid.gameObject.SetActive(count > 0);
        Vector3 s = liquid.localScale;
        s.y = fullHeight * 0.5f * Mathf.Clamp(count, 0, 4) * 0.25f + 0.0001f;
        liquid.localScale = s;
        if (liquidRenderer != null && count > 0)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            liquidRenderer.SetPropertyBlock(block);
        }
    }
}
