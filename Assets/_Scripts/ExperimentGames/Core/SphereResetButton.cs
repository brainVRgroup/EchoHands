using System;
using System.Reflection;
using UnityEngine;

public class SphereResetButton : MonoBehaviour
{
    [Header("Listen To")]
    [SerializeField] private MonoBehaviour pushButton;

    private FieldInfo pushButtonPressedField;
    private Delegate pushButtonPressedDelegate;

    private void OnEnable()
    {
        SubscribePushButton();
    }

    private void OnDisable()
    {
        UnsubscribePushButton();
    }

    public void ResetCurrentRoundSpheres()
    {
        if (ExperimentSequenceManager.IsOperatorInputLocked)
        {
            return;
        }

        MiniGameController[] games = FindObjectsByType<MiniGameController>(FindObjectsSortMode.None);
        for (int i = 0; i < games.Length; i++)
        {
            MiniGameController game = games[i];
            if (game != null && game.UsesResetButton(this))
            {
                game.ResetCurrentRoundSpheres();
            }
        }
    }

    [ContextMenu("Trigger")]
    public void Trigger()
    {
        ResetCurrentRoundSpheres();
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
