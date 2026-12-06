// Cartoon renderer feature for URP (Unity 6, Render Graph)
// Uses the "Custom/ToonPostProcess" shader (ToonPostProcess.shader) for color banding + ink outlines.
// Add it via: Universal Renderer Data -> Add Renderer Feature -> Toon Renderer Feature
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

public class ToonRendererFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class Settings
    {
        [Tooltip("Leave empty to auto-find Custom/ToonPostProcess. Assigning it here guarantees it's included in builds.")]
        public Shader shader;
        public RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;
        public bool showInSceneView = true;

        [Header("Color Banding")]
        [Range(2f, 12f)] public float bands = 4f;
        [Tooltip("Set to 0 if your materials already use ToonLit (avoids double banding).")]
        [Range(0f, 1f)] public float bandStrength = 1f;
        [Range(0f, 2f)] public float saturation = 1.2f;

        [Header("Outlines")]
        public Color outlineColor = new Color(0.05f, 0.03f, 0.08f, 1f);
        [Range(0.5f, 4f)] public float outlineThickness = 1.5f;
        [Range(0.001f, 0.5f)] public float depthSensitivity = 0.08f;
        [Range(0.05f, 2f)] public float normalSensitivity = 0.5f;
        [Min(0.01f)] public float outlineFadeDistance = 60f;
    }

    public Settings settings = new Settings();

    private Material material;
    private ToonPass pass;

    public override void Create()
    {
        if (settings.shader == null)
            settings.shader = Shader.Find("Custom/ToonPostProcess");

        if (settings.shader == null)
        {
            Debug.LogWarning("ToonRendererFeature: Custom/ToonPostProcess shader not found.");
            return;
        }

        material = CoreUtils.CreateEngineMaterial(settings.shader);
        pass = new ToonPass(material);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (material == null || pass == null)
            return;

        CameraType camType = renderingData.cameraData.cameraType;
        if (camType == CameraType.Preview || camType == CameraType.Reflection)
            return;
        if (camType == CameraType.SceneView && !settings.showInSceneView)
            return;

        pass.Setup(settings);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
        material = null;
    }

    // =====================================================================

    private class ToonPass : ScriptableRenderPass
    {
        private static readonly int BandsID = Shader.PropertyToID("_Bands");
        private static readonly int BandStrengthID = Shader.PropertyToID("_BandStrength");
        private static readonly int SaturationID = Shader.PropertyToID("_Saturation");
        private static readonly int OutlineColorID = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineThicknessID = Shader.PropertyToID("_OutlineThickness");
        private static readonly int DepthThresholdID = Shader.PropertyToID("_DepthThreshold");
        private static readonly int NormalThresholdID = Shader.PropertyToID("_NormalThreshold");
        private static readonly int OutlineFadeID = Shader.PropertyToID("_OutlineFadeDistance");

        private readonly Material material;

        private class PassData
        {
            public TextureHandle source;
            public Material material;
        }

        public ToonPass(Material material)
        {
            this.material = material;
            requiresIntermediateTexture = true; // we read the camera color, so it can't be the backbuffer
        }

        public void Setup(Settings s)
        {
            renderPassEvent = s.injectionPoint;

            // makes URP generate _CameraDepthTexture and _CameraNormalsTexture for the outlines
            ConfigureInput(ScriptableRenderPassInput.Color |
                           ScriptableRenderPassInput.Depth |
                           ScriptableRenderPassInput.Normal);

            material.SetFloat(BandsID, s.bands);
            material.SetFloat(BandStrengthID, s.bandStrength);
            material.SetFloat(SaturationID, s.saturation);
            material.SetColor(OutlineColorID, s.outlineColor);
            material.SetFloat(OutlineThicknessID, s.outlineThickness);
            material.SetFloat(DepthThresholdID, s.depthSensitivity);
            material.SetFloat(NormalThresholdID, s.normalSensitivity);
            material.SetFloat(OutlineFadeID, s.outlineFadeDistance);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            if (resourceData.isActiveTargetBackBuffer)
                return;

            TextureHandle source = resourceData.activeColorTexture;

            TextureDesc desc = renderGraph.GetTextureDesc(source);
            desc.name = "_ToonColorTexture";
            desc.clearBuffer = false;
            TextureHandle destination = renderGraph.CreateTexture(desc);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Toon Post Process", out PassData passData))
            {
                passData.source = source;
                passData.material = material;

                builder.UseTexture(source, AccessFlags.Read);

                if (resourceData.cameraDepthTexture.IsValid())
                    builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                if (resourceData.cameraNormalsTexture.IsValid())
                    builder.UseTexture(resourceData.cameraNormalsTexture, AccessFlags.Read);

                builder.UseAllGlobalTextures(true);
                builder.SetRenderAttachment(destination, 0, AccessFlags.Write);

                builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                {
                    Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1f, 1f, 0f, 0f), data.material, 0);
                });
            }

            // the rest of the frame (Volume post-processing, UI, etc.) now uses our toon image
            resourceData.cameraColor = destination;
        }
    }
}