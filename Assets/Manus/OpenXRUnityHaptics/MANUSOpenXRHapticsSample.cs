using static UnityEngine.XR.OpenXR.Features.Manus.MANUSOpenXRHapticsFeature;

namespace UnityEngine.XR.OpenXR.Features.Manus
{
    public class MANUSOpenXRHapticsSample : MonoBehaviour
    {
        public bool vibrate = false;

        private MANUSOpenXRHapticsFeature m_MANUSOpenXRHapticsFeature;

        private void Start()
        {
            m_MANUSOpenXRHapticsFeature = OpenXRSettings.Instance.GetFeature<MANUSOpenXRHapticsFeature>();
        }

        private void Update()
        {
            if (vibrate)
            {
                vibrate = false;

                if (m_MANUSOpenXRHapticsFeature == null || !m_MANUSOpenXRHapticsFeature.enabled)
                {
                    Debug.Log("Manus Haptic Extension feature group is not enabled, please enable it through the XR-Plug-in Management OpenXR menu in the Project Settings");
                    return;
                }

                m_MANUSOpenXRHapticsFeature.VibrateHand(-1, XrHandEXT.XR_HAND_RIGHT_EXT, new FingerAmplitudes(1, 1, 1, 1, 1));
            }
        }
    }
}