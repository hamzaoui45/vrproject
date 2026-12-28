using UnityEngine;
using UnityEngine.AI;

// Le technicien : il fait sa ronde, salue le joueur, provoque l'accident,
// puis devient une victime que le joueur doit secourir et évacuer.
[RequireComponent(typeof(NavMeshAgent))]
public class NPCRoam : MonoBehaviour, IInteractable, IEvacuee
{
    private enum State { Patrol, Greet, GoToWork, Working, Flee, Dizzy, Collapsed, GettingUp, Evacuate, Safe,
                         Blinded, GuidedToEyewash, AtEyewash, Rinsed }

    [Header("Ronde (waypoints)")]
    [SerializeField] private Transform[] waypoints;            // points de passage, dans l'ordre
    [SerializeField] private float waitTime = 2f;              // pause à chaque point
    [SerializeField] private float roamRadius = 8f;            // si aucun waypoint : point aléatoire

    [Header("Saluer le joueur")]
    [SerializeField] private float greetDistance = 2.5f;       // distance à laquelle il remarque le joueur
    [SerializeField] private float greetDuration = 2.5f;
    [SerializeField] private float greetCooldown = 15f;        // il ne salue pas en boucle
    [SerializeField] private float turnSpeed = 5f;

    [Header("Travail à la paillasse")]
    [SerializeField] private float workDuration = 4f;          // sécurité si l'Animation Event n'arrive pas

    [Header("Fuite")]
    [SerializeField] private float fleeDistance = 10f;
    [SerializeField] private float fleeSpeedMultiplier = 2f;   // il court quand il fuit
    [SerializeField] private float fleeDuration = 8f;

    [Header("Victime de la fuite")]
    [SerializeField] private float exposureRadius = 3f;        // trop près de la flaque = intoxiqué
    [SerializeField] private float victimFleeDistance = 5f;    // il fait quelques mètres avant de tomber
    [SerializeField] private float dizzyDuration = 3f;
    [SerializeField] private float getUpDuration = 5.5f;   // clip GetUp joué à la vitesse 1.5
    [SerializeField] private float injuredSpeedMultiplier = 0.6f;
    [SerializeField] private Transform exitPoint;              // sortie du laboratoire
    [SerializeField] private string helpStepId = "secourir";
    [SerializeField] private string evacuateStepId = "evacuer";

    [Header("Projection dans les yeux")]
    [SerializeField] private EyewashStation eyewash;
    [SerializeField] private string guideStepId = "guider";

    [Header("Collider quand il est au sol")]
    [SerializeField] private Vector3 lyingCenter = new Vector3(0f, 0.25f, 0f);
    [SerializeField] private float lyingRadius = 0.5f;

    private NavMeshAgent agent;
    private NPCAnimator npcAnimator;
    private CapsuleCollider body;
    private Transform player;

    private State state = State.Patrol;
    private float timer;
    private float walkSpeed;
    private int waypointIndex;
    private float lastGreetTime = -100f;
    private bool exposed;                // a déjà été intoxiqué (une seule fois)

    // Travail en cours
    private LabAccident workTarget;
    private Vector3 lookAtPoint;

    // Collider debout (pour le remettre quand il se relève)
    private Vector3 standingCenter;
    private float standingRadius;
    private float standingHeight;
    private int standingDirection;

    // ---------- IInteractable : ce que le joueur peut faire avec lui selon son état ----------
    public string Prompt
    {
        get
        {
            switch (state)
            {
                case State.Collapsed: return "E: help the technician";
                case State.Blinded:   return "E: guide the technician to the eyewash";
                case State.Rinsed:    return "E: walk the technician to the exit";
                default:              return null;
            }
        }
    }

    // ---------- IEvacuee : compté au point de rassemblement ----------
    public string DisplayName => "the technician";
    public bool MustEvacuate => true;
    public bool IsSafe => state == State.Safe;
    public bool IsAtEyewash => state == State.AtEyewash;

