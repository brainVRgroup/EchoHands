using UnityEngine;

public class SimulationEffectController : MonoBehaviour
{
    [Header("References")]
    // This MUST match the exact class name in your PsychedelicManager script
    public PsychedelicManager psychManager;

    public void StartPsychedelics()
    {
        if (psychManager != null) psychManager.StartTrip();
    }

    public void CalmDownEffects()
    {
        if (psychManager != null) psychManager.StopTrip();
    }
}