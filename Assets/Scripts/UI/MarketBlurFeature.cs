using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace ToxicDepths.UI
{
    internal sealed class MarketBlurFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader blurShader;

        internal static Camera ShopCamera { get; set; }
        private Material material;
        private BlurPass pass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            material = blurShader != null ? CoreUtils.CreateEngineMaterial(blurShader) : null;
            pass = material != null ? new BlurPass(material) : null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (ShopCamera == null || pass == null) return;

            var camera = renderingData.cameraData;
            // Blur once after the world and any held-item camera have rendered, before overlay UI.
            if (camera.resolveFinalTarget && (camera.baseCamera ?? camera.camera) == ShopCamera)
                renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        private sealed class BlurPass : ScriptableRenderPass
        {
            private readonly Material material;

            internal BlurPass(Material material)
            {
                this.material = material;
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;

                var cameraTarget = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;
                var source = resources.activeColorTexture;
                var descriptor = renderGraph.GetTextureDesc(source);
                descriptor.name = "Shop blur";
                descriptor.sizeMode = TextureSizeMode.Explicit;
                descriptor.width = Mathf.Max(1, cameraTarget.width / 2);
                descriptor.height = Mathf.Max(1, cameraTarget.height / 2);
                descriptor.msaaSamples = MSAASamples.None;
                descriptor.bindTextureMS = false;
                descriptor.clearBuffer = false;
                var intermediate = renderGraph.CreateTexture(descriptor);

                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, intermediate, material, 0),
                    passName: "Shop blur horizontal");
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(intermediate, source, material, 1),
                    passName: "Shop blur vertical and dim");
            }
        }
    }
}
