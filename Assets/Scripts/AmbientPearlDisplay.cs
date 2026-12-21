using UnityEngine;
using UnityEngine.UI;

// All front projections use the same beam mesh and light material as the study page.
internal sealed class AmbientPearlDisplay : System.IDisposable
{
    private readonly GameObject root;
    private readonly Material material;
    private readonly RawImage image;
    private readonly StudyLightFan fan;
    private readonly Texture2D spot;
    private Texture2D icon;
    private PearlProgram calibration;
    private PearlProgram program;
    internal float ProgramDuration => (calibration?.Duration ?? 0) + (program?.Duration ?? 0);
    private Vector2Int viewport;
    private Vector2 center;
    private Color tint;

    internal AmbientPearlDisplay(Transform parent)
    {
        root = new GameObject("Pearl playback", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(parent, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 299;
        spot = StudyProjection.SoftSpot();
        fan = new GameObject("Light", typeof(RectTransform)).AddComponent<StudyLightFan>();
        fan.transform.SetParent(root.transform, false);
        fan.raycastTarget = false;
        fan.texture = spot;
        image = new GameObject("Content", typeof(RectTransform)).AddComponent<RawImage>();
        image.transform.SetParent(root.transform, false);
        image.raycastTarget = false;
        material = new Material(Resources.Load<Shader>("StudyPearlLight"));
        image.material = material;
        root.SetActive(false);
    }

    internal bool Load(int number, string contentTitle, bool sound, out string key)
    {
        Close();
        key = null;
        if (number <= 20)
        {
            calibration = PearlProgram.OpenNamed(PearlProgram.CalibrationTitle, number, root, sound);
            if (calibration == null) return false;
            program = PearlProgram.OpenNamed(contentTitle, number, root, sound);
            if (program == null)
            {
                calibration.Dispose();
                calibration = null;
                return false;
            }
            image.texture = calibration.Texture;
            key = program.Name;
            tint = program.Tint;
        }
        else
        {
            icon = DesktopPearlIcons.Load(number, out key);
            if (icon == null) return false;
            image.texture = icon;
            image.color = Color.white;
            tint = Color.white;
            float strongest = 0;
            foreach (Color32 pixel in icon.GetPixels32())
            {
                Color c = pixel;
                float score = c.a * (c.maxColorComponent - Mathf.Min(c.r, c.g, c.b));
                if (score <= strongest) continue;
                strongest = score;
                tint = c;
            }
        }
        viewport = Vector2Int.zero;
        return true;
    }

    internal Vector2 Draw(Camera camera, IteratorPearl pearl, Vector3 head, float age, float left)
    {
        Vector2 source = camera.WorldToScreenPoint(pearl.transform.position);
        Vector2 screen = new Vector2(Screen.width, Screen.height);
        float scale = Mathf.Min(1.2f, screen.x / 800f, screen.y / 850f);
        if (viewport.x != Screen.width || viewport.y != Screen.height)
        {
            viewport = new Vector2Int(Screen.width, Screen.height);
            center = StudyProjection.ProjectionCenter(source, camera.WorldToScreenPoint(head), scale);
        }
        if (!root.activeSelf) root.SetActive(true);
        float calibrationDuration = calibration?.Duration ?? 0f;
        if (calibration != null && age < calibrationDuration)
        {
            calibration.Update(age);
            image.texture = calibration.Texture;
            image.color = Color.white * calibration.Opacity(age);
        }
        else if (program != null)
        {
            float contentAge = Mathf.Max(0f, age - calibrationDuration);
            program.Update(contentAge);
            image.texture = program.Texture;
            image.color = Color.white * program.Opacity(contentAge);
        }
        float progress = Mathf.Clamp01(Mathf.Min(age / 0.55f, left / 0.2f));
        Vector2 size = Vector2.one * (500f * scale);
        image.rectTransform.sizeDelta = size;
        image.rectTransform.anchoredPosition = center - screen * 0.5f;
        material.SetVector("_Geometry", new Vector4(500, 500, 0, 128));
        material.SetVector("_Phase", new Vector4(progress, Mathf.Clamp01(age / 0.55f), progress, 0f));
        fan.rectTransform.anchoredPosition = source - screen * 0.5f;
        fan.Project(center - source, size, progress, null, tint);
        return camera.ScreenToWorldPoint(new Vector3(center.x, center.y, Mathf.Abs(head.z - camera.transform.position.z)));
    }

    internal void Close()
    {
        root.SetActive(false);
        image.texture = null;
        image.color = Color.white;
        calibration?.Dispose();
        calibration = null;
        program?.Dispose();
        program = null;
        if (icon != null) Object.Destroy(icon);
        icon = null;
    }

    public void Dispose()
    {
        Close();
        Object.Destroy(root);
        Object.Destroy(material);
        Object.Destroy(spot);
    }
}
