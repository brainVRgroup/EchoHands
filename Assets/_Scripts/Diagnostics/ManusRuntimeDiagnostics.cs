using System.Collections;
using System.Text;
using Manus;
using Manus.Skeletons;
using UnityEngine;

public sealed class ManusRuntimeDiagnostics : MonoBehaviour
{
    [SerializeField] private float[] sampleDelaysSeconds = { 0.25f, 1f, 3f };
    [SerializeField] private bool logOnF9 = true;
    [SerializeField] private bool includeWorldPose = true;

    private Transform cameraTransform;
    private Transform leftHandRoot;
    private Transform rightHandRoot;
    private Transform leftInnerHand;
    private Transform rightInnerHand;
    private Skeleton leftSkeleton;
    private Skeleton rightSkeleton;

    private IEnumerator Start()
    {
        CacheReferences();

        if (sampleDelaysSeconds == null || sampleDelaysSeconds.Length == 0)
        {
            LogSnapshot("no-delays");
            yield break;
        }

        float previousDelay = 0f;

        for (int i = 0; i < sampleDelaysSeconds.Length; i++)
        {
            float currentDelay = Mathf.Max(0f, sampleDelaysSeconds[i]);
            float waitDuration = Mathf.Max(0f, currentDelay - previousDelay);

            if (waitDuration > 0f)
            {
                yield return new WaitForSeconds(waitDuration);
            }

            LogSnapshot($"t+{currentDelay:0.###}s");
            previousDelay = currentDelay;
        }
    }

    private void Update()
    {
        if (logOnF9 && Input.GetKeyDown(KeyCode.F9))
        {
            LogSnapshot("manual-F9");
        }
    }

    private void CacheReferences()
    {
        cameraTransform = GetComponentInChildren<Camera>(true)?.transform;
        leftHandRoot = FindDescendantByName(transform, "ManusHand_L");
        rightHandRoot = FindDescendantByName(transform, "ManusHand_R");
        leftInnerHand = FindDescendantByName(leftHandRoot, "hand_l");
        rightInnerHand = FindDescendantByName(rightHandRoot, "hand_r");
        leftSkeleton = leftHandRoot != null ? leftHandRoot.GetComponent<Skeleton>() : null;
        rightSkeleton = rightHandRoot != null ? rightHandRoot.GetComponent<Skeleton>() : null;
    }

    private void LogSnapshot(string label)
    {
        CacheReferences();

        StringBuilder builder = new StringBuilder(2048);
        builder.AppendLine($"[ManusRuntimeDiagnostics] {label}");
        AppendPose(builder, "PlayerRoot", transform);
        AppendPose(builder, "Camera", cameraTransform);
        AppendPose(builder, "LeftHandRoot", leftHandRoot);
        AppendPose(builder, "LeftInnerHand", leftInnerHand);
        AppendSkeleton(builder, "LeftSkeleton", leftSkeleton);
        AppendPose(builder, "RightHandRoot", rightHandRoot);
        AppendPose(builder, "RightInnerHand", rightInnerHand);
        AppendSkeleton(builder, "RightSkeleton", rightSkeleton);

        Debug.Log(builder.ToString(), this);
    }

    private void AppendPose(StringBuilder builder, string label, Transform target)
    {
        if (target == null)
        {
            builder.AppendLine($"{label}: <missing>");
            return;
        }

        builder.Append($"{label}: ");
        builder.Append($"name={target.name}, ");
        builder.Append($"parent={target.parent?.name ?? "<none>"}, ");
        builder.Append($"localPos={FormatVector(target.localPosition)}, ");
        builder.Append($"localEuler={FormatVector(target.localEulerAngles)}");

        if (includeWorldPose)
        {
            builder.Append($", worldPos={FormatVector(target.position)}, ");
            builder.Append($"worldEuler={FormatVector(target.eulerAngles)}");
        }

        builder.Append($", components=[{DescribeComponents(target.gameObject)}]");
        builder.AppendLine();
    }

    private void AppendSkeleton(StringBuilder builder, string label, Skeleton skeleton)
    {
        if (skeleton == null)
        {
            builder.AppendLine($"{label}: <missing>");
            return;
        }

        CoreSDK.HandMotion? handMotion = null;

        if (skeleton.skeletonData != null && skeleton.skeletonData.chains != null)
        {
            for (int i = 0; i < skeleton.skeletonData.chains.Count; i++)
            {
                Chain chain = skeleton.skeletonData.chains[i];

                if (chain != null && chain.type == CoreSDK.ChainType.Hand)
                {
                    handMotion = chain.settings.hand.handMotion;
                    break;
                }
            }
        }

        builder.Append($"{label}: ");
        builder.Append($"targetType={skeleton.skeletonData.settings.targetType}, ");
        builder.Append($"handMotion={(handMotion.HasValue ? handMotion.Value.ToString() : "<no-hand-chain>")}, ");
        builder.Append($"isLocalPlayer={skeleton.isLocalPlayer}, ");
        builder.Append($"enabled={skeleton.enabled}, ");
        builder.Append($"nodes={skeleton.skeletonData?.nodes?.Count ?? 0}, ");
        builder.Append($"chains={skeleton.skeletonData?.chains?.Count ?? 0}");
        builder.AppendLine();
    }

    private static Transform FindDescendantByName(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrWhiteSpace(targetName))
        {
            return null;
        }

        Transform[] descendants = root.GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < descendants.Length; i++)
        {
            if (descendants[i].name == targetName)
            {
                return descendants[i];
            }
        }

        return null;
    }

    private static string DescribeComponents(GameObject target)
    {
        Component[] components = target.GetComponents<Component>();
        StringBuilder builder = new StringBuilder();

        for (int i = 0; i < components.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(", ");
            }

            builder.Append(components[i] != null ? components[i].GetType().Name : "<missing>");
        }

        return builder.ToString();
    }

    private static string FormatVector(Vector3 value)
    {
        return $"({value.x:0.###}, {value.y:0.###}, {value.z:0.###})";
    }
}