    public void Interact()
    {
        ScenarioManager sm = ScenarioManager.Instance;

        switch (state)
        {
            case State.Collapsed:
                if (sm != null && !sm.IsCurrentStep(helpStepId))
                {
                    sm.onFeedback.Invoke("Put on your PPE and raise the alarm before helping the technician!");
                    return;
                }
                if (sm != null) sm.TryCompleteStep(helpStepId);
                StartGettingUp();
                Say("releve", true);
                break;

            case State.Blinded:
                if (sm != null && !sm.TryCompleteStep(guideStepId)) return;
                GuideToEyewash();
                break;

            case State.Rinsed:
                if (sm != null && !sm.IsCurrentStep(evacuateStepId))
                {
                    sm.onFeedback.Invoke("Call the emergency services first");
                    return;
                }
                if (npcAnimator != null) npcAnimator.SetInjured(true);
                GoToExit(walkSpeed * injuredSpeedMultiplier);
                break;
        }
    }

    private NPCVoice voice;
    private float nextCall;

    private void Say(string key, bool force = false)
    {
        if (voice == null) voice = GetComponent<NPCVoice>();
        if (voice != null) voice.Say(key, force);
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        npcAnimator = GetComponent<NPCAnimator>();
        body = GetComponent<CapsuleCollider>();
        walkSpeed = agent.speed;

        if (body != null)
        {
            standingCenter = body.center;
            standingRadius = body.radius;
            standingHeight = body.height;
            standingDirection = body.direction;
        }
    }

    private void Start()
    {
        FindPlayer();
        GoToNextPoint();
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.onStepSkipped.AddListener(OnStepSkipped);
    }

    private void OnDestroy()
    {
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.onStepSkipped.RemoveListener(OnStepSkipped);
    }

    // Le joueur a passé une tâche qui concernait le technicien : il se débrouille seul
    // (il se relève / se rince puis sort), pour que la suite du scénario reste possible.
    private void OnStepSkipped(string id)
    {
        bool help = id == Clean(helpStepId) || id == Clean(guideStepId) || id == "rincer";
        bool evacuate = id == Clean(evacuateStepId);
        if (!help && !evacuate) return;

        if (state == State.Collapsed || state == State.Dizzy)
        {
            StartGettingUp();   // il se relève puis part vers la sortie
            return;
        }
        if (state == State.Blinded || state == State.GuidedToEyewash || state == State.AtEyewash)
        {
            agent.ResetPath();
            state = State.Rinsed;
        }
        if (evacuate && state != State.Evacuate && state != State.Safe && state != State.GettingUp)
        {
            if (npcAnimator != null) npcAnimator.SetInjured(true);
            GoToExit(walkSpeed * injuredSpeedMultiplier);
        }
    }

    private static string Clean(string s) => string.IsNullOrEmpty(s) ? "" : s.Trim().ToLowerInvariant();

    // La tête du joueur : la caméra principale (FPS ou casque VR), sinon l'objet tagué Player
    private void FindPlayer()
    {
        if (Camera.main != null) player = Camera.main.transform;
        else
        {
            GameObject playerObject = GameObject.FindWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }
    }

    // Distance au sol (on ignore la hauteur : la tête du casque est à ~1,7 m du sol)
    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private void Update()
    {
        // Victime : appelle à l'aide de temps en temps
        if ((state == State.Collapsed || state == State.Blinded) && Time.time >= nextCall)
        {
            Say(state == State.Blinded ? "douche" : "aide");
            nextCall = Time.time + Random.Range(7f, 11f);
        }

        switch (state)
        {
            case State.Patrol:    UpdatePatrol();    break;
            case State.Greet:     UpdateGreet();     break;
            case State.GoToWork:  UpdateGoToWork();  break;
            case State.Working:   UpdateWorking();   break;
            case State.Flee:      UpdateFlee();      break;
            case State.Dizzy:     UpdateDizzy();     break;
            case State.GettingUp: UpdateGettingUp(); break;
            case State.Evacuate:  UpdateEvacuate();  break;
            case State.GuidedToEyewash: UpdateGuided(); break;
            // Collapsed, Safe, Blinded, AtEyewash, Rinsed : il attend le joueur
        }
    }

