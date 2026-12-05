using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TappyTale
{
    [InitializeOnLoad]
    internal static class CameraDefaults
    {
        static CameraDefaults()
        {
            ObjectFactory.componentWasAdded += OnComponentAdded;
        }

        private static void OnComponentAdded(Component component)
        {
            if (!(component is Camera camera) || camera.cameraType != CameraType.Game ||
                !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
                return;

            if (!camera.TryGetComponent(out UniversalAdditionalCameraData data))
                data = Undo.AddComponent<UniversalAdditionalCameraData>(camera.gameObject);

            Undo.RecordObject(data, "Enable camera post-processing");
            data.renderPostProcessing = true;
        }
    }
}
