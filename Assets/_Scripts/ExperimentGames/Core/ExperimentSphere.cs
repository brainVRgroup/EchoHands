using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class ExperimentSphere : MonoBehaviour
{
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private ParticleSystem[] colorizedParticles;
    [SerializeField] private bool resetIfBelowHeight;
    [SerializeField] private float resetHeight = -5f;
    [Header("Release Physics")]
    [SerializeField] private bool useReleasePhysicsOverride;
    [SerializeField] private bool releaseAsKinematic;
    [SerializeField] private bool releaseUseGravity = true;
    [Header("Idle Float (Spawn/Reset)")]
    [SerializeField] private bool enableIdleFloat = true;
    [SerializeField, Min(0f)] private float idleLiftHeight = 0.06f;
    [SerializeField, Min(0.01f)] private float idleLiftDurationSeconds = 0.35f;
    [SerializeField, Min(0f)] private float idleBobAmplitude = 0.03f;
    [SerializeField, Min(0f)] private float idleBobSpeed = 1.6f;
    [SerializeField, Min(0f)] private float idleBobBlendInSeconds = 0.2f;
    [SerializeField] private bool randomizeIdleBobPhase;
    [Header("Reset Idle Float")]
    [SerializeField] private bool forceIdleFloatOnReset = true;
    [SerializeField] private bool suppressSnapBrieflyAfterReset = true;
    [SerializeField, Min(0f)] private float resetSnapSuppressDurationSeconds = 0.2f;

    private readonly HashSet<MonoBehaviour> overlappingSnapTargets = new HashSet<MonoBehaviour>();

    private Rigidbody body;
    private MonoBehaviour currentSnapTargetBehaviour;
    private MiniGameController owner;
    private Vector3 resetPosition;
    private Quaternion resetRotation;
    private bool isHeld;
    private bool snapSuppressed;
    private float visualAlpha = 1f;
    private bool hasBeenGrabbedSinceSpawn;
    private bool canSnapAfterRelease;
    private Coroutine idleFloatRoutine;
    private Coroutine resetSnapUnsuppressRoutine;
    private Vector3 idleFloatAnchorPosition;
    private Quaternion idleFloatAnchorRotation = Quaternion.identity;

    public event Action<ExperimentSphere, Collider> ContactDetected;
    public ExperimentSphereColor ColorId { get; private set; } = ExperimentSphereColor.White;
    public int RoundIndex { get; private set; } = -1;
    public MiniGameController Owner => owner;
    public bool IsSnappedToTarget => currentSnapTargetBehaviour != null;
    public bool IsHeld => isHeld;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();

        if (renderers == null || renderers.Length == 0)
        {
            Renderer renderer = GetComponentInChildren<Renderer>();
            if (renderer != null)
            {
                renderers = new[] { renderer };
            }
        }

        SetColor(ColorId);
    }

    private void Update()
    {
        if (resetIfBelowHeight && transform.position.y < resetHeight)
        {
            ResetToResetPose("height");
        }
    }

    private void OnDisable()
    {
        StopResetSnapUnsuppressRoutine();
        StopIdleFloat();
    }

    public void ConfigureForRound(MiniGameController gameOwner, int roundIndex, Transform resetAnchor)
    {
        StopResetSnapUnsuppressRoutine();
        StopIdleFloat();
        owner = gameOwner;
        RoundIndex = roundIndex;
        isHeld = false;
        hasBeenGrabbedSinceSpawn = false;
        canSnapAfterRelease = false;
        snapSuppressed = false;
        overlappingSnapTargets.Clear();
        ReleaseCurrentSnapTarget();

        if (resetAnchor != null)
        {
            resetPosition = resetAnchor.position;
            resetRotation = resetAnchor.rotation;
        }
        else
        {
            resetPosition = transform.position;
            resetRotation = transform.rotation;
        }
    }

    public void SetColor(ExperimentSphereColor colorId)
    {
        ColorId = colorId;
        ApplyColor(ExperimentSphereColorLibrary.GetSphereColor(colorId));
    }

    public void SetVisualAlpha(float alpha)
    {
        visualAlpha = Mathf.Clamp01(alpha);
        ApplyColor(ExperimentSphereColorLibrary.GetSphereColor(ColorId));
    }

    public void SetInteractionEnabled(bool enabled, bool releaseSnapTarget = true)
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = enabled;
            }
        }

        if (!enabled)
        {
            StopIdleFloat();
            isHeld = false;
            if (releaseSnapTarget)
            {
                ReleaseCurrentSnapTarget();
            }

            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
        }
    }

    public void NotifyGrabStarted()
    {
        if (isHeld)
        {
            return;
        }

        StopResetSnapUnsuppressRoutine();
        StopIdleFloat();
        isHeld = true;
        snapSuppressed = false;
        hasBeenGrabbedSinceSpawn = true;
        ReleaseCurrentSnapTarget();

        if (body != null)
        {
            body.isKinematic = false;
            body.useGravity = true;
            body.WakeUp();
        }

        owner?.NotifySphereGrabbed(this);
    }

    public void NotifyGrabEnded(bool skipSphereReleasePhysics = false)
    {
        if (!isHeld)
        {
            return;
        }

        isHeld = false;
        canSnapAfterRelease = hasBeenGrabbedSinceSpawn;
        TrySnapToBestTarget();

        if (currentSnapTargetBehaviour == null && !skipSphereReleasePhysics)
        {
            ApplyPostReleasePhysics();
        }
    }

    public void ResetToResetPose(string reason)
    {
        StopResetSnapUnsuppressRoutine();
        StopIdleFloat();
        isHeld = false;
        hasBeenGrabbedSinceSpawn = false;
        canSnapAfterRelease = false;
        overlappingSnapTargets.Clear();
        snapSuppressed = suppressSnapBrieflyAfterReset;
        ReleaseCurrentSnapTarget();

        transform.SetPositionAndRotation(resetPosition, resetRotation);

        if (body != null)
        {
            body.isKinematic = false;
            body.useGravity = true;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
        }

        ApplyPostReleasePhysics();

        owner?.NotifySphereReset(this, reason);
        if (forceIdleFloatOnReset)
        {
            BeginIdleFloat();
        }

        if (suppressSnapBrieflyAfterReset)
        {
            resetSnapUnsuppressRoutine = StartCoroutine(UnsuppressSnapAfterDelay());
        }
    }

    public void SetReleasePhysicsOverride(bool enabled, bool isKinematic, bool useGravity)
    {
        useReleasePhysicsOverride = enabled;
        releaseAsKinematic = isKinematic;
        releaseUseGravity = useGravity;
    }

    public void PrepareForScoredDrop(bool useGravity)
    {
        StopIdleFloat();
        isHeld = false;
        canSnapAfterRelease = false;
        snapSuppressed = true;
        ReleaseCurrentSnapTarget();

        // Ensure any later grab-end callback keeps the sphere dynamic.
        useReleasePhysicsOverride = true;
        releaseAsKinematic = false;
        releaseUseGravity = useGravity;

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = false;
            body.useGravity = useGravity;
            body.WakeUp();
        }
    }

    public void SetSnapSuppressed(bool suppressed)
    {
        if (suppressed)
        {
            StopResetSnapUnsuppressRoutine();
        }

        snapSuppressed = suppressed;
    }

    public void TrySnapNow()
    {
        TrySnapToBestTarget();
    }

    public void ForceSnapToTarget(Component targetComponent)
    {
        if (targetComponent is IExperimentSphereSnapTarget snapTarget)
        {
            SnapToTarget(targetComponent as MonoBehaviour, snapTarget);
        }
    }

    public void BeginIdleFloat(bool includeLift = true)
    {
        if (!enableIdleFloat || currentSnapTargetBehaviour != null)
        {
            return;
        }

        StopIdleFloat();
        idleFloatAnchorPosition = transform.position;
        idleFloatAnchorRotation = transform.rotation;
        idleFloatRoutine = StartCoroutine(IdleFloatRoutine(includeLift));
    }

    public void StopIdleFloat()
    {
        if (idleFloatRoutine == null)
        {
            return;
        }

        StopCoroutine(idleFloatRoutine);
        idleFloatRoutine = null;
    }

    public bool BelongsTo(MiniGameController controller, int roundIndex)
    {
        return owner == controller && RoundIndex == roundIndex;
    }

    private void OnTriggerEnter(Collider other)
    {
        ContactDetected?.Invoke(this, other);

        MonoBehaviour targetBehaviour = ResolveSnapTarget(other);
        if (targetBehaviour == null)
        {
            return;
        }

        overlappingSnapTargets.Add(targetBehaviour);
        TrySnapToBestTarget();
    }

    private void OnTriggerStay(Collider other)
    {
        MonoBehaviour targetBehaviour = ResolveSnapTarget(other);
        if (targetBehaviour == null)
        {
            return;
        }

        overlappingSnapTargets.Add(targetBehaviour);
        TrySnapToBestTarget();
    }

    private void OnTriggerExit(Collider other)
    {
        MonoBehaviour targetBehaviour = ResolveSnapTarget(other);
        if (targetBehaviour == null)
        {
            return;
        }

        overlappingSnapTargets.Remove(targetBehaviour);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision == null || collision.collider == null)
        {
            return;
        }

        ContactDetected?.Invoke(this, collision.collider);
    }

    private void TrySnapToBestTarget()
    {
        if (snapSuppressed || isHeld || currentSnapTargetBehaviour != null || owner == null || !owner.CanSphereInteract(this))
        {
            return;
        }

        // Prevent automatic solve states at spawn/start positions.
        if (!canSnapAfterRelease)
        {
            return;
        }

        MonoBehaviour bestTargetBehaviour = null;
        IExperimentSphereSnapTarget bestTarget = null;
        float bestDistance = float.MaxValue;

        foreach (MonoBehaviour targetBehaviour in overlappingSnapTargets)
        {
            if (targetBehaviour == null || !(targetBehaviour is IExperimentSphereSnapTarget target))
            {
                continue;
            }

            if (!target.CanAcceptSphere(this))
            {
                continue;
            }

            Transform snapPoint = target.GetSnapPoint(this);
            if (snapPoint == null)
            {
                continue;
            }

            float distance = Vector3.SqrMagnitude(snapPoint.position - transform.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestTargetBehaviour = targetBehaviour;
                bestTarget = target;
            }
        }

        if (bestTargetBehaviour != null && bestTarget != null)
        {
            SnapToTarget(bestTargetBehaviour, bestTarget);
        }
    }

    private void SnapToTarget(MonoBehaviour targetBehaviour, IExperimentSphereSnapTarget target)
    {
        StopIdleFloat();
        currentSnapTargetBehaviour = targetBehaviour;

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        Transform snapPoint = target.GetSnapPoint(this);
        if (snapPoint != null)
        {
            transform.SetPositionAndRotation(snapPoint.position, snapPoint.rotation);
        }

        target.OnSphereSnapped(this);
    }

    private void ReleaseCurrentSnapTarget()
    {
        if (currentSnapTargetBehaviour is IExperimentSphereSnapTarget currentTarget)
        {
            currentTarget.OnSphereReleased(this);
        }

        currentSnapTargetBehaviour = null;
    }

    private MonoBehaviour ResolveSnapTarget(Collider other)
    {
        MonoBehaviour[] behaviours = other.GetComponentsInParent<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IExperimentSphereSnapTarget)
            {
                return behaviours[i];
            }
        }

        return null;
    }

    private void ApplyColor(Color color)
    {
        color.r *= visualAlpha;
        color.g *= visualAlpha;
        color.b *= visualAlpha;
        color.a *= visualAlpha;

        if (renderers != null)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                Material material = renderer.material;
                ConfigureMaterialSurfaceForAlpha(material, color.a);
                material.SetColor("_Color", color);
                material.SetColor("_BaseColor", color);
                if (material.HasProperty("_EffectOpacity"))
                {
                    material.SetFloat("_EffectOpacity", color.a);
                }

                PsychedelicFadeChannel channel = renderer.GetComponent<PsychedelicFadeChannel>();
                if (channel == null)
                {
                    channel = renderer.gameObject.AddComponent<PsychedelicFadeChannel>();
                }

                channel.OpacityMultiplier = visualAlpha;
            }
        }

        if (colorizedParticles == null)
        {
            return;
        }

        for (int i = 0; i < colorizedParticles.Length; i++)
        {
            ParticleSystem particleSystem = colorizedParticles[i];
            if (particleSystem == null)
            {
                continue;
            }

            ParticleSystem.MainModule main = particleSystem.main;
            main.startColor = color;
        }
    }

    private void ApplyPostReleasePhysics()
    {
        if (body == null)
        {
            return;
        }

        if (!useReleasePhysicsOverride)
        {
            body.isKinematic = false;
            body.useGravity = true;
            return;
        }

        body.isKinematic = releaseAsKinematic;
        body.useGravity = releaseUseGravity;

        if (releaseAsKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }

    private IEnumerator IdleFloatRoutine(bool includeLift)
    {
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.useGravity = false;
        }

        Vector3 basePosition = idleFloatAnchorPosition;

        if (includeLift && idleLiftHeight > 0f && idleLiftDurationSeconds > 0f)
        {
            float elapsed = 0f;
            float duration = Mathf.Max(0.01f, idleLiftDurationSeconds);

            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f); // Ease-out lift.
                Vector3 liftedPosition = basePosition + (Vector3.up * (idleLiftHeight * eased));
                transform.SetPositionAndRotation(liftedPosition, idleFloatAnchorRotation);
                elapsed += Time.deltaTime;
                yield return null;
            }

            basePosition += Vector3.up * idleLiftHeight;
            transform.SetPositionAndRotation(basePosition, idleFloatAnchorRotation);
        }

        float phaseOffset = randomizeIdleBobPhase ? UnityEngine.Random.value * Mathf.PI * 2f : 0f;
        float bobElapsed = 0f;
        while (true)
        {
            float blendIn = idleBobBlendInSeconds <= 0f
                ? 1f
                : Mathf.Clamp01(bobElapsed / idleBobBlendInSeconds);
            blendIn = Mathf.SmoothStep(0f, 1f, blendIn);

            float bobOffset = Mathf.Sin((bobElapsed * idleBobSpeed) + phaseOffset) * idleBobAmplitude * blendIn;
            Vector3 bobPosition = basePosition + (Vector3.up * bobOffset);
            transform.SetPositionAndRotation(bobPosition, idleFloatAnchorRotation);
            bobElapsed += Time.deltaTime;
            yield return null;
        }
    }

    private void ConfigureMaterialSurfaceForAlpha(Material material, float alpha)
    {
        if (material == null)
        {
            return;
        }

        bool transparent = alpha < 0.999f;
        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", transparent ? 1f : 0f);
        }

        if (material.HasProperty("_Blend"))
        {
            material.SetFloat("_Blend", 0f);
        }

        if (material.HasProperty("_SrcBlend"))
        {
            material.SetFloat("_SrcBlend", transparent ? 5f : 1f); // SrcAlpha : One
        }

        if (material.HasProperty("_DstBlend"))
        {
            material.SetFloat("_DstBlend", transparent ? 10f : 0f); // OneMinusSrcAlpha : Zero
        }

        if (material.HasProperty("_ZWrite"))
        {
            material.SetFloat("_ZWrite", transparent ? 0f : 1f);
        }

        if (material.HasProperty("_AlphaClip"))
        {
            material.SetFloat("_AlphaClip", 0f);
        }

        material.renderQueue = transparent ? 3000 : -1;
    }

    private IEnumerator UnsuppressSnapAfterDelay()
    {
        float delay = Mathf.Max(0f, resetSnapSuppressDurationSeconds);
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        snapSuppressed = false;
        resetSnapUnsuppressRoutine = null;
    }

    private void StopResetSnapUnsuppressRoutine()
    {
        if (resetSnapUnsuppressRoutine == null)
        {
            return;
        }

        StopCoroutine(resetSnapUnsuppressRoutine);
        resetSnapUnsuppressRoutine = null;
    }
}