    // L'agent est-il arrivé ?
    private bool HasArrived()
    {
        if (agent.pathPending) return false;   // chemin pas encore prêt
        if (agent.remainingDistance > agent.stoppingDistance + 0.1f) return false;
        return true;
    }

    private void TurnTowards(Vector3 point)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;

        // Rotation progressive vers la cible (Slerp)
        Quaternion target = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.deltaTime);
    }

    // ---------- Ronde ----------
    private void UpdatePatrol()
    {
        // Le joueur est tout près : il le salue
        if (player == null || !player.gameObject.activeInHierarchy) FindPlayer();

        if (player != null && Time.time - lastGreetTime > greetCooldown &&
            FlatDistance(transform.position, player.position) < greetDistance)
        {
            StartGreet();
            return;
        }

        if (!HasArrived()) return;

        timer += Time.deltaTime;
        if (timer >= waitTime)
        {
            GoToNextPoint();
            timer = 0f;
        }
    }

    private void GoToNextPoint()
    {
        // Ronde : waypoint suivant (on revient au premier à la fin)
        if (waypoints != null && waypoints.Length > 0)
        {
            Transform point = waypoints[waypointIndex];
            waypointIndex = (waypointIndex + 1) % waypoints.Length;

            // Point du NavMesh le plus proche du waypoint
            if (point != null && NavMesh.SamplePosition(point.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }

        // Pas de waypoints : point aléatoire autour de lui
        for (int i = 0; i < 10; i++)
        {
            Vector3 random = transform.position + Random.insideUnitSphere * roamRadius;
            if (NavMesh.SamplePosition(random, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }

    // ---------- Saluer le joueur ----------
    private void StartGreet()
    {
        agent.ResetPath();
        lastGreetTime = Time.time;
        timer = 0f;
        if (npcAnimator != null) npcAnimator.PlayWave();
        state = State.Greet;
        Say("bonjour");
    }

    private void UpdateGreet()
    {
        if (player != null) TurnTowards(player.position);

        timer += Time.deltaTime;
        if (timer < greetDuration) return;

        timer = 0f;
        state = State.Patrol;
        GoToNextPoint();
    }

    // ---------- Aller travailler à la paillasse ----------
    // Appelée par LabAccident : le NPC va se placer près de l'erlenmeyer
    public bool GoWorkAt(LabAccident accident, Vector3 objectPosition)
    {
        if (state != State.Patrol && state != State.Greet) return false;

        // Point du NavMesh le plus proche de l'erlenmeyer
        if (!NavMesh.SamplePosition(objectPosition, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            return false;

        workTarget = accident;
        lookAtPoint = objectPosition;
        agent.speed = walkSpeed;
        agent.SetDestination(hit.position);
        state = State.GoToWork;
        return true;
    }

    private void UpdateGoToWork()
    {
        if (!HasArrived()) return;

        // Arrivé : il s'arrête, se tourne vers l'erlenmeyer et commence à le manipuler
        agent.ResetPath();
        Vector3 toObject = lookAtPoint - transform.position;
        toObject.y = 0f;
        if (toObject.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(toObject);

        if (npcAnimator != null) npcAnimator.PlayWork();
        timer = 0f;
        state = State.Working;
    }

    private void UpdateWorking()
    {
        // Normalement c'est l'Animation Event qui fait tomber l'erlenmeyer.
        // Sécurité : si l'événement n'arrive pas, on le fait tomber après workDuration.
        timer += Time.deltaTime;
        if (timer >= workDuration) DropFlask();
    }

    // Appelée par l'Animation Event placé sur le clip PickUp, au moment où la main touche l'erlenmeyer
    public void OnDropFlask()
    {
        if (state == State.Working) DropFlask();
    }

    private void DropFlask()
    {
        // Fausse manœuvre : il fait tomber l'erlenmeyer
        if (workTarget != null) workTarget.KnockOver(transform.position);
        workTarget = null;

        timer = 0f;
        state = State.Patrol;
        GoToNextPoint();
    }

    // ---------- Réaction à la fuite (appelée par ToxicPuddle) ----------
    public void ReactToLeak(Vector3 leakPosition)
    {
        if (!CanReact()) return;

        // Trop près de la flaque : il respire les vapeurs -> victime
        bool tooClose = Vector3.Distance(transform.position, leakPosition) < exposureRadius;
        if (tooClose && !exposed)
        {
            exposed = true;
            FleeFrom(leakPosition, victimFleeDistance);
            state = State.Flee;
            return;
        }

        FleeFrom(leakPosition, fleeDistance);
    }

    // Fuite : direction opposée à la menace, point valide sur le NavMesh
    public void FleeFrom(Vector3 threat)
    {
        if (!CanReact()) return;
        FleeFrom(threat, fleeDistance);
    }

    private void FleeFrom(Vector3 threat, float distance)
    {
        Vector3 away = transform.position - threat;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;

        Vector3 target = transform.position + away.normalized * distance;
        if (NavMesh.SamplePosition(target, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);

        agent.speed = walkSpeed * fleeSpeedMultiplier;   // il court
        workTarget = null;
        timer = 0f;
        state = State.Flee;
    }

    private void UpdateFlee()
    {
        timer += Time.deltaTime;

        // Victime : arrivé un peu plus loin (ou après quelques secondes), il est pris de vertige
        if (exposed && (HasArrived() || timer > 4f))
        {
            StartDizzy();
            return;
        }

        if (timer < fleeDuration) return;

        // Fin de la fuite : retour à la marche et à la ronde
        agent.speed = walkSpeed;
        timer = 0f;
        state = State.Patrol;
        GoToNextPoint();
    }

    // ---------- Victime : vertige puis malaise ----------
    private void StartDizzy()
    {
        agent.ResetPath();
        agent.speed = walkSpeed;
        if (npcAnimator != null) npcAnimator.PlayDizzy();
        timer = 0f;
        state = State.Dizzy;

        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("The technician breathed in the fumes!");
        Say("vertige", true);
    }

    private void UpdateDizzy()
    {
        timer += Time.deltaTime;
        if (timer < dizzyDuration) return;

        // Il s'effondre au sol (puis l'Animator enchaîne sur la toux au sol)
        if (npcAnimator != null) npcAnimator.PlayCollapse();
        SetLying(true);
        state = State.Collapsed;
        Say("aide", true);
        nextCall = Time.time + 8f;

        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("Technician down! Put on PPE, raise the alarm, then help him");
    }

    // Allongé : la capsule suit le corps (du bassin à la tête) pour que le rayon du joueur le touche
    // quelle que soit la direction dans laquelle il est tombé
    private Animator bodyAnimator;
    private bool lyingNow;

    private void LateUpdate()
    {
        if (!lyingNow || body == null) return;
        if (bodyAnimator == null) bodyAnimator = GetComponentInChildren<Animator>();
        Transform hips = bodyAnimator != null ? bodyAnimator.GetBoneTransform(HumanBodyBones.Hips) : null;
        Transform head = bodyAnimator != null ? bodyAnimator.GetBoneTransform(HumanBodyBones.Head) : null;
        if (hips == null || head == null) return;
        Vector3 a = transform.InverseTransformPoint(hips.position);
        Vector3 b = transform.InverseTransformPoint(head.position);
        Vector3 d = b - a;
        if (Mathf.Abs(d.y) > Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z))) return;   // en train de se relever
        body.direction = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? 0 : 2;
        Vector3 flat = new Vector3(d.x, 0f, d.z);
        Vector3 c = (a + b) * 0.5f - flat.normalized * 0.4f;   // décalé vers les jambes
        c.y = Mathf.Max(0.25f, c.y);
        body.center = c;
        body.radius = 0.35f;
        body.height = flat.magnitude + 1.4f;   // tête -> pieds
    }

    // Quand il est allongé, le collider suit son corps pour que le joueur puisse le viser
    private void SetLying(bool lying)
    {
        lyingNow = lying;
        if (body == null) return;

        if (lying)
        {
            body.direction = 2;           // axe Z : couché
            body.center = lyingCenter;
            body.radius = lyingRadius;
            body.height = 1.8f;
        }
        else
        {
            body.direction = standingDirection;
            body.center = standingCenter;
            body.radius = standingRadius;
            body.height = standingHeight;
        }
    }

    // ---------- Se relever puis évacuer ----------
    private void StartGettingUp()
    {
        if (npcAnimator != null) npcAnimator.PlayGetUp();
        timer = 0f;
        state = State.GettingUp;
    }

    private void UpdateGettingUp()
    {
        timer += Time.deltaTime;
        if (timer < getUpDuration) return;

        SetLying(false);
        if (npcAnimator != null) npcAnimator.SetInjured(true);   // marche blessée

        GoToExit(walkSpeed * injuredSpeedMultiplier);

        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("The technician is heading for the exit");
    }

    private float stillTime;

    private void UpdateEvacuate()
    {
        timer += Time.deltaTime;
        Vector3 exit = exitPoint != null ? exitPoint.position : transform.position;

        // Bloqué en route : nouveau chemin, puis sortie directe (il ne reste jamais dans le labo)
        bool placed = EvacuationHelper.KeepMoving(agent, exit, ref stillTime);
        if (!placed && timer >= 60f) { EvacuationHelper.PlaceOutside(agent, exit); placed = true; }

        // Arrivé à la sortie : il est en sécurité
        if (!placed && !HasArrived()) return;

        agent.ResetPath();
        agent.speed = walkSpeed;
        if (npcAnimator != null) npcAnimator.SetInjured(false);
        state = State.Safe;

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm != null && sm.IsCurrentStep(evacuateStepId)) sm.TryCompleteStep(evacuateStepId);
    }

    // ---------- Évacuation calme (fuite de gaz, panne) ----------
    public void EvacuateNow()
    {
        if (!CanReact()) return;
        GoToExit(walkSpeed);
        Say(FindAnyObjectByType<FireHazard>() != null && FireHazard.AnyBurning ? "feu" : "evacuer", true);
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("The technician is evacuating the lab");
    }

    private void GoToExit(float speed)
    {
        workTarget = null;
        agent.speed = speed;
        if (exitPoint != null && NavMesh.SamplePosition(exitPoint.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);
        timer = 0f;
        state = State.Evacuate;
    }

    // Peut-il encore réagir à un danger ? (pas s'il est déjà victime ou évacué)
    private bool CanReact()
    {
        return state == State.Patrol || state == State.Greet || state == State.GoToWork ||
               state == State.Working || state == State.Flee;
    }

    // ---------- Projection de produit dans les yeux ----------
    public void SufferEyeSplash()
    {
        if (!CanReact()) return;

        agent.ResetPath();
        workTarget = null;
        if (npcAnimator != null) npcAnimator.PlayDizzy();
        state = State.Blinded;
        Say("yeux", true);
        nextCall = Time.time + 7f;

        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("The technician got chemicals in his eyes!");
    }

    private void GuideToEyewash()
    {
        if (npcAnimator != null) npcAnimator.SetInjured(true);
        agent.speed = walkSpeed * injuredSpeedMultiplier;

        Vector3 target = eyewash != null && eyewash.StandPoint != null ? eyewash.StandPoint.position : transform.position;
        if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);

        timer = 0f;
        state = State.GuidedToEyewash;
    }

    private void UpdateGuided()
    {
        timer += Time.deltaTime;
        if (!HasArrived() && timer < 25f) return;

        agent.ResetPath();
        if (npcAnimator != null) npcAnimator.SetInjured(false);
        if (eyewash != null)
        {
            Vector3 look = eyewash.transform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look);
        }
        state = State.AtEyewash;

        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("Turn on the eyewash");
    }

    // Appelée par la douche oculaire à la fin du rinçage
    public void FinishRinse()
    {
        if (state == State.AtEyewash) { state = State.Rinsed; Say("rince", true); }
    }
}
