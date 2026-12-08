namespace ImmersiveK3
{
    /// <summary>
    /// Session states used by K3HUD to show and hide the relevant UI buttons.
    /// Kept separate from K3GameManager so both the HUD and manager scripts can reference it.
    /// </summary>
    public enum K3SessionState
    {
        Ready,
        Running,
        Success,
        Evacuated,
        TimeExpired
    }
}
