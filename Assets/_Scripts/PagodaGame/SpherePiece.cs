using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SpherePiece : MonoBehaviour
{
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private ParticleSystem ps;
    [SerializeField] private Color color = Color.white;
    [SerializeField] private float snapLift = 0.02f;

    private PagodaSlot currentSlot;
    private PagodaGameManager gameManager;
    private readonly HashSet<PagodaSlot> overlappingSlots = new HashSet<PagodaSlot>();
    private Rigidbody rb;
    private bool isDragging;

    public Color PieceColor => color;
    public PagodaSlot CurrentSlot => currentSlot;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (renderers == null || renderers.Length == 0)
        {
            Renderer r = GetComponentInChildren<Renderer>();
            if (r != null)
            {
                renderers = new[] { r };
            }
        }

        ApplyColor(color);
    }

    public void SetGameManager(PagodaGameManager manager)
    {
        gameManager = manager;
    }

    public void SetColor(Color c)
    {
        color = c;
        ApplyColor(color);
    }

    public void DetachFromSlot()
    {
        if (currentSlot != null)
        {
            currentSlot.ClearSphere(this);
            currentSlot = null;
        }
        if (rb != null)
        {
            rb.isKinematic = false;
        }
    }

    public void AssignToSlot(PagodaSlot slot)
    {
        if (slot == null) return;
        currentSlot = slot;
        slot.AssignSphere(this);
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        Transform snap = slot.SnapPoint;

        if (snap != null)
        {
            transform.position = snap.position;
        }

        if (gameManager != null)
        {
            gameManager.CheckWin();
        }
    }

    public bool TryGetOverlappingSlot(out PagodaSlot slot)
    {
        slot = null;
        float bestDist = float.MaxValue;
        foreach (PagodaSlot candidate in overlappingSlots)
        {
            if (candidate == null) continue;
            float dist = Vector3.SqrMagnitude(candidate.SnapPoint.position - transform.position);
            if (dist < bestDist)
            {
                bestDist = dist;
                slot = candidate;
            }
        }
        return slot != null;
    }

    public void SetDragging(bool dragging)
    {
        isDragging = dragging;
    }

    private void OnTriggerEnter(Collider other)
    {
        PagodaSlot slot = other.GetComponentInParent<PagodaSlot>();
        if (slot != null)
        {
            overlappingSlots.Add(slot);
            TrySnapToSlot(slot);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        PagodaSlot slot = other.GetComponentInParent<PagodaSlot>();
        if (slot != null)
        {
            TrySnapToSlot(slot);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        PagodaSlot slot = other.GetComponentInParent<PagodaSlot>();
        if (slot != null)
        {
            overlappingSlots.Remove(slot);
        }
    }

    private void TrySnapToSlot(PagodaSlot slot)
    {
        if (isDragging || currentSlot != null) return;
        if (slot.IsOccupiedByOther(this)) return;
        AssignToSlot(slot);
    }

    private void ApplyColor(Color c)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            Material mat = r.material;

            mat.SetColor("_Color", c);
            mat.SetColor("_BaseColor", c);
        }

        if (ps != null)
        {
            var main = ps.main;
            main.startColor = c;
        }
    }
}