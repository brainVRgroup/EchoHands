using System.Runtime.InteropServices;
using System;
using UnityEngine.XR.OpenXR.NativeTypes;
#if UNITY_EDITOR
using UnityEditor.XR.OpenXR.Features;
#endif

namespace UnityEngine.XR.OpenXR.Features.Manus
{
#if UNITY_EDITOR
    [OpenXRFeature(UiName = "MANUS Haptics Extension",
        Company = "MANUS",
        Desc = "Subsystem to enable haptics for MANUS gloves.",
        Version = "1.0.0",
        OpenxrExtensionStrings = "",
        FeatureId = "com.manus.openxr.feature.haptics",
        DocumentationLink = "https://docs.manus-meta.com/latest/Plugins/OpenXR/")]
#endif
    public class MANUSOpenXRHapticsFeature : OpenXRFeature
    {
        //Required for older versions of Unity in which OpenXR does not expose this
        enum XrResult
        {
            Success = 0,
            TimeoutExpored = 1,
            LossPending = 3,
            EventUnavailable = 4,
            SpaceBoundsUnavailable = 7,
            SessionNotFocused = 8,
            FrameDiscarded = 9,
            ValidationFailure = -1,
            RuntimeFailure = -2,
            OutOfMemory = -3,
            ApiVersionUnsupported = -4,
            InitializationFailed = -6,
            FunctionUnsupported = -7,
            FeatureUnsupported = -8,
            ExtensionNotPresent = -9,
            LimitReached = -10,
            SizeInsufficient = -11,
            HandleInvalid = -12,
            InstanceLOst = -13,
            SessionRunning = -14,
            SessionNotRunning = -16,
            SessionLost = -17,
            SystemInvalid = -18,
            PathInvalid = -19,
            PathCountExceeded = -20,
            PathFormatInvalid = -21,
            PathUnsupported = -22,
            LayerInvalid = -23,
            LayerLimitExceeded = -24,
            SpwachainRectInvalid = -25,
            SwapchainFormatUnsupported = -26,
            ActionTypeMismatch = -27,
            SessionNotReady = -28,
            SessionNotStopping = -29,
            TimeInvalid = -30,
            ReferenceSpaceUnsupported = -31,
            FileAccessError = -32,
            FileContentsInvalid = -33,
            FormFactorUnsupported = -34,
            FormFactorUnavailable = -35,
            ApiLayerNotPresent = -36,
            CallOrderInvalid = -37,
            GraphicsDeviceInvalid = -38,
            PoseInvalid = -39,
            IndexOutOfRange = -40,
            ViewConfigurationTypeUnsupported = -41,
            EnvironmentBlendModeUnsupported = -42,
            NameDuplicated = -44,
            NameInvalid = -45,
            ActionsetNotAttached = -46,
            ActionsetsAlreadyAttached = -47,
            LocalizedNameDuplicated = -48,
            LocalizedNameInvalid = -49,
            AndroidThreadSettingsIdInvalidKHR = -1000003000,
            AndroidThreadSettingsdFailureKHR = -1000003001,
            CreateSpatialAnchorFailedMSFT = -1000039001,
            SecondaryViewConfigurationTypeNotEnabledMSFT = -1000053000,
            MaxResult = int.MaxValue
        }

        public enum XrHandEXT
        {
            XR_HAND_LEFT_EXT = 1,
            XR_HAND_RIGHT_EXT = 2,
        }

        public struct FingerAmplitudes
        {
            public float thumb;
            public float index;
            public float middle;
            public float ring;
            public float pinky;

            public FingerAmplitudes(float p_Thumb, float p_Index, float p_Middle, float p_Ring, float p_Pinky)
            {
                thumb = p_Thumb;
                index = p_Index;
                middle = p_Middle;
                ring = p_Ring;
                pinky = p_Pinky;
            }
        }

        private ulong m_XrInstance = 0;
        private ulong m_XrSession = 0;

        public void VibrateHand(long p_Duration, XrHandEXT p_Side, FingerAmplitudes p_Amplitudes)
        {
            if (m_XrSession == 0 || m_XrSession == 0)
            {
                return;
            }

            XrResult t_Result = ApplyHapticFeedbackMANUS(m_XrInstance, m_XrSession, p_Duration, p_Side, new float[5] { p_Amplitudes.thumb, p_Amplitudes.index, p_Amplitudes.middle, p_Amplitudes.ring, p_Amplitudes.pinky });
            if(t_Result != XrResult.Success)
            {
                Debug.Log(t_Result);
            }
        }

        protected override IntPtr HookGetInstanceProcAddr(IntPtr p_Func)
        {
            SetGetInstanceProcAddr(p_Func);
            return base.HookGetInstanceProcAddr(p_Func);
        }

        protected override bool OnInstanceCreate(ulong xrInstance)
        {
            m_XrInstance = xrInstance;
            return true;
        }

        protected override void OnSessionBegin(ulong xrSession)
        {
            m_XrSession = xrSession;
        }

        private const string ExtLib = "UnityOpenXRHapticsFeaturePlugin";
        [DllImport(ExtLib, EntryPoint = "SetXrGetInstanceProcAddr")]
        private static extern void SetGetInstanceProcAddr(IntPtr p_Func);
        [DllImport(ExtLib, EntryPoint = "ApplyHapticFeedbackMANUS")]
        private static extern XrResult ApplyHapticFeedbackMANUS(ulong p_Instance, ulong p_Session, Int64 p_Duration, XrHandEXT p_Side, float[] p_Amplitudes);
    }
}