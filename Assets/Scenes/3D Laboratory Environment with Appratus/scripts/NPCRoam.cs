using UnityEngine;
using UnityEngine.AI;

// Le technicien : il fait sa ronde, salue le joueur, provoque l'accident,
// puis devient une victime que le joueur doit secourir et évacuer.
[RequireComponent(typeof(NavMeshAgent))]
public class NPCRoam : MonoBehaviour, IInteractable
{
    private enum State { Patrol, Greet, GoToWork, Working, Flee, Dizzy, Collapsed, GettingUp, Evacuate, Safe }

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

    // ---------- IInteractable : le joueur peut l'aider quand il est au sol ----------
    public string Prompt => state == State.Collapsed ? "E : aider le technicien" : null;

    public void Interact()
    {
        if (state != State.Collapsed) return;

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm != null && !sm.IsCurrentStep(helpStepId))
        {
            sm.onFeedback.Invoke("Équipez-vous et donnez l'alerte avant de secourir le technicien !");
            return;
        }
        if (sm != null) sm.TryCompleteStep(helpStepId);

        StartGettingUp();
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
    }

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
            // Collapsed et Safe : il ne fait rien, il attend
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
        if (state == State.Collapsed || state == State.GettingUp ||
            state == State.Evacuate || state == State.Safe) return;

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
            ScenarioManager.Instance.onFeedback.Invoke("Le technicien a respiré les vapeurs !");
    }

    private void UpdateDizzy()
    {
        timer += Time.deltaTime;
        if (timer < dizzyDuration) return;

        // Il s'effondre au sol (puis l'Animator enchaîne sur la toux au sol)
        if (npcAnimator != null) npcAnimator.PlayCollapse();
        SetLying(true);
        state = State.Collapsed;

        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("Technicien à terre ! Équipez-vous, alertez, puis secourez-le");
    }

    // Quand il est allongé, le collider suit son corps pour que le joueur puisse le viser
    private void SetLying(bool lying)
    {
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

        agent.speed = walkSpeed * injuredSpeedMultiplier;
        if (exitPoint != null && NavMesh.SamplePosition(exitPoint.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);

        timer = 0f;
        state = State.Evacuate;

        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("Le technicien se dirige vers la sortie");
    }

    private void UpdateEvacuate()
    {
        timer += Time.deltaTime;

        // Arrivé à la sortie (ou bloqué trop longtemps) : il est en sécurité
        if (!HasArrived() && timer < 30f) return;

        agent.ResetPath();
        agent.speed = walkSpeed;
        if (npcAnimator != null) npcAnimator.SetInjured(false);
        state = State.Safe;

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm != null && sm.IsCurrentStep(evacuateStepId)) sm.TryCompleteStep(evacuateStepId);
    }
}
