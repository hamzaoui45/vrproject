using UnityEngine;
using UnityEngine.AI;

// Envoie les paramètres à l'Animator du NPC.
// Speed : 0 = idle, 1 = marche, 2 = course (Blend Tree)
[RequireComponent(typeof(NavMeshAgent))]
public class NPCAnimator : MonoBehaviour
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int WorkHash = Animator.StringToHash("Work");
    private static readonly int WaveHash = Animator.StringToHash("Wave");
    private static readonly int DizzyHash = Animator.StringToHash("Dizzy");
    private static readonly int CollapseHash = Animator.StringToHash("Collapse");
    private static readonly int GetUpHash = Animator.StringToHash("GetUp");
    private static readonly int InjuredHash = Animator.StringToHash("Injured");

    [SerializeField] private float dampTime = 0.15f;   // lissage du paramètre (transitions douces)

    private NavMeshAgent agent;
    private Animator animator;
    private float walkSpeed;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        walkSpeed = agent.speed;   // vitesse de marche de référence
    }

    private void Update()
    {
        // Vitesse réelle divisée par la vitesse de marche : 0 à l'arrêt, 1 en marchant, 2 en courant
        float speed = walkSpeed > 0f ? agent.velocity.magnitude / walkSpeed : 0f;
        animator.SetFloat(SpeedHash, speed, dampTime, Time.deltaTime);
    }

    public void PlayWork()     { animator.SetTrigger(WorkHash); }
    public void PlayWave()     { animator.SetTrigger(WaveHash); }
    public void PlayDizzy()    { animator.SetTrigger(DizzyHash); }
    public void PlayCollapse() { animator.SetTrigger(CollapseHash); }
    public void PlayGetUp()    { animator.SetTrigger(GetUpHash); }
    public void SetInjured(bool injured) { animator.SetBool(InjuredHash, injured); }
}
