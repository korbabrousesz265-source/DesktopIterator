using System;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class ShowMediaProjection : IDisposable
{
    private static readonly int SceneTexture = Shader.PropertyToID("_ShowMediaScene");
    private static readonly int Opacity = Shader.PropertyToID("_Opacity");
    private const CameraEvent Stage = CameraEvent.AfterForwardAlpha;
    private readonly Camera camera;
    private readonly Material material;
    private readonly Mesh quad;
    private readonly CommandBuffer commands = new CommandBuffer { name = "SS_AI ProjectedImage" };
    private RenderTexture scene;
    private RenderTexture pointerResult;
    private Texture2D pointerReadback;
    private bool attached;

    internal ShowMediaProjection(Camera camera, Vector2 roomSize, bool premultiplied = false)
    {
        this.camera = camera;
        material = new Material(Resources.Load<Shader>("NativeShowMedia/ImageProjection"));
        material.SetTexture("_LevelTex", Resources.Load<Texture2D>("NativeShowMedia/ss_ai_1"));
        material.SetVector("_RoomSize", roomSize);
        material.SetFloat("_Premultiplied", premultiplied ? 1f : 0f);
        quad = new Mesh
        {
            name = "ProjectedImage quad",
            vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f),
                new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) },
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
    }

    internal void Draw(Texture image, Matrix4x4 transform, float opacity)
    {
        commands.Clear();
        if (opacity <= 0f || camera.pixelWidth <= 0 || camera.pixelHeight <= 0)
            return;
        if (scene == null || scene.width != camera.pixelWidth || scene.height != camera.pixelHeight)
        {
            UnityEngine.Object.Destroy(scene);
            scene = new RenderTexture(camera.pixelWidth, camera.pixelHeight, 0, RenderTextureFormat.ARGB32)
            {
                name = "ShowMedia foreground input",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            material.SetTexture(SceneTexture, scene);
        }

        material.mainTexture = image;
        material.SetFloat(Opacity, opacity);
        commands.Blit(BuiltinRenderTextureType.CameraTarget, scene);
        commands.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
        commands.DrawMesh(quad, transform, material, 0, 0);
        if (!attached)
        {
            camera.AddCommandBuffer(Stage, commands);
            attached = true;
        }
    }

    internal bool ProjectPointer(Vector2 screen, out Vector2 offset)
    {
        offset = Vector2.zero;
        if (!attached || scene == null || !scene.IsCreated())
            return false;
        if (pointerResult == null)
        {
            pointerResult = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            pointerReadback = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
        }

        Vector3 viewport = camera.ScreenToViewportPoint(screen);
        material.SetVector("_PointerViewport", viewport);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(null, pointerResult, material, 1);
        RenderTexture.active = pointerResult;
        pointerReadback.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
        RenderTexture.active = previous;
        Color hit = pointerReadback.GetPixel(0, 0);
        offset = new Vector2(hit.r, hit.g);
        return hit.b > 0.5f;
    }

    internal void Hide()
    {
        if (attached && camera != null)
            camera.RemoveCommandBuffer(Stage, commands);
        attached = false;
        commands.Clear();
        UnityEngine.Object.Destroy(scene);
        scene = null;
    }

    public void Dispose()
    {
        Hide();
        commands.Release();
        UnityEngine.Object.Destroy(material);
        UnityEngine.Object.Destroy(quad);
        UnityEngine.Object.Destroy(pointerResult);
        UnityEngine.Object.Destroy(pointerReadback);
    }
}
