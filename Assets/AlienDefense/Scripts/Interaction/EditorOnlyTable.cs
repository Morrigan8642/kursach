using UnityEngine;
using UnityEngine.XR;

namespace AlienDefenseMR
{
    /// <summary>
    /// Keeps a fallback test table active when running in the Unity Editor without a headset,
    /// and automatically hides it on Meta Quest 3 so real-world Passthrough tables are used instead.
    /// </summary>
    public class EditorOnlyTable : MonoBehaviour
    {
        [SerializeField] bool hideWhenXRActive = true;

        void Start()
        {
            if (hideWhenXRActive && XRSettings.isDeviceActive)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
