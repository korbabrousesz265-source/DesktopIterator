using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

// Format reader for user-provided PearlContent scripts and their associated media.
internal sealed class PearlProgram : IDisposable
{
    private string folder;
    private bool installed;
    internal float Duration => ticks / 40f;
    internal float Opacity(float age)
    {
        float tick = Mathf.Clamp(age * 40f, 0f, ticks);
        return Mathf.InverseLerp(0f, fadeTicks, tick) *
            Mathf.InverseLerp(ticks, ticks - fadeTicks, tick);
    }
    internal bool NoGlow => noGlow;
    internal string ProjectionShader => projectionShader;
    internal static string TitleFor(int number, int visit = 0)
    {
        string[] titles = WatcherLibrary.PearlTitles;
        if (titles.Length == 0) return null;
        long index = ((long)number - 9 + visit) % titles.Length;
        if (index < 0) index += titles.Length;
        return titles[(int)index];
    }
    internal static string CalibrationTitle => "calibration_sequence";
    internal static bool Exists(int number) =>
        TitleFor(number) is string title && WatcherLibrary.Script(CalibrationTitle) != null &&
        WatcherLibrary.Script(title) != null;
    internal static bool Available => WatcherLibrary.Script(CalibrationTitle) != null &&
        Array.Exists(WatcherLibrary.PearlTitles, title => WatcherLibrary.Script(title) != null);
    internal string Name { get; private set; }
    internal RenderTexture Texture { get; private set; }
    internal Color Tint { get; private set; } = Color.white;
    private readonly List<Layer> layers = new List<Layer>();
    private readonly Dictionary<string, Texture2D> images = new Dictionary<string, Texture2D>();
    private readonly List<AudioClip> clips = new List<AudioClip>();
    private int ticks;
    private int seed;
    private float randomOffset;
    private int lastTick = -1;
    private float timeScale = 1;
    private float scale = 1;
    private float fadeTicks = 20f;
    private bool opaque;
    private bool noGlow;
    private string projectionShader = "PearlReaderProjection";
    private Material paint;
    private Material glyphPaint;
    private Texture2D glyphAtlas;

    private sealed class Layer
    {
        internal Texture2D image;
        internal AudioSource audio;
        internal float[] samples;
        internal int columns = 1, rows = 1, frames = 1;
        internal readonly List<(string name, float[] values)> commands = new List<(string, float[])>();
        internal bool played;
        internal AudioClip wave;
        internal float gain = 1;
        internal bool divider;
        internal bool dialog;
        internal string shader;
        internal int textWidth, textHeight;
        internal int[] glyphs;
        internal Mesh textMesh;
    }

    internal static PearlProgram Open(int number, GameObject root, bool sound)
        => OpenNamed(TitleFor(number), number, root, sound);

    internal static PearlProgram OpenNamed(string title, int number, GameObject root, bool sound)
    {
        if (string.IsNullOrEmpty(title)) return null;
        var program = new PearlProgram { Name = title, seed = 12842 + number };
        Random.State saved = Random.state;
        Random.InitState(program.seed);
        program.randomOffset = Random.value;
        Random.value.ToString();
        Random.state = saved;
        try
        {
            program.Read(root, sound);
            return program;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is FormatException || error is OverflowException || error is ArgumentException ||
            error is InvalidDataException || error is IndexOutOfRangeException || error is UnityException)
        {
            Debug.LogWarning("Pearl playback skipped " + program.Name + " — " + error.Message);
            program.Dispose();
            return null;
        }
    }

    private static float[] Numbers(string line)
    {
        return Array.ConvertAll(line.Split(','), value => float.Parse(value.Trim(), CultureInfo.InvariantCulture));
    }

