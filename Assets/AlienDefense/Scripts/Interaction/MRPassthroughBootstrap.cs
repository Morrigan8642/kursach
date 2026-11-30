using System.Collections;
using System.Collections.Generic;
using Unity.XR.CompositionLayers;
using Unity.XR.CompositionLayers.Layers;
using Unity.XR.CompositionLayers.Services;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace AlienDefenseMR
{
    /// <summary>
    /// Guarantees Meta Quest 3 Passthrough, transparent camera clear color (alpha = 0),
    /// CompositionLayer Premultiply blend, Scene permission, ARPlaneManager (Horizontal + Vertical),
    /// and ARRaycastManager are all active and properly initialized after OpenXR starts.
    /// </summary>
    public class MRPassthroughBootstrap : MonoBehaviour
    {
        const string MetaScenePermission = "com.oculus.permission.USE_SCENE";

        public static string DiagnosticSummary { get; private set; } = "MR: инициализация...";

        void Awake()
        {
            ConfigureAllCamerasForPassthrough();
        }

        IEnumerator Start()
        {
            ConfigureAllCamerasForPassthrough();

#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(MetaScenePermission))
            {
                Permission.RequestUserPermission(MetaScenePermission);
                float wait = 0f;
                while (!Permission.HasUserAuthorizedPermission(MetaScenePermission) && wait < 12f)
                {
                    yield return new WaitForSeconds(0.25f);
                    wait += 0.25f;
                }
            }
#endif

            // Wait briefly for OpenXR & OpenXRLayerProvider to finish starting
            yield return new WaitForSeconds(0.35f);

            EnableARSubsystems();

            // Force-cycle ARCameraManager OFF -> ON so MetaOpenXRCameraSubsystem.Start()
            // is guaranteed to create the Passthrough CompositionLayer AFTER OpenXRLayerProvider is ready!
            var arCamMgr = FindAnyObjectByType<ARCameraManager>(FindObjectsInactive.Include);
            if (arCamMgr != null)
            {
                arCamMgr.enabled = false;
                yield return null;
                arCamMgr.enabled = true;
            }

            yield return new WaitForSeconds(0.25f);
            ConfigureAllCamerasForPassthrough();
            EnsureDefaultLayerPremultiply();
            UpdateDiagnostics();
        }

        void ConfigureAllCamerasForPassthrough()
        {
            RenderSettings.skybox = null;

            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cam == null) continue;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.allowHDR = false;

                var urpData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (urpData != null)
                {
                    urpData.renderPostProcessing = false;
                }
            }
        }

        void EnsureDefaultLayerPremultiply()
        {
            var mgr = CompositionLayerManager.Instance;
            if (mgr == null || mgr.CompositionLayers == null) return;

            foreach (var layer in mgr.CompositionLayers)
            {
                if (layer != null && layer.LayerData is DefaultLayerData)
                {
                    layer.LayerData.BlendType = BlendType.Premultiply;
                }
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

            var bboxMgr = FindAnyObjectByType<ARBoundingBoxManager>(FindObjectsInactive.Include);
            if (bboxMgr != null)
            {
                bboxMgr.enabled = true;
                bboxMgr.SetTrackablesActive(true);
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

            var anchorMgr = FindAnyObjectByType<ARAnchorManager>(FindObjectsInactive.Include);
            if (anchorMgr == null)
            {
                var origin = FindAnyObjectByType<XROrigin>();
                if (origin != null)
                    anchorMgr = origin.gameObject.AddComponent<ARAnchorManager>();
            }
            if (anchorMgr != null)
                anchorMgr.enabled = true;

            var featureController = FindAnyObjectByType<UnityEngine.XR.Templates.MR.ARFeatureController>();
            if (featureController != null)
            {
                featureController.TogglePlanes(true);
                featureController.TogglePlaneVisualization(false);
                featureController.ToggleBoundingBoxes(true);
                featureController.ToggleBoundingBoxVisualization(false);
            }
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                EnableARSubsystems();
                ConfigureAllCamerasForPassthrough();
            }
        }

        void UpdateDiagnostics()
        {
            var camSubs = new List<XRCameraSubsystem>();
            SubsystemManager.GetSubsystems(camSubs);
            bool camRunning = camSubs.Count > 0 && camSubs[0].running;

            var planeMgr = FindAnyObjectByType<ARPlaneManager>();
            int planeCount = planeMgr != null ? planeMgr.trackables.count : -1;

            int layerCount = CompositionLayerManager.Instance != null && CompositionLayerManager.Instance.CompositionLayers != null
                ? CompositionLayerManager.Instance.CompositionLayers.Count
                : 0;

            DiagnosticSummary = $"XR:{XRSettings.loadedDeviceName} | PT:{(camRunning ? "ON" : "OFF")} | Layers:{layerCount} | Planes:{planeCount}";
            Debug.Log("[MRPassthroughBootstrap] " + DiagnosticSummary);
        }
    }
}
