using UnityEngine;

// En VR l'interface ne peut pas être collée à l'écran : on la place dans le monde,
// devant le casque, et elle suit le regard en douceur (lazy follow).
public class HudFollower : MonoBehaviour
{
    [SerializeField] private float distance = 1.0f;
    [SerializeField] private float heightOffset = -0.1f;
    [SerializeField] private float followSpeed = 3f;
    [SerializeField] private float worldScale = 0.07f;      // le panneau fait 19,2 unités (100 px par unité) -> environ 1,3 m de large


    private Transform head;

    private void OnEnable()
    {
        transform.localScale = Vector3.one * worldScale;
    }

    private void LateUpdate()
    {
        if (head == null || !head.gameObject.activeInHierarchy)
        {
            if (Camera.main == null) return;
            head = Camera.main.transform;
            Snap();
        }

        Vector3 target = TargetPosition();
        transform.position = Vector3.Lerp(transform.position, target, followSpeed * Time.deltaTime);

        // Le panneau regarde dans la même direction que le joueur (lisible de face)
        Vector3 look = transform.position - head.position;
        if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look);
    }

    private Vector3 TargetPosition()
    {
        Vector3 forward = head.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        return head.position + forward.normalized * distance + Vector3.up * heightOffset;
    }

    private void Snap()
    {
        transform.position = TargetPosition();
    }
}
