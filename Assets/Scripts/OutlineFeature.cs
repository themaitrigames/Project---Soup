using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Draws thin ink lines around objects whose material has the "OutlineMask" pass switched on.
/// Those objects are first drawn into a mask, then lines are added where the mask has an edge.
/// The item the player looks at gets a solid line around it in the same way.
/// </summary>
public class OutlineFeature : ScriptableRendererFeature
{
    [SerializeField] Shader shader;
    [SerializeField] Color color = new Color(0.24f, 0.17f, 0.22f);
    [Tooltip("Line width in pixels on a screen 1080 pixels high.")]
    [SerializeField, Range(0.5f, 4f)] float width = 1.2f;
    [Tooltip("Lines start to fade at the first distance and are gone at the second, in metres.")]
    [SerializeField] Vector2 fade = new Vector2(18f, 60f);

    [Header("The item the player looks at")]
    [SerializeField] Color hoverColor = Color.white;
    [Tooltip("Line width in pixels on a screen 1080 pixels high.")]
    [SerializeField, Range(1f, 10f)] float hoverWidth = 4f;

    /// <summary>The item to draw a solid line around, or null.</summary>
    public static Transform Hovered { get; set; }

    static class Ids
    {
        public static readonly int color = Shader.PropertyToID("_OutlineColor"), settings = Shader.PropertyToID("_OutlineSettings"), hoverColor = Shader.PropertyToID("_HoverColor"), hoverWidth = Shader.PropertyToID("_HoverWidth");
    }

    Material material;
    OutlinePass pass;

    public override void Create()
    {
        pass = new OutlinePass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        CameraType type = renderingData.cameraData.cameraType;
        if (shader == null || type == CameraType.Preview || type == CameraType.Reflection) return;
        if (material == null) material = CoreUtils.CreateEngineMaterial(shader);
        material.SetColor(Ids.color, color);
        material.SetVector(Ids.settings, new Vector4(width, fade.x, fade.y, 0f));
        material.SetColor(Ids.hoverColor, hoverColor);
        material.SetFloat(Ids.hoverWidth, hoverWidth);
        pass.material = material;
        pass.hovered = type == CameraType.Game && Hovered != null ? Hovered : null;
        pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
        material = null;
    }

    class OutlinePass : ScriptableRenderPass
    {
        public Material material;
        public Transform hovered;
        readonly List<MeshFilter> shapes = new List<MeshFilter>();

        class HoverData
        {
            public List<MeshFilter> shapes;
            public Material material;
        }

        class MaskData
        {
            public RendererListHandle objects;
        }

        class LineData
        {
            public TextureHandle mask;
            public Material material;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            var rendering = frame.Get<UniversalRenderingData>();
            var camera = frame.Get<UniversalCameraData>();
            var lights = frame.Get<UniversalLightData>();

            TextureDesc size = graph.GetTextureDesc(resources.activeColorTexture);
            size.name = "Outline Mask";
            size.colorFormat = GraphicsFormat.R8G8B8A8_UNorm;
            size.clearBuffer = true;
            size.clearColor = Color.clear;
            size.filterMode = FilterMode.Point;
            TextureHandle mask = graph.CreateTexture(size);

            using (var builder = graph.AddRasterRenderPass<MaskData>("Outline Mask", out var data))
            {
                DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(new ShaderTagId("OutlineMask"), rendering, camera, lights, SortingCriteria.CommonOpaque);
                var filtering = new FilteringSettings(RenderQueueRange.opaque);
                data.objects = graph.CreateRendererList(new RendererListParams(rendering.cullResults, drawing, filtering));
                builder.UseRendererList(data.objects);
                builder.SetRenderAttachment(mask, 0);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.SetRenderFunc(static (MaskData d, RasterGraphContext context) => context.cmd.DrawRendererList(d.objects));
            }

            using (var builder = graph.AddRasterRenderPass<LineData>("Outline Lines", out var data))
            {
                data.mask = mask;
                data.material = material;
                builder.UseTexture(mask);
                builder.UseAllGlobalTextures(true); // For the scene depth.
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (LineData d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, d.mask, new Vector4(1f, 1f, 0f, 0f), d.material, 0));
            }

            if (hovered != null) AddHover(graph, resources, size);
        }

        // The whole item goes into a mask of its own, then a line is drawn just outside of it.
        void AddHover(RenderGraph graph, UniversalResourceData resources, TextureDesc size)
        {
            hovered.GetComponentsInChildren(shapes);
            shapes.RemoveAll(static shape => shape.sharedMesh == null || shape.TryGetComponent(out MeshRenderer drawn) && !drawn.enabled);

            size.name = "Hover Mask";
            size.colorFormat = GraphicsFormat.R16_SFloat;
            TextureHandle mask = graph.CreateTexture(size);

            using (var builder = graph.AddRasterRenderPass<HoverData>("Hover Mask", out var data))
            {
                data.shapes = shapes;
                data.material = material;
                builder.SetRenderAttachment(mask, 0);
                builder.SetRenderFunc(static (HoverData d, RasterGraphContext context) =>
                {
                    foreach (MeshFilter shape in d.shapes)
                        for (int part = 0; part < shape.sharedMesh.subMeshCount; part++)
                            context.cmd.DrawMesh(shape.sharedMesh, shape.transform.localToWorldMatrix, d.material, part, 1);
                });
            }

            using (var builder = graph.AddRasterRenderPass<LineData>("Hover Line", out var data))
            {
                data.mask = mask;
                data.material = material;
                builder.UseTexture(mask);
                builder.UseAllGlobalTextures(true); // For the scene depth.
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (LineData d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, d.mask, new Vector4(1f, 1f, 0f, 0f), d.material, 2));
            }
        }
    }
}
