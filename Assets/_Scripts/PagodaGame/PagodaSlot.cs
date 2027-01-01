using UnityEngine;

public class PagodaSlot : MonoBehaviour
{
    [SerializeField] private Transform snapPoint;
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private Color color = Color.white;

    public Color SlotColor => color;
    public Transform SnapPoint => snapPoint != null ? snapPoint : transform;
    public SpherePiece CurrentSphere { get; private set; }

    private void Awake()
    {
        if (renderers == null || renderers.Length == 0)
        {
            Renderer r = GetComponentInChildren<Renderer>();
            if (r != null)
            {
                renderers = new[] { r };
            }
        }

        if (snapPoint == null)
        {
            snapPoint = transform;
        }

        ApplyColor(color);
    }

    public void SetColor(Color c)
    {
        color = c;
        ApplyColor(color);
    }

    public bool IsOccupiedByOther(SpherePiece sphere)
    {
        return CurrentSphere != null && CurrentSphere != sphere;
    }

    public void AssignSphere(SpherePiece sphere)
    {
        CurrentSphere = sphere;
    }

    public void ClearSphere(SpherePiece sphere)
    {
        if (CurrentSphere == sphere)
        {
            CurrentSphere = null;
        }
    }

    private void ApplyColor(Color c)
    {
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            r.material.SetColor("_Color", c);
        }
    }
}
