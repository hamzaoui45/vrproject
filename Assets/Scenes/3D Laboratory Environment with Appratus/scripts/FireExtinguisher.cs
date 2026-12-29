using UnityEngine;
using UnityEngine.InputSystem;

// Extincteur.
//  - En VR : XR Grab Interactable pour le saisir, la gâchette (Activate) déclenche le jet.
//  - Au clavier : E pour le prendre, clic gauche maintenu (action Attack) pour le jet, E pour le poser.
// Le jet est un SphereCastAll depuis la buse : s'il touche le feu, le feu diminue.
public class FireExtinguisher : HandHeldItem
{
    public enum Agent { Powder, CO2 }

    [Header("Type et charge")]
    [SerializeField] private Agent agent = Agent.Powder;
    [SerializeField] private float capacity = 14f;      // secondes de jet disponibles
    [SerializeField] private Transform gaugeNeedle;     // aiguille du manomètre (tourne autour de son axe Z local)
    [SerializeField] private float needleFull = 60f;    // angle de l'aiguille plein
    [SerializeField] private float needleEmpty = -60f;  // angle vide (zone rouge)

    private float remaining;
    private bool emptyWarned;

    public Agent Type => agent;
    public float Charge01 => capacity > 0f ? Mathf.Clamp01(remaining / capacity) : 0f;
    public string TypeName => agent == Agent.CO2 ? "CO2" : "powder";

    [SerializeField] private Transform nozzle;          // sortie du jet
    [SerializeField] private ParticleSystem spray;
    [SerializeField] private float range = 4f;
    [SerializeField] private float radius = 0.3f;
    [SerializeField] private float power = 1f;          // dégâts par seconde sur le feu

    private bool spraying;
    private InputAction sprayAction;

    public override string Prompt => held
        ? "Left click: spray (" + Mathf.RoundToInt(Charge01 * 100f) + " %)   |   E: put down"
        : "E: take the extinguisher " + TypeName + (Charge01 <= 0f ? " (EMPTY)" : "");

    protected override void Awake()
    {
        base.Awake();
        capacity = Mathf.Max(capacity, 25f);   // 25 s de jet (14 s c'était trop juste)
        radius = Mathf.Max(radius, 0.45f);     // jet plus large : plus facile de toucher le feu
        remaining = capacity;
        UpdateGauge();
        SetupSprayLook();
        if (GetComponent<UprightGrabTransformer>() == null)
            gameObject.AddComponent<UprightGrabTransformer>().aim = nozzle;
    }

    // ---------- Aspect réaliste du jet ----------
    // Poudre ABC : jet blanc-jaunâtre dense qui s'élargit, ralentit, retombe et laisse un nuage.
    // CO2 : jet blanc froid très rapide et étroit (« neige carbonique »), qui se dissipe vite.
    // Un second système (nuage) reste en suspension quelques secondes ; un sifflement accompagne le jet.
    private ParticleSystem cloud;
    private AudioSource hiss;

