using System.Collections.Generic;
using UnityEngine;

// La ventilation du bâtiment : arrêtée, normale (disjoncteur du local technique)
// ou extraction d'urgence (bouton dans le labo). Elle pilote tous les ventilateurs.
public class VentilationSystem : MonoBehaviour
{
    public enum Mode { Off, Normal, Boost }

    public static VentilationSystem Instance { get; private set; }

    [SerializeField] private Mode mode = Mode.Off;

    private readonly List<CeilingFan> fans = new List<CeilingFan>();

    public Mode CurrentMode => mode;
    public bool Running => mode != Mode.Off;

    // Vitesse d'évacuation des gaz selon le mode
    public float ClearMultiplier => mode == Mode.Boost ? 6f : mode == Mode.Normal ? 2.5f : 1f;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        fans.AddRange(FindObjectsByType<CeilingFan>(FindObjectsSortMode.None));
        Apply();
    }

    public void SetMode(Mode newMode)
    {
        mode = newMode;
        Apply();
    }

    private void Apply()
    {
        float speed = mode == Mode.Boost ? 1f : mode == Mode.Normal ? 0.45f : 0f;
        foreach (CeilingFan fan in fans) fan.SetSpeed(speed);
    }
}
