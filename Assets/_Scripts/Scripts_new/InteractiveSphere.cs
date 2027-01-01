using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class InteractiveSphere : MonoBehaviour
{
    public Renderer sphereRenderer;

    [Header("Particle Effects")]
    public ParticleSystem trailParticles;
    public GameObject splashEffectPrefab;

    [Header("Motion & Scale Settings")]
    public float floatDuration = 8.0f;
    [Range(0.1f, 2.0f)] public float arrivalSmoothness = 1.0f;
    public float landingArcHeight = 0.5f;
    public float startScale = 0.1f; // The "tiny" size at spawn
    private Vector3 targetScale;    // The final size

    [Header("Success Effect Settings")]
    public float effectDuration = 3.0f;
    public float maxShakeIntensity = 0.008f;
    public float maxGlowIntensity = 3.5f;

    private Color glowColor = Color.red;
    private Vector3 targetPosition;
    private Vector3 startPosition;
    private float moveTimer = 0f;
    private bool isFloating = false;
    private bool isCompleted = false;
    private float successTimer = 0f;
    private Vector3 shakeBasePosition;
    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = true;
        if (sphereRenderer == null) sphereRenderer = GetComponent<Renderer>();

        // Save the current scale as the final target
        targetScale = transform.localScale;

        if (trailParticles != null) trailParticles.Play();
    }

    void Update()
    {
        if (transform.position.y < -2.0f && !isFloating && !isCompleted)
        {
            ResetToHome();
        }

        if (isCompleted)
        {
            HandleSuccessEffect();
            return;
        }

        if (GetComponent<FixedJoint>() != null && isFloating) OnPickUp();

        if (isFloating)
        {
            ApplyFloatingMovementAndScale();
        }
    }

    void ApplyFloatingMovementAndScale()
    {
        moveTimer += Time.deltaTime;
        float rawProgress = Mathf.Clamp01(moveTimer / floatDuration);
        float smoothProgress = 1f - Mathf.Pow(1f - rawProgress, arrivalSmoothness + 1f);

        // --- SCALE LOGIC ---
        // Lerp from tiny startScale to the saved targetScale
        transform.localScale = Vector3.Lerp(Vector3.one * startScale, targetScale, smoothProgress);

        // --- POSITION LOGIC ---
        float arc = Mathf.Sin(smoothProgress * Mathf.PI) * landingArcHeight;
        Vector3 horizontalPos = Vector3.Lerp(startPosition, targetPosition, smoothProgress);
        float bob = Mathf.Sin(Time.time * 2f) * 0.05f;

        transform.position = horizontalPos + (Vector3.up * (arc + bob));
    }

    void ResetToHome()
    {
        if (splashEffectPrefab != null)
        {
            Instantiate(splashEffectPrefab, new Vector3(transform.position.x, -2.0f, transform.position.z), Quaternion.identity);
        }

        transform.position = targetPosition + (Vector3.up * 0.8f);
        // Ensure it stays at target scale if dropped
        transform.localScale = targetScale;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.AddForce(Vector3.down * 2.0f, ForceMode.Impulse);
    }

    void HandleSuccessEffect()
    {
        if (successTimer < effectDuration)
        {
            successTimer += Time.deltaTime;
            float progress = Mathf.Clamp01(successTimer / effectDuration);
            float shakeDampener = Mathf.Sin(progress * Mathf.PI);
            transform.position = shakeBasePosition + (Random.insideUnitSphere * maxShakeIntensity * shakeDampener);

            if (sphereRenderer != null)
            {
                Color currentGlow = Color.Lerp(Color.black, glowColor * maxGlowIntensity, progress);
                sphereRenderer.material.SetColor("_EmissionColor", currentGlow);
            }
        }
    }

    public void OnPickUp()
    {
        isFloating = false;
        rb.isKinematic = false;
        // Ensure scale is locked to target size when grabbed
        transform.localScale = targetScale;
    }

    public void TriggerSuccess()
    {
        if (isCompleted) return;
        isFloating = false;
        isCompleted = true;
        rb.isKinematic = true;
        shakeBasePosition = transform.position;
        successTimer = 0f;

        if (trailParticles != null)
        {
            var emission = trailParticles.emission;
            emission.enabled = false;
        }

        // Sphere simply turns white/solid without the glowing intensity logic
        if (sphereRenderer != null)
        {
            sphereRenderer.material.color = Color.white;
        }
    }

    public void ConfigurePath(Vector3 target, Vector3 start)
    {
        targetPosition = target;
        startPosition = start;
        transform.position = start;
        transform.localScale = Vector3.one * startScale; // Start tiny
        moveTimer = 0f;
        isFloating = true;

        if (trailParticles != null)
        {
            var emission = trailParticles.emission;
            emission.enabled = true;
            trailParticles.Play();
        }
    }
}