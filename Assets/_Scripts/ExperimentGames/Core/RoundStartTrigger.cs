using Manus.Interaction;
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

public class RoundStartTrigger : MonoBehaviour
{
    [SerializeField] private bool isArmed;
    [SerializeField] private UnityEvent onTriggered;

    [Header("Listen To")]
    [SerializeField] private MonoBehaviour pushButton;
    [SerializeField] private TurnableObject turnableLever;
    [SerializeField] private bool autoFindTurnableLever = true;

    [Header("Lever Trigger")]
    [SerializeField] private bool triggerOnLeverPull = true;
    [SerializeField, Range(0f, 1f)] private float leverPullThresholdNormalized = 0.8f;
    [SerializeField, Range(0f, 1f)] private float leverResetThresholdNormalized = 0.55f;
    [SerializeField] private bool autoReturnLeverAfterTrigger = true;
    [SerializeField, Min(0f)] private float autoReturnDelaySeconds = 0.15f;
    [SerializeField, Min(0.01f)] private float autoReturnDurationSeconds = 0.35f;
    [SerializeField, Min(0f)] private float autoReturnWaitForReleaseTimeoutSeconds = 2f;
    [Header("Keyboard Trigger (Testing)")]
    [SerializeField] private bool triggerOnKeyPress;
    [SerializeField] private KeyCode triggerKey = KeyCode.T;

    public event Action<RoundStartTrigger> Triggered;
    public event Action<RoundStartTrigger> TriggeredWhileDisarmed;

    public bool IsArmed => isArmed;

    private bool leverStateInitialized;
    private bool leverPulledLatched;
    private FieldInfo pushButtonPressedField;
    private Delegate pushButtonPressedDelegate;
    private Coroutine leverAutoReturnRoutine;

    private static FieldInfo turnableValueField;
    private static FieldInfo turnableSteppedValueField;

    private void Update()
    {
        if (!triggerOnKeyPress || ExperimentSequenceManager.IsOperatorInputLocked)
        {
            return;
        }

        if (Input.GetKeyDown(triggerKey))
        {
            Trigger();
        }
    }

    private void OnEnable()
    {
        SubscribePushButton();

        if (triggerOnLeverPull)
        {
            TryResolveTurnableLever();
            if (turnableLever != null)
            {
                turnableLever.onValueChanged += HandleLeverValueChanged;
            }
        }
    }

    private void OnDisable()
    {
        UnsubscribePushButton();

        if (turnableLever != null)
        {
            turnableLever.onValueChanged -= HandleLeverValueChanged;
        }

        if (leverAutoReturnRoutine != null)
        {
            StopCoroutine(leverAutoReturnRoutine);
            leverAutoReturnRoutine = null;
        }

        leverStateInitialized = false;
        leverPulledLatched = false;
    }

    public void SetArmed(bool armed)
    {
        isArmed = armed;
    }

    [ContextMenu("Trigger")]
    public void Trigger()
    {
        if (ExperimentSequenceManager.IsOperatorInputLocked)
        {
            return;
        }

        if (!isArmed)
        {
            TriggeredWhileDisarmed?.Invoke(this);
            return;
        }

        onTriggered?.Invoke();
        Triggered?.Invoke(this);
    }

    [ContextMenu("Force Trigger")]
    public void ForceTrigger()
    {
        onTriggered?.Invoke();
        Triggered?.Invoke(this);
    }

    private void HandleLeverValueChanged(TurnableObject lever)
    {
        if (!triggerOnLeverPull || lever == null)
        {
            return;
        }

        float normalized = Mathf.Clamp01(lever.normalizedValue);

        if (!leverStateInitialized)
        {
            leverPulledLatched = normalized >= leverResetThresholdNormalized;
            leverStateInitialized = true;
            return;
        }

        if (!leverPulledLatched && normalized >= leverPullThresholdNormalized)
        {
            leverPulledLatched = true;
            Trigger();
            StartLeverAutoReturn(lever);
            return;
        }

        if (leverPulledLatched && normalized <= leverResetThresholdNormalized)
        {
            leverPulledLatched = false;
        }
    }

    private void StartLeverAutoReturn(TurnableObject lever)
    {
        if (!autoReturnLeverAfterTrigger || lever == null)
        {
            return;
        }

        if (leverAutoReturnRoutine != null)
        {
            StopCoroutine(leverAutoReturnRoutine);
        }

        leverAutoReturnRoutine = StartCoroutine(AutoReturnLeverRoutine(lever));
    }

    private IEnumerator AutoReturnLeverRoutine(TurnableObject lever)
    {
        if (autoReturnDelaySeconds > 0f)
        {
            yield return new WaitForSeconds(autoReturnDelaySeconds);
        }

        float waitedForRelease = 0f;
        float releaseTimeout = Mathf.Max(0f, autoReturnWaitForReleaseTimeoutSeconds);
        while (IsLeverGrabbed(lever) && waitedForRelease < releaseTimeout)
        {
            waitedForRelease += Time.deltaTime;
            yield return null;
        }

        float fromValue = ReadLeverInternalValue(lever);
        float targetValue = lever.startValue;
        if (lever.limitRotation)
        {
            targetValue = Mathf.Clamp(targetValue, lever.rotationLimits.x, lever.rotationLimits.y);
        }

        float duration = Mathf.Max(0.01f, autoReturnDurationSeconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float value = Mathf.Lerp(fromValue, targetValue, eased);
            WriteLeverInternalValue(lever, value, invokeValueChanged: true);
            elapsed += Time.deltaTime;
            yield return null;
        }

        WriteLeverInternalValue(lever, targetValue, invokeValueChanged: true);
        leverPulledLatched = false;
        leverStateInitialized = true;
        leverAutoReturnRoutine = null;
    }

