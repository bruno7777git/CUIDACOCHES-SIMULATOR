using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.Tests.EditMode.Review
{
    public class ReviewMovementTests
    {
        private const string LookSensitivityPrefKey = "cc_look_sensitivity";
        private const string InvertYPrefKey = "cc_invert_y";

        private static T GetPrivate<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"No se encontró el campo privado {fieldName}");
            return (T)field.GetValue(target);
        }

        [Test]
        public void RefreshLookPreferences_ClampsSensitivity_AndReadsInvertY()
        {
            bool hadSensitivity = PlayerPrefs.HasKey(LookSensitivityPrefKey);
            float oldSensitivity = hadSensitivity ? PlayerPrefs.GetFloat(LookSensitivityPrefKey) : 0f;
            bool hadInvert = PlayerPrefs.HasKey(InvertYPrefKey);
            int oldInvert = hadInvert ? PlayerPrefs.GetInt(InvertYPrefKey) : 0;

            var go = new GameObject("ReviewLookPrefs");
            try
            {
                go.AddComponent<CharacterController>();
                var fps = go.AddComponent<FirstPersonController>();
                MethodInfo refresh = typeof(FirstPersonController)
                    .GetMethod("RefreshLookPreferences", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(refresh);

                PlayerPrefs.SetFloat(LookSensitivityPrefKey, 0.9f);
                PlayerPrefs.SetInt(InvertYPrefKey, 1);
                refresh.Invoke(fps, null);
                Assert.AreEqual(0.30f, GetPrivate<float>(fps, "_effectiveLookSensitivity"), 0.0001f);
                Assert.IsTrue(GetPrivate<bool>(fps, "_invertY"));

                PlayerPrefs.SetFloat(LookSensitivityPrefKey, 0.01f);
                PlayerPrefs.SetInt(InvertYPrefKey, 0);
                refresh.Invoke(fps, null);
                Assert.AreEqual(0.04f, GetPrivate<float>(fps, "_effectiveLookSensitivity"), 0.0001f);
                Assert.IsFalse(GetPrivate<bool>(fps, "_invertY"));

                PlayerPrefs.SetFloat(LookSensitivityPrefKey, 0.18f);
                refresh.Invoke(fps, null);
                Assert.AreEqual(0.18f, GetPrivate<float>(fps, "_effectiveLookSensitivity"), 0.0001f);

                PlayerPrefs.DeleteKey(LookSensitivityPrefKey);
                PlayerPrefs.DeleteKey(InvertYPrefKey);
                refresh.Invoke(fps, null);
                Assert.AreEqual(0.12f, GetPrivate<float>(fps, "_effectiveLookSensitivity"), 0.0001f);
                Assert.IsFalse(GetPrivate<bool>(fps, "_invertY"));
            }
            finally
            {
                if (hadSensitivity) PlayerPrefs.SetFloat(LookSensitivityPrefKey, oldSensitivity);
                else PlayerPrefs.DeleteKey(LookSensitivityPrefKey);
                if (hadInvert) PlayerPrefs.SetInt(InvertYPrefKey, oldInvert);
                else PlayerPrefs.DeleteKey(InvertYPrefKey);
                PlayerPrefs.Save();
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UpdateCameraFeel_SmoothsHeadbobWhenStoppingSuddenly()
        {
            var go = new GameObject("ReviewHeadbob");
            var cameraRootGo = new GameObject("CameraRoot");
            try
            {
                cameraRootGo.transform.SetParent(go.transform, false);
                cameraRootGo.AddComponent<CameraShakeEffect>();
                go.AddComponent<CharacterController>();
                var fps = go.AddComponent<FirstPersonController>();
                fps.ConfigureForSetup(cameraRootGo.transform, null);
                MethodInfo updateCameraFeel = typeof(FirstPersonController)
                    .GetMethod("UpdateCameraFeel", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(updateCameraFeel);

                updateCameraFeel.Invoke(fps, new object[] { 4.6f, false, 0.2f });
                float movingY = cameraRootGo.transform.localPosition.y;
                Assert.Greater(Mathf.Abs(movingY), 0.005f);

                updateCameraFeel.Invoke(fps, new object[] { 0f, false, 0.016f });
                float stoppingY = cameraRootGo.transform.localPosition.y;
                Assert.AreNotEqual(0f, stoppingY, "Al frenar de golpe el bob no debe anularse de un frame.");
                Assert.Less(Mathf.Abs(stoppingY), Mathf.Abs(movingY));
                Assert.Greater(Mathf.Abs(stoppingY), Mathf.Abs(movingY) * 0.5f);
            }
            finally
            {
                Object.DestroyImmediate(cameraRootGo);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UpdateCameraFeel_ScalesBobFrequencyWithRealSpeed()
        {
            var slowGo = new GameObject("ReviewBobSlow");
            var fastGo = new GameObject("ReviewBobFast");
            var slowRoot = new GameObject("SlowRoot");
            var fastRoot = new GameObject("FastRoot");
            try
            {
                slowRoot.transform.SetParent(slowGo.transform, false);
                slowRoot.AddComponent<CameraShakeEffect>();
                slowGo.AddComponent<CharacterController>();
                var slowFps = slowGo.AddComponent<FirstPersonController>();
                slowFps.ConfigureForSetup(slowRoot.transform, null);

                fastRoot.transform.SetParent(fastGo.transform, false);
                fastRoot.AddComponent<CameraShakeEffect>();
                fastGo.AddComponent<CharacterController>();
                var fastFps = fastGo.AddComponent<FirstPersonController>();
                fastFps.ConfigureForSetup(fastRoot.transform, null);

                MethodInfo updateCameraFeel = typeof(FirstPersonController)
                    .GetMethod("UpdateCameraFeel", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(updateCameraFeel);

                updateCameraFeel.Invoke(slowFps, new object[] { 2.3f, false, 0.1f });
                updateCameraFeel.Invoke(fastFps, new object[] { 4.6f, false, 0.1f });

                float slowPhase = GetPrivate<float>(slowFps, "_bobPhase");
                float fastPhase = GetPrivate<float>(fastFps, "_bobPhase");
                Assert.AreEqual(0.46f, slowPhase, 0.02f);
                Assert.AreEqual(0.92f, fastPhase, 0.02f);
            }
            finally
            {
                Object.DestroyImmediate(slowRoot);
                Object.DestroyImmediate(fastRoot);
                Object.DestroyImmediate(slowGo);
                Object.DestroyImmediate(fastGo);
            }
        }
    }
}
