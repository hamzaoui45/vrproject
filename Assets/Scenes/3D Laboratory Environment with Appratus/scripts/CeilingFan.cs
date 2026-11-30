using UnityEngine;

// Ventilateur d'extraction : les pales tournent et le moteur ronronne selon la vitesse demandée.
public class CeilingFan : MonoBehaviour
{
    [SerializeField] private Transform blades;
    [SerializeField] private float maxRpm = 600f;

    private AudioSource hum;
    private float target;
    private float current;

    private void Awake()
    {
        hum = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Ventilation", 2f, 0.12f, 0.95f), true, 9f);
        hum.volume = 0f;
        hum.Play();
    }

    // 0 = arrêt, 1 = vitesse maximale
    public void SetSpeed(float speed)
    {
        target = Mathf.Clamp01(speed);
    }

    private void Update()
    {
        current = Mathf.MoveTowards(current, target, Time.deltaTime * 0.5f);   // démarrage progressif
        if (blades != null) blades.Rotate(0f, current * maxRpm * 6f * Time.deltaTime, 0f, Space.Self);
        hum.volume = current;
        hum.pitch = 0.6f + current * 0.6f;
    }
}