    private static bool IsLeverGrabbed(TurnableObject lever)
    {
        if (lever == null)
        {
            return false;
        }

        GrabbedObject grabbed = lever.GetComponent<GrabbedObject>();
        return grabbed != null && grabbed.hands != null && grabbed.hands.Count > 0;
    }

    private static float ReadLeverInternalValue(TurnableObject lever)
    {
        if (lever == null)
        {
            return 0f;
        }

        if (TryResolveTurnablePrivateFields())
        {
            object raw = turnableValueField.GetValue(lever);
            if (raw is float value)
            {
                return value;
            }
        }

        if (lever.limitRotation)
        {
            return Mathf.Lerp(lever.rotationLimits.x, lever.rotationLimits.y, Mathf.Clamp01(lever.normalizedValue));
        }

        return lever.normalizedValue * 360f;
    }

    private static void WriteLeverInternalValue(TurnableObject lever, float value, bool invokeValueChanged)
    {
        if (lever == null)
        {
            return;
        }

        float clampedValue = value;
        if (lever.limitRotation)
        {
            clampedValue = Mathf.Clamp(clampedValue, lever.rotationLimits.x, lever.rotationLimits.y);
        }

        if (TryResolveTurnablePrivateFields())
        {
            turnableValueField.SetValue(lever, clampedValue);
            if (turnableSteppedValueField != null)
            {
                turnableSteppedValueField.SetValue(lever, clampedValue);
            }
        }

        lever.transform.localRotation = Quaternion.AngleAxis(clampedValue, lever.turnAxis);
        if (invokeValueChanged)
        {
            lever.onValueChanged?.Invoke(lever);
        }
    }

    private static bool TryResolveTurnablePrivateFields()
    {
        if (turnableValueField != null)
        {
            return true;
        }

        Type leverType = typeof(TurnableObject);
        turnableValueField = leverType.GetField("m_Value", BindingFlags.Instance | BindingFlags.NonPublic);
        turnableSteppedValueField = leverType.GetField("m_SteppedValue", BindingFlags.Instance | BindingFlags.NonPublic);
        return turnableValueField != null;
    }

    private void TryResolveTurnableLever()
    {
        if (turnableLever != null)
        {
            return;
        }

        if (!autoFindTurnableLever)
        {
            return;
        }

        turnableLever = GetComponentInChildren<TurnableObject>(true);
        if (turnableLever != null)
        {
            return;
        }

        if (transform.parent != null)
        {
            turnableLever = transform.parent.GetComponentInChildren<TurnableObject>(true);
            if (turnableLever != null)
            {
                return;
            }
        }

        TurnableObject[] levers = FindObjectsByType<TurnableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (levers.Length == 0)
        {
            return;
        }

        if (levers.Length == 1)
        {
            turnableLever = levers[0];
            return;
        }

        float bestDistanceSqr = float.PositiveInfinity;
        for (int i = 0; i < levers.Length; i++)
        {
            if (levers[i] == null)
            {
                continue;
            }

            float distanceSqr = (levers[i].transform.position - transform.position).sqrMagnitude;
            if (distanceSqr < bestDistanceSqr)
            {
                bestDistanceSqr = distanceSqr;
                turnableLever = levers[i];
            }
        }
    }

    private void OnValidate()
    {
        leverPullThresholdNormalized = Mathf.Clamp01(leverPullThresholdNormalized);
        leverResetThresholdNormalized = Mathf.Clamp01(leverResetThresholdNormalized);
        if (leverResetThresholdNormalized > leverPullThresholdNormalized)
        {
            leverResetThresholdNormalized = leverPullThresholdNormalized;
        }

        autoReturnDelaySeconds = Mathf.Max(0f, autoReturnDelaySeconds);
        autoReturnDurationSeconds = Mathf.Max(0.01f, autoReturnDurationSeconds);
        autoReturnWaitForReleaseTimeoutSeconds = Mathf.Max(0f, autoReturnWaitForReleaseTimeoutSeconds);
    }

    private void HandlePushButtonPressed(object _)
    {
        Trigger();
    }

    private void SubscribePushButton()
    {
        if (pushButton == null)
        {
            return;
        }

        pushButtonPressedField = pushButton.GetType().GetField("onPressed", BindingFlags.Instance | BindingFlags.Public);
        if (pushButtonPressedField == null || !typeof(Delegate).IsAssignableFrom(pushButtonPressedField.FieldType))
        {
            return;
        }

        MethodInfo handlerMethod = GetType().GetMethod(
            nameof(HandlePushButtonPressed),
            BindingFlags.Instance | BindingFlags.NonPublic);

        if (handlerMethod == null)
        {
            return;
        }

        pushButtonPressedDelegate = Delegate.CreateDelegate(
            pushButtonPressedField.FieldType,
            this,
            handlerMethod,
            false);

        if (pushButtonPressedDelegate == null)
        {
            return;
        }

        Delegate currentDelegate = pushButtonPressedField.GetValue(pushButton) as Delegate;
        pushButtonPressedField.SetValue(pushButton, Delegate.Combine(currentDelegate, pushButtonPressedDelegate));
    }

    private void UnsubscribePushButton()
    {
        if (pushButton == null || pushButtonPressedField == null || pushButtonPressedDelegate == null)
        {
            return;
        }

        Delegate currentDelegate = pushButtonPressedField.GetValue(pushButton) as Delegate;
        pushButtonPressedField.SetValue(pushButton, Delegate.Remove(currentDelegate, pushButtonPressedDelegate));
        pushButtonPressedDelegate = null;
        pushButtonPressedField = null;
    }
}
