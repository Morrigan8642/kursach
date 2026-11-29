using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace AlienDefenseMR
{
    /// <summary>
    /// Ensures Meta Quest 3 Passthrough, transparent camera clear color, Scene permission,
    /// ARPlaneManager (Horizontal + Vertical), and ARRaycastManager are all active on startup.
    /// </summary>
    public class MRPassthroughBootstrap : MonoBehaviour
    {
        const string MetaScenePermission = "com.oculus.permission.USE_SCENE";

        IEnumerator Start()
        {
            ConfigureCameraForPassthrough();

#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(MetaScenePermission))
            {
                Permission.RequestUserPermission(MetaScenePermission);
                // Give the OS dialog a moment before initializing plane manager
                yield return new WaitForSeconds(0.5f);
            }
#endif

            EnableARSubsystems();

            // Re-apply camera alpha after XR initializes in case any rig script resets it
            yield return new WaitForSeconds(0.4f);
            ConfigureCameraForPassthrough();
        }

        void ConfigureCameraForPassthrough()
        {
            RenderSettings.skybox = null;

            Camera cam = Camera.main;
            if (cam == null)
                cam = FindAnyObjectByType<Camera>();

            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f); // Alpha = 0 is mandatory for Quest 3 Passthrough!
                cam.allowHDR = false;

                var urpData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (urpData != null)
                {
                    urpData.renderPostProcessing = false;
                }

                var arCamMgr = cam.GetComponent<ARCameraManager>();
                if (arCamMgr != null) arCamMgr.enabled = true;

                var arCamBg = cam.GetComponent<ARCameraBackground>();
                if (arCamBg != null) arCamBg.enabled = true;
            }
        }

        void EnableARSubsystems()
        {
            var arSession = FindAnyObjectByType<ARSession>(FindObjectsInactive.Include);
            if (arSession != null)
            {
                arSession.gameObject.SetActive(true);
                arSession.enabled = true;
            }

            var planeMgr = FindAnyObjectByType<ARPlaneManager>(FindObjectsInactive.Include);
            if (planeMgr != null)
            {
                planeMgr.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
                planeMgr.enabled = true;
                planeMgr.SetTrackablesActive(true);
            }

            var raycastMgr = FindAnyObjectByType<ARRaycastManager>(FindObjectsInactive.Include);
            if (raycastMgr == null)
            {
                var origin = FindAnyObjectByType<XROrigin>();
                if (origin != null)
                    raycastMgr = origin.gameObject.AddComponent<ARRaycastManager>();
            }
            if (raycastMgr != null)
                raycastMgr.enabled = true;

            // Also notify MR Template's ARFeatureController if present so it doesn't turn them off
            var featureController = FindAnyObjectByType<UnityEngine.XR.Templates.MR.ARFeatureController>();
            if (featureController != null)
            {
                featureController.TogglePassthrough(true);
                featureController.TogglePlanes(true);
                featureController.TogglePlaneVisualization(true);
            }
        }
    }
}