    private string AssetPath(string name, string extension)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
            throw new InvalidDataException("Invalid media name");
        return Path.Combine(installed && extension == ".png" ? Path.Combine(folder, "..", "pearlslides") : folder, name + extension);
    }

    private Texture2D Image(string name)
    {
        if (installed && (name == "Futile_White" || name == "listDivider")) return Texture2D.whiteTexture;
        if (installed && name == "EndGameCircle") return Resources.Load<Texture2D>("IteratorArm/Circle20");
        if (installed && name == "FaceA0") return Resources.Load<Texture2D>("Watcher/FaceA0");
        if (images.TryGetValue(name, out Texture2D found)) return found;
        byte[] bytes = File.ReadAllBytes(AssetPath(name, ".png"));
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
        images.Add(name, texture);
        if (!texture.LoadImage(bytes)) throw new InvalidDataException(name);
        return texture;
    }

    private void Read(GameObject root, bool sound)
    {
        string path = WatcherLibrary.Script(Name);
        if (path == null) throw new FileNotFoundException(Name);
        folder = Path.GetDirectoryName(path);
        installed = Path.GetFileName(folder).Equals("pearls", StringComparison.OrdinalIgnoreCase);
        string[] lines = File.ReadAllLines(path);
        float[] header = Numbers(lines[0]);
        ticks = (int)header[2];
        timeScale = header.Length > 3 ? header[3] : 1;
        if (Array.Exists(header, x => float.IsInfinity(x) || float.IsNaN(x)) ||
            ticks <= 0 || timeScale <= 0 || header[0] < 1 || header[1] < 1 ||
            header[0] > 2048 || header[1] > 2048) throw new InvalidDataException("Invalid page size or duration");
        Texture = new RenderTexture((int)header[0], (int)header[1], 0)
            { useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp };
        Texture.Create();
        paint = new Material(Shader.Find("Hidden/Internal-Colored"));
        paint.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        paint.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        paint.SetInt("_Cull", 0);
        paint.SetInt("_ZWrite", 0);
        Layer layer = null;
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            if (line == "|") { layer = null; continue; }
            string[] pair = line.Split(new[] { ':' }, 2);
            string command = pair[0].Trim().ToLowerInvariant();
            string value = pair.Length > 1 ? pair[1].Trim() : "";
            if (command == "opaque") { opaque = true; projectionShader = "PearlReaderProjectionOpaque"; continue; }
            if (command == "globalscale")
            {
                scale = Numbers(value)[0];
                if (!(scale > 0f) || float.IsInfinity(scale)) throw new InvalidDataException(command);
                continue;
            }
            if (command == "holdpoint") continue;
            if (layer == null)
            {
                if (command == "container") continue; // Desktop projections use the overlay canvas.
                if (command == "shader") { projectionShader = value; continue; }
                if (command == "debug" || command == "dbg")
                {
                    noGlow = true;
                    projectionShader = "PearlReaderProjectionDebug";
                    continue;
                }
                if (command == "noglow") { noGlow = true; continue; }
                if (command == "fadetime")
                {
                    fadeTicks = Mathf.Clamp(Numbers(value)[0] * 40f, 1f, ticks * 0.5f);
                    continue;
                }
                layer = new Layer();
                layers.Add(layer);
                string[] parts = value.Split(',');
                switch (command)
                {
                    case "img": case "image": case "atlas":
                        layer.image = Image(parts[0].Trim());
                        layer.divider = installed && parts[0].Trim() == "listDivider";
                        if (command == "atlas")
                        {
                            layer.columns = int.Parse(parts[1]);
                            layer.rows = int.Parse(parts[2]);
                            layer.frames = int.Parse(parts[3]);
                            if (layer.columns < 1 || layer.rows < 1 || layer.frames < 1 ||
                                layer.frames > layer.columns * layer.rows) throw new InvalidDataException(value);
                        }
                        break;
                    case "text": case "txt":
                        if (installed)
                            BuildText(layer, value);
                        else
                            layer.image = Image("text_" + value.Replace(',', '_').Replace(" ", ""));
                        break;
                    case "snd": case "sound": case "sndvis": case "soundvisual":
                        ReadSound(layer, parts[0].Trim(), root, sound,
                            command == "sndvis" || command == "soundvisual");
                        break;
                    case "convo": case "conversation": case "dialog":
                        // Original dialogue elements are intentionally not routed into the desktop pet dialogue system.
                        layer.dialog = true;
                        break;
                    default: throw new InvalidDataException(command);
                }
                continue;
            }
            switch (command)
            {
                case "rect": case "fit": case "rgb": case "hsv": case "oscrgb": case "oschsv":
                case "rgbblink": case "blinkrgb": case "hsvblink": case "blinkhsv":
                case "alpha": case "level": case "vol": case "volume": case "fadein": case "fadeout":
                case "move": case "pos": case "size": case "scale": case "rot": case "rotate":
                case "osc": case "oscsize": case "oscscale": case "oscrot": case "spin": case "blink":
                case "play": case "loop": case "rndmove": case "randmove": case "rndrot": case "randrot":
                case "rndzoom": case "randzoom": case "rndscale": case "randscale": case "rndsize": case "randsize":
                    break;
                case "shader": layer.shader = value; continue;
                default:
                    throw new InvalidDataException(command);
            }
            float[] numbers = Numbers(value);
            Validate(command, numbers);
            layer.commands.Add((command, numbers));
            if (command == "rgb" || command == "hsv")
                Tint = command == "hsv"
                    ? Color.HSVToRGB(numbers[0], numbers[1], numbers[2])
                    : new Color(numbers[0], numbers[1], numbers[2]);
        }
        if (layers.Count == 0) throw new InvalidDataException("Empty program");
        int glyphQuads = 0;
        foreach (Layer item in layers)
            if (item.glyphs != null) glyphQuads += item.textMesh.vertexCount / 4;
        Debug.Log($"Pearl playback {Name}, {layers.Count} layers, {glyphQuads} original glyphs, {ticks} ticks, installed={installed}");
    }

    private void BuildText(Layer layer, string value)
    {
        float[] data = Numbers(value);
        int nx = layer.textWidth = (int)data[0];
        int ny = layer.textHeight = (int)data[1];
        int font = data.Length > 2 ? (int)data[2] : 0;
        int textSeed = seed + (data.Length > 3 ? (int)data[3] : 0);
        if (nx < 1 || ny < 1 || nx > 64 || ny > 64)
            throw new InvalidDataException(value);
        glyphAtlas ??= Resources.Load<Texture2D>("Watcher/glyphs");
        if (glyphAtlas == null) throw new InvalidDataException("Original Watcher glyph atlas is missing");
        glyphAtlas.filterMode = FilterMode.Point;

        var saved = Random.state;
        try
        {
            Random.InitState(textSeed);
            layer.glyphs = new int[nx * ny];
            for (int i = 0; i < layer.glyphs.Length; i++)
                layer.glyphs[i] = font > 0 ? Random.Range(26, 47) : Random.Range(0, 14);

            Random.InitState(textSeed);
            int consecutive = 0;
            for (int i = 0; i < layer.glyphs.Length; i++)
            {
                if (Random.value > 1f - 0.03f * consecutive)
                {
                    layer.glyphs[i] = -1;
                    consecutive = 0;
                }
                else consecutive++;
            }
        }
        finally { Random.state = saved; }

        var vertices = new List<Vector3>(layer.glyphs.Length * 4);
        var uv = new List<Vector2>(layer.glyphs.Length * 4);
        var triangles = new List<int>(layer.glyphs.Length * 6);
        for (int glyphIndex = 0; glyphIndex < layer.glyphs.Length; glyphIndex++)
        {
            int glyph = layer.glyphs[glyphIndex];
            if (glyph < 0) continue;
            int column = glyphIndex % nx;
            int row = glyphIndex / nx;
            float left = (float)column / nx - 0.5f, right = (float)(column + 1) / nx - 0.5f;
            float top = 0.5f - (float)row / ny, bottom = 0.5f - (float)(row + 1) / ny;
            int start = vertices.Count;
            vertices.Add(new Vector3(left, bottom));
            vertices.Add(new Vector3(left, top));
            vertices.Add(new Vector3(right, bottom));
            vertices.Add(new Vector3(right, top));
            float u0 = glyph / 50f, u1 = (glyph + 1) / 50f;
            uv.Add(new Vector2(u0, 0)); uv.Add(new Vector2(u0, 1));
            uv.Add(new Vector2(u1, 0)); uv.Add(new Vector2(u1, 1));
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start + 2); triangles.Add(start + 1); triangles.Add(start + 3);
        }
        layer.textMesh = new Mesh { name = "Watcher pearl glyphs" };
        layer.textMesh.SetVertices(vertices);
        layer.textMesh.SetUVs(0, uv);
        layer.textMesh.SetTriangles(triangles, 0, false);
        layer.textMesh.UploadMeshData(true);
        glyphPaint ??= new Material(Shader.Find("Sprites/Default"));
    }

    private static void Validate(string command, float[] values)
    {
        int count = 1;
        switch (command)
        {
            case "move": case "pos": case "size": case "scale": case "fadein": case "fadeout": count = 2; break;
            case "rgb": case "hsv": case "oscrgb": case "oschsv": case "rgbblink": case "blinkrgb":
            case "hsvblink": case "blinkhsv": case "rndmove": case "randmove": case "rndrot":
            case "randrot": case "rndzoom": case "randzoom": case "oscrot": count = 3; break;
            case "osc": count = 4; break;
            case "fit": count = 2; break;
            case "rect": count = 4; break;
        }
        if (values.Length < count || Array.Exists(values, x => float.IsInfinity(x) || float.IsNaN(x)))
            throw new InvalidDataException(command);
    }

    private void ReadSound(Layer layer, string name, GameObject root, bool sound, bool visualize)
    {
        if (!sound && !visualize) return;
        if (installed)
        {
            AudioClip asset = WatcherLibrary.Sound(name);
            if (asset == null)
            {
                Debug.LogWarning("Pearl audio unavailable " + name);
                return;
            }
            if (visualize)
            {
                layer.wave = asset;
                layer.samples = new float[256];
                ticks = Mathf.Max(ticks, Mathf.CeilToInt(asset.length * 40));
                asset.LoadAudioData();
                Debug.Log($"Pearl waveform {asset.loadType}, {asset.samples} samples");
            }
            if (sound)
            {
                layer.audio = root.AddComponent<AudioSource>();
                layer.audio.playOnAwake = false;
                layer.audio.loop = name.EndsWith("_LOOP", StringComparison.Ordinal);
                layer.audio.clip = asset;
                layer.gain = visualize ? 0.7f : layer.audio.loop ? 0.3f : 0.4f;
            }
            return;
        }
        using var reader = new BinaryReader(File.OpenRead(AssetPath(name, ".wav")));
        if (reader.ReadUInt32() != 0x46464952) throw new InvalidDataException(name);
        reader.ReadUInt32();
        if (reader.ReadUInt32() != 0x45564157) throw new InvalidDataException(name);
        int channels = 0, rate = 0;
        while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
        {
            uint chunk = reader.ReadUInt32();
            int length = reader.ReadInt32();
            long end = reader.BaseStream.Position + length;
            if (length < 0 || end > reader.BaseStream.Length) throw new InvalidDataException(name);
            if (chunk == 0x20746d66)
            {
                if (reader.ReadUInt16() != 1) throw new InvalidDataException("Expected PCM WAV");
                channels = reader.ReadUInt16();
                rate = reader.ReadInt32();
                reader.BaseStream.Position += 6;
                if (reader.ReadUInt16() != 16) throw new InvalidDataException("Expected 16-bit audio");
            }
            if (chunk == 0x61746164 && channels > 0 && rate > 0 && length >= 2 * channels)
            {
                var samples = new float[length / 2];
                for (int i = 0; i < samples.Length; i++) samples[i] = reader.ReadInt16() / 32768f;
                if (visualize) layer.samples = samples;
                if (sound)
                {
                    AudioClip clip = AudioClip.Create(name, samples.Length / channels, channels, rate, false);
                    clips.Add(clip);
                    clip.SetData(samples, 0);
                    layer.audio = root.AddComponent<AudioSource>();
                    layer.audio.playOnAwake = false;
                    layer.audio.clip = clip;
                }
                return;
            }
            reader.BaseStream.Position = end + (length & 1);
        }
        throw new InvalidDataException(name);
    }

    internal void Update(float age)
    {
        int tick = Mathf.Min(ticks - 1, (int)(age * 40f));
        if (tick == lastTick) return;
        lastTick = tick;
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = Texture;
        GL.PushMatrix();
        try
        {
            GL.LoadPixelMatrix(0, Texture.width, Texture.height, 0);
            GL.Clear(false, true, opaque ? Color.black : Color.clear);
            // The slide lists foreground elements before the background.
            for (int i = layers.Count - 1; i >= 0; i--)
                DrawLayer(layers[i], tick * timeScale / ticks);
        }
        finally
        {
            GL.PopMatrix();
            RenderTexture.active = previous;
        }
        Texture.GenerateMips();
    }

    private static float Ramp(float[] values, int start, float t)
    {
        if (values.Length <= start + 1) return 1;
        float x = Mathf.InverseLerp(values[start], values[start + 1], t);
        return Ease(x, values.Length > start + 2 ? (int)values[start + 2] : 0);
    }

    private static float Ease(float x, int mode) => mode switch
    {
        1 => x * x,
        2 => x * (2 - x),
        3 => (1 - Mathf.Cos(Mathf.PI * x)) * 0.5f,
        _ => x
    };

    private void DrawLayer(Layer layer, float time)
    {
        if (layer.dialog) return;
        float t = time, rotation = 0, alpha = 1, frame = time / timeScale;
        int index = Mathf.FloorToInt((lastTick + 1) * 0.3f) % layer.frames;
        bool fit = true;
        Vector2 position = Vector2.zero, size = Vector2.one;
        Color color = Color.white;
        foreach (var command in layer.commands)
        {
            float[] v = command.values;
            switch (command.name)
            {
                case "play": case "loop":
                    float end = v.Length > 1 ? v[1] : timeScale + v[0];
                    if (command.name == "play" && (t <= v[0] || t >= end)) return;
                    frame = (t - v[0]) / Mathf.Max(0.0001f, end - v[0]);
                    if (command.name == "loop") frame = Mathf.Repeat(frame, 1);
                    t = frame * timeScale;
                    if (v.Length > 2) index = Mathf.FloorToInt(frame * v[2] + (v.Length > 3 ? v[3] : 0)) % layer.frames;
                    break;
                case "rgb":
                    color = Color.Lerp(color, new Color(v[0], v[1], v[2]), Ramp(v, 3, t));
                    break;
                case "hsv":
                    Color.RGBToHSV(color, out float hue, out float saturation, out float brightness);
                    float hsvAmount = Ramp(v, 3, t);
                    color = Color.HSVToRGB(Mathf.Repeat(Mathf.Lerp(hue, v[0], hsvAmount), 1f),
                        Mathf.Lerp(saturation, v[1], hsvAmount), Mathf.Lerp(brightness, v[2], hsvAmount));
                    break;
                case "oscrgb": case "oschsv":
                    float colorWave = Wave(t, v, 3);
                    if (command.name == "oschsv")
                    {
                        Color.RGBToHSV(color, out float currentHue, out float currentSat, out float currentValue);
                        color = Color.HSVToRGB(Mathf.Repeat(Mathf.Lerp(currentHue, v[0], colorWave), 1f),
                            Mathf.Lerp(currentSat, v[1], colorWave), Mathf.Lerp(currentValue, v[2], colorWave));
                    }
                    else color = Color.Lerp(color, new Color(v[0], v[1], v[2]), colorWave);
                    break;
                case "rgbblink": case "blinkrgb":
                    color = Color.Lerp(color, new Color(v[0], v[1], v[2]),
                        Mathf.Sin((lastTick + 1) * 0.2f * (v.Length > 3 ? v[3] : 1f)) * 0.5f + 0.5f);
                    break;
                case "hsvblink": case "blinkhsv":
                    Color.RGBToHSV(color, out float blinkHue, out float blinkSat, out float blinkValue);
                    float blinkAmount = Mathf.Sin((lastTick + 1) * 0.2f * (v.Length > 3 ? v[3] : 1f)) * 0.5f + 0.5f;
                    color = Color.HSVToRGB(Mathf.Repeat(Mathf.Lerp(blinkHue, v[0], blinkAmount), 1f),
                        Mathf.Lerp(blinkSat, v[1], blinkAmount), Mathf.Lerp(blinkValue, v[2], blinkAmount));
                    break;
                case "level": case "alpha": case "vol": case "volume":
                    alpha = Mathf.Lerp(alpha, v[0], Ramp(v, 1, t));
                    break;
                case "size": case "scale":
                    size = Vector2.Lerp(size, new Vector2(v[0], v.Length > 1 ? v[1] : v[0]), Ramp(v, 2, t));
                    break;
                case "move": case "pos":
                    position += new Vector2(v[0], v[1]) * Ramp(v, 2, t);
                    break;
                case "rot": case "rotate":
                    rotation += v[0] * Ramp(v, 1, t);
                    break;
                case "fadein": alpha *= Ramp(v, 0, t); break;
                case "fadeout": alpha *= 1f - Ramp(v, 0, t); break;
                case "rect":
                    fit = false;
                    Vector2 rectSize = new Vector2(v[2] - v[0], v[3] - v[1]);
                    Vector2 rectPosition = new Vector2(v[0] + v[2] - 1, v[1] + v[3] - 1) * 0.5f;
                    float rectAmount = Ramp(v, 4, t);
                    size = Vector2.Lerp(size, rectSize, rectAmount);
                    position = Vector2.Lerp(position, rectPosition, rectAmount);
                    break;
                case "fit":
                    fit = false;
                    Vector2 bottomLeft = new Vector2(v[0], v[1]);
                    Vector2 topRight = v.Length > 3 ? new Vector2(v[2], v[3]) : Vector2.one - bottomLeft;
                    Vector2 fitSize = topRight - bottomLeft;
                    fitSize.x = Mathf.Abs(fitSize.x) < 0.00001f ? 0.00001f : fitSize.x;
                    fitSize.y = Mathf.Abs(fitSize.y) < 0.00001f ? 0.00001f : fitSize.y;
                    Vector2 fittedSize = new Vector2(1f / fitSize.x, 1f / fitSize.y);
                    Vector2 fittedPosition = Vector2.Scale((Vector2.one - topRight - bottomLeft) * 0.5f, fittedSize);
                    float fitAmount = Ramp(v, 4, t);
                    size = Vector2.Lerp(size, fittedSize, fitAmount);
                    position = Vector2.Lerp(position, fittedPosition, fitAmount);
                    break;
                case "oscrot": rotation += Mathf.Lerp(v[0], v[1], Wave(t, v, 2)); break;
                case "osc":
                    position += Vector2.Lerp(new Vector2(v[0], v[1]), new Vector2(v[2], v[3]), Wave(t, v, 4));
                    break;
                case "oscsize": case "oscscale":
                    size = Vector2.Scale(size, Vector2.Lerp(new Vector2(v[0], v[1]), Vector2.zero, Wave(t, v, 2)));
                    break;
                case "spin": rotation += (lastTick + 1) * v[0]; break;
                case "blink": alpha *= Mathf.Lerp(v[1], 1, Mathf.Sin((lastTick + 1) * 0.2f * v[0]) * 0.5f + 0.5f); break;
                case "rndmove": case "randmove":
                    float offset = t * v[0] + randomOffset * 10000f + (v.Length > 3 ? v[3] : 0);
                    position += new Vector2(WatcherNoise(offset), WatcherNoise(offset + 100f)) * 2f * new Vector2(v[1], v[2]) - new Vector2(v[1], v[2]);
                    break;
                case "rndrot": case "randrot":
                    rotation += Mathf.Lerp(v[1], v[2],
                        WatcherNoise(t * v[0] + randomOffset * 10000f + (v.Length > 3 ? v[3] : 0)));
                    break;
                case "rndscale": case "randscale": case "rndsize": case "randsize":
                    float scaleTime = t * v[0] + randomOffset * 10000f + (v.Length > 3 ? v[3] : 0);
                    Vector2 scaleNoise = new Vector2(WatcherNoise(scaleTime), WatcherNoise(scaleTime + 100f));
                    Vector2 scaleAmount = new Vector2(v[1], v.Length > 2 ? v[2] : v[1]);
                    size = Vector2.Scale(size, Vector2.one + Vector2.Scale(scaleNoise, scaleAmount));
                    break;
                case "rndzoom": case "randzoom":
                    float zoomNoise = WatcherNoise(t * v[0] + randomOffset * 10000f + (v.Length > 3 ? v[3] : 0));
                    float zoomAmount = v[1] > 0f ? 1f + zoomNoise * v[2]
                        : v[1] < 0f ? 1f / Mathf.Max(0.00001f, 1f + zoomNoise * v[2])
                        : zoomNoise > 0.5f ? 1f / Mathf.Max(0.00001f, 1f + (zoomNoise * 2f - 1f) * v[2])
                        : 1f + (1f - zoomNoise * 2f) * v[2];
                    size *= zoomAmount;
                    break;
            }
        }
        color.a = alpha;
        if (layer.audio != null)
        {
            layer.audio.volume = Mathf.Clamp01(alpha) * layer.gain;
            if (!layer.played) layer.audio.Play();
            layer.played = true;
        }
        Vector2 dimensions = new Vector2(Texture.width, Texture.height);
        position.y *= -1;
        Vector2 center = dimensions * (Vector2.one * 0.5f + position * scale);
        Vector2 extent = dimensions * size * scale;
        GL.PushMatrix();
        GL.MultMatrix(Matrix4x4.TRS(center, Quaternion.Euler(0, 0, rotation), Vector3.one));
        try
        {
            if (layer.textMesh != null)
            {
                glyphPaint.mainTexture = glyphAtlas;
                glyphPaint.color = color;
                if (glyphPaint.SetPass(0))
                    Graphics.DrawMeshNow(layer.textMesh, Matrix4x4.Scale(new Vector3(extent.x, extent.y, 1)));
            }
            if (layer.image != null)
            {
                float w = 1f / layer.columns, h = 1f / layer.rows;
                if (fit)
                {
                    Vector2 ratio = new Vector2(layer.image.width * w, layer.image.height * h);
                    extent *= ratio / Mathf.Max(ratio.x, ratio.y);
                }
                if (layer.divider) extent.y = 2;
                var uv = new Rect(index % layer.columns * w, 1f - (index / layer.columns + 1) * h, w, h);
                // Unity's default DrawTexture material doubles its vertex tint.
                Graphics.DrawTexture(new Rect(-extent / 2, extent), layer.image, uv, 0, 0, 0, 0, color);
            }
            if (layer.samples != null)
            {
                int start = (int)(Mathf.Clamp01(frame) * (layer.samples.Length - 1));
                if (layer.wave != null)
                {
                    if (layer.wave.loadState != AudioDataLoadState.Loaded) return;
                    int pos = layer.audio != null ? layer.audio.timeSamples : (int)(lastTick * (layer.wave.frequency / 40f));
                    layer.wave.GetData(layer.samples, Mathf.Clamp(pos, 0, layer.wave.samples - layer.samples.Length));
                    start = 0;
                }
                paint.SetPass(0);
                GL.Begin(GL.QUADS);
                GL.Color(color);
                float prevX = 0, prevY = 0;
                for (int i = 0; i < 32; i++)
                {
                    float x = (i / 31f - 0.5f) * extent.x;
                    float y = -layer.samples[Mathf.Min(layer.samples.Length - 1, (start + i * 8) % layer.samples.Length)] * 0.5f;
                    if (i > 0)
                    {
                        GL.Vertex3(prevX, (prevY - 0.04f) * extent.y, 0);
                        GL.Vertex3(prevX, (prevY + 0.04f) * extent.y, 0);
                        GL.Vertex3(x, (y + 0.04f) * extent.y, 0);
                        GL.Vertex3(x, (y - 0.04f) * extent.y, 0);
                    }
                    prevX = x;
                    prevY = y;
                }
                GL.End();
            }
        }
        finally { GL.PopMatrix(); }
    }

    private static float Wave(float time, float[] v, int i)
    {
        float speed = v.Length > i ? v[i] : 1f;
        float phase = v.Length > i + 1 ? v[i + 1] : 0f;
        float value = Mathf.PingPong(time * 2f * speed + phase, 1f);
        return Ease(value, v.Length > i + 2 ? (int)v[i + 2] : 0);
    }

    private static float WatcherNoise(float time)
    {
        float speed = time * 2.3f;
        float start = Mathf.Floor(speed);
        float fade = Mathf.Sin((Mathf.Repeat(speed, 1) - 0.5f) * Mathf.PI) * 0.5f + 0.5f;
        float first = Mathf.Lerp(Noise(start), Noise(start + 1), fade);
        speed = time * 5.3f;
        start = Mathf.Floor(speed);
        fade = Mathf.Sin((Mathf.Repeat(speed, 1) - 0.5f) * Mathf.PI) * 0.5f + 0.5f;
        return (first + Mathf.Lerp(Noise(start), Noise(start + 1), fade)) * 0.5f;
    }

    private static float Noise(float value) =>
        (Mathf.Sin(value * 199934.12f) + Mathf.Sin(value * 179994.12f)) * 0.25f + 0.5f;

    public void Dispose()
    {
        foreach (Layer layer in layers)
        {
            if (layer.audio != null) Object.Destroy(layer.audio);
            if (layer.textMesh != null) Object.Destroy(layer.textMesh);
        }
        foreach (AudioClip clip in clips) Object.Destroy(clip);
        foreach (Texture2D image in images.Values) Object.Destroy(image);
        if (Texture != null) Texture.Release();
        Object.Destroy(Texture);
        Object.Destroy(paint);
        Object.Destroy(glyphPaint);
    }
}