    private void SetupSprayLook()
    {
        if (spray == null) return;
        bool co2 = agent == Agent.CO2;
        spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // Jet principal
        var main = spray.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = co2 ? new ParticleSystem.MinMaxCurve(0.35f, 0.6f) : new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
        main.startSpeed = co2 ? new ParticleSystem.MinMaxCurve(9f, 13f) : new ParticleSystem.MinMaxCurve(6f, 9f);
        main.startSize = co2 ? new ParticleSystem.MinMaxCurve(0.08f, 0.14f) : new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = co2 ? new ParticleSystem.MinMaxGradient(new Color(0.9f, 0.95f, 1f, 0.45f), new Color(1f, 1f, 1f, 0.6f))
                              : new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.93f, 0.85f, 0.5f), new Color(1f, 0.98f, 0.9f, 0.65f));
        main.gravityModifier = co2 ? 0.05f : 0.35f;   // la poudre retombe
        main.maxParticles = 2500;

        var emission = spray.emission;
        emission.enabled = true;
        emission.rateOverTime = co2 ? 650f : 600f;   // dense : un panache continu, pas des points

        var shape = spray.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = co2 ? 5f : 9f;
        shape.radius = 0.015f;

        // Le jet ralentit dans l'air (traînée) : il s'élargit et forme un panache au lieu d'un trait
        var limit = spray.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = co2 ? 2.5f : 1.5f;
        limit.dampen = co2 ? 0.12f : 0.18f;

        var size = spray.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 2.6f), new Keyframe(1f, co2 ? 6f : 5.5f)));

        var color = spray.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.45f, 0.45f), new GradientAlphaKey(0f, 1f) });
        color.color = g;

        var noise = spray.noise;
        noise.enabled = true;
        noise.strength = co2 ? 0.6f : 0.9f;   // turbulences
        noise.frequency = 0.8f;
        noise.scrollSpeed = 0.6f;
        noise.damping = true;

        var rot = spray.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);

        // Le jet ne traverse pas les murs : il s'écrase dessus
        var coll = spray.collision;
        coll.enabled = true;
        coll.type = ParticleSystemCollisionType.World;
        coll.mode = ParticleSystemCollisionMode.Collision3D;
        coll.quality = ParticleSystemCollisionQuality.Low;
        coll.dampen = 0.7f;
        coll.bounce = 0.05f;
        coll.lifetimeLoss = 0.2f;
        coll.radiusScale = 0.3f;
        coll.collidesWith = ~0;
        coll.enableDynamicColliders = false;   // seulement murs / sol / meubles fixes (pas le joueur ni l'extincteur)

        var r = spray.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortMode = ParticleSystemSortMode.Distance;
        r.minParticleSize = 0f;
        r.maxParticleSize = 1f;

        // Nuage en suspension (poudre) / brouillard froid (CO2) qui reste après le jet
        if (cloud == null)
        {
            var go = new GameObject("Nuage du jet");
            go.transform.SetParent(spray.transform, false);
            cloud = go.AddComponent<ParticleSystem>();
            cloud.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = r.sharedMaterial;
        }
        var cm = cloud.main;
        cm.playOnAwake = false;
        cm.loop = true;
        cm.simulationSpace = ParticleSystemSimulationSpace.World;
        cm.startLifetime = co2 ? new ParticleSystem.MinMaxCurve(1.2f, 2f) : new ParticleSystem.MinMaxCurve(2.5f, 4f);
        cm.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
        cm.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        cm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        cm.startColor = co2 ? new Color(0.95f, 0.97f, 1f, 0.22f) : new Color(0.95f, 0.93f, 0.85f, 0.28f);
        cm.gravityModifier = co2 ? 0.02f : 0.06f;
        cm.maxParticles = 400;
        var ce = cloud.emission;
        ce.rateOverTime = co2 ? 25f : 40f;
        var cs = cloud.shape;
        cs.shapeType = ParticleSystemShapeType.Cone;
        cs.angle = 14f;
        cs.radius = 0.05f;
        var cl = cloud.limitVelocityOverLifetime;
        cl.enabled = true;
        cl.limit = 0.3f;
        cl.dampen = 0.08f;
        var csz = cloud.sizeOverLifetime;
        csz.enabled = true;
        csz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 3.5f));
        var cc = cloud.colorOverLifetime;
        cc.enabled = true;
        var cg = new Gradient();
        cg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        cc.color = cg;
        var cn = cloud.noise;
        cn.enabled = true;
        cn.strength = 0.4f;
        cn.frequency = 0.4f;
        cn.scrollSpeed = 0.3f;
        var ccoll = cloud.collision;
        ccoll.enabled = true;
        ccoll.type = ParticleSystemCollisionType.World;
        ccoll.mode = ParticleSystemCollisionMode.Collision3D;
        ccoll.quality = ParticleSystemCollisionQuality.Low;
        ccoll.dampen = 0.9f;
        ccoll.bounce = 0f;
        ccoll.radiusScale = 0.5f;
        ccoll.enableDynamicColliders = false;
        cloud.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.Distance;

        // Sifflement du jet
        if (hiss == null)
        {
            hiss = SoundFactory.Source3D(spray.gameObject, SoundFactory.Noise(co2 ? "Jet CO2" : "Jet poudre", 1.5f, co2 ? 0.55f : 0.45f, co2 ? 0.15f : 0.35f), true, 12f);
            hiss.playOnAwake = false;
            hiss.pitch = co2 ? 1.15f : 0.85f;
            hiss.Stop();
        }
    }

    // Branchées dans l'Inspector sur Activated / Deactivated du XR Grab Interactable
    public void StartSpray()
    {
        if (remaining <= 0f)
        {
            ScenarioManager.Instance?.onFeedback.Invoke("Extinguisher " + TypeName + " empty! Take another one");
            return;
        }
        spraying = true;
        if (spray != null) spray.Play();
        if (cloud != null) cloud.Play();
        if (hiss != null && !hiss.isPlaying) hiss.Play();
    }

    public void StopSpray()
    {
        spraying = false;
        if (spray != null) spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // les particules déjà sorties finissent leur vol
        if (cloud != null) cloud.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // le nuage reste quelques secondes
        if (hiss != null) hiss.Stop();
    }

    // ---------- Mode clavier : le clic gauche (action Attack) déclenche le jet ----------
    protected override void PickUp()
    {
        base.PickUp();
        sprayAction = InputSystem.actions.FindAction("Attack");
        if (sprayAction == null) return;
        sprayAction.performed += OnSprayPressed;
        sprayAction.canceled += OnSprayReleased;
    }

    protected override void Drop()
    {
        StopSpray();
        Unsubscribe();
        base.Drop();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    // VR : porté debout par la poignée, jet orienté par la main -> UprightGrabTransformer (ajouté dans Awake)

    private void Unsubscribe()
    {
        if (sprayAction == null) return;
        sprayAction.performed -= OnSprayPressed;
        sprayAction.canceled -= OnSprayReleased;
        sprayAction = null;
    }

    private void OnSprayPressed(InputAction.CallbackContext context) => StartSpray();
    private void OnSprayReleased(InputAction.CallbackContext context) => StopSpray();

    private void Update()
    {
        if (!spraying || nozzle == null) return;

        // La charge baisse pendant le jet ; le manomètre suit
        remaining -= Time.deltaTime;
        UpdateGauge();
        if (remaining <= 0f)
        {
            remaining = 0f;
            StopSpray();
            if (!emptyWarned)
            {
                emptyWarned = true;
                ScenarioManager.Instance?.onFeedback.Invoke(FireHazard.AnyBurning
                    ? "Extinguisher empty! Take the other one or evacuate"
                    : "Extinguisher empty");
            }
            return;
        }

        // Le jet part dans la direction avant de la buse (transform.forward).
        // SphereCastAll : on regarde tout ce que le jet traverse (la flaque est aussi un trigger)
        RaycastHit[] hits = Physics.SphereCastAll(nozzle.position, radius, nozzle.forward, range, ~0, QueryTriggerInteraction.Collide);
        foreach (RaycastHit hit in hits)
        {
            FireHazard fire = hit.collider.GetComponentInParent<FireHazard>();
            if (fire != null)
            {
                fire.Spray(power * Time.deltaTime, agent);
                break;
            }
        }
    }

    private void UpdateGauge()
    {
        if (gaugeNeedle == null) return;
        gaugeNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(needleEmpty, needleFull, Charge01));
    }
}
