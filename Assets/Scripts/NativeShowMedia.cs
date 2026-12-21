using System;
using UnityEngine;
using Random = UnityEngine.Random;

// Five Pebbles' SSOracleMeetWhite image sequence and ProjectedImage update.
internal sealed class NativeShowMedia : IDisposable
{
    private const string ResourcePath = "NativeShowMedia/";
    private const float Step = 1f / 40f;
    private const int FirstImageDelay = 151;
    private const int FrameCycle = 15;
    private const float SourceViewportHeight = 768f;
    private static readonly int[] ImageDurations = { 380, 290, 330 };

    private readonly SSOraclePetBrain brain;
    private readonly SSRoomPearls room;
    private readonly OracleArm arm;
    private readonly OracleUmbilical cable;
    private readonly OracleHaloGraphics halo;
    private readonly Camera camera;
    private readonly GameObject screen;
    private readonly ShowMediaProjection projection;
    private readonly Texture2D[] frames;
    private readonly AudioSource sound;
    private readonly AudioClip beepA;
    private readonly AudioClip beepB;

    private int image;
    private int remaining;
    private int frameCounter;
    private int frame;
    private int consistentPosition;
    private float accumulator;
    private float alpha;
    private float lastAlpha;
    private Vector2 position;
    private Vector2 lastPosition;
    private Vector2 mediaPosition;
    private Vector2 idealPosition;

    internal bool IsPlaying { get; private set; }
    internal bool IsReady => screen != null;

    internal NativeShowMedia(SSOraclePetBrain brain, SSRoomPearls room, OracleArm arm, OracleUmbilical cable,
        OracleHaloGraphics halo)
    {
        this.brain = brain;
        this.room = room;
        this.arm = arm;
        this.cable = cable;
        this.halo = halo;
        camera = brain.targetCamera;
        frames = new[] { LoadImage("aiimg1"), LoadImage("aiimg2"), LoadImage("aiimg3a"), LoadImage("aiimg3b") };
        Texture2D depth = LoadImage("ss_ai_1");
        Shader shader = Resources.Load<Shader>(ResourcePath + "ImageProjection");
        if (shader == null || depth == null || Array.Exists(frames, frame => frame == null))
        {
            Debug.LogError("The original ShowMedia images or SS_AI projection material are missing.", brain);
            return;
        }

        screen = new GameObject("SS_AI projection sound", typeof(AudioSource));
        screen.SetActive(false);
        projection = new ShowMediaProjection(camera, brain.RoomSizePixels);
        sound = screen.GetComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        beepA = Resources.Load<AudioClip>(ResourcePath + "beep4a");
        beepB = Resources.Load<AudioClip>(ResourcePath + "beep4b");
    }

    private static Texture2D LoadImage(string name) => Resources.Load<Texture2D>(ResourcePath + name);

    internal void Play()
    {
        IsPlaying = true;
        image = -1;
        remaining = FirstImageDelay;
        consistentPosition = 0;
        accumulator = 0f;
        idealPosition = mediaPosition = brain.RoomSizePixels * 0.5f;
        screen.SetActive(true);
        brain.SetShowMedia(true);
        if (halo != null)
            halo.MediaSuppressesPulses = true;
    }

    internal void Update()
    {
        if (!IsPlaying)
            return;

        Vector2 roomSize = brain.RoomSizePixels;
        Vector2 cursor = brain.WorldToRoom(brain.CursorWorldPoint);
        Vector2 visitor = new Vector2(Mathf.Clamp(cursor.x, 0f, roomSize.x), Mathf.Clamp(cursor.y, 0f, roomSize.y));
        accumulator += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        while (IsPlaying && accumulator >= Step)
        {
            accumulator -= Step;
            Tick(visitor);
        }

        if (!IsPlaying)
            return;

        brain.LookAtMedia(brain.RoomToWorld(visitor));
        if (image < 0)
            return;

        float interpolation = accumulator / Step;
        Draw(frames[frame], Vector2.Lerp(lastPosition, position, interpolation),
            Mathf.Lerp(lastAlpha, alpha, interpolation), 1f);
    }

    internal void EndViewing()
    {
        projection?.Hide();
        if (screen != null) screen.SetActive(false);
        if (halo != null) halo.MediaSuppressesPulses = false;
    }

    internal Vector2 ViewImage(int group, int tick, Vector2 center, Vector2 focus, float opacity,
        float scale, bool beep)
    {
        if (halo != null) halo.MediaSuppressesPulses = true;
        if (beep)
        {
            screen.SetActive(true);
            PlayBeep();
        }
        Texture2D texture = frames[group == 2 ? 2 + tick / FrameCycle % 2 : group];
        Vector2 world = Draw(texture, center, opacity, scale);
        return world + focus * new Vector2(texture.width, texture.height) *
            (scale * 2f * camera.orthographicSize / SourceViewportHeight);
    }

    private Vector2 Draw(Texture2D texture, Vector2 center, float opacity, float scale)
    {
        // Keep the source image's aspect ratio and its camera-relative size.
        // The transparent desktop lacks the camera margin outside SS_AI.
        float visibleHeight = Mathf.Max(SourceViewportHeight / scale, (texture.width + 8f) / camera.aspect);
        Vector2 half = new Vector2(texture.width / camera.aspect, texture.height) / (2f * visibleHeight);
        Vector2 viewport = center / brain.RoomSizePixels;
        viewport.x = Mathf.Clamp(viewport.x, half.x, 1f - half.x);
        viewport.y = Mathf.Clamp(viewport.y, half.y, 1f - half.y);
        Vector2 world = brain.RoomToWorld(viewport * brain.RoomSizePixels);
        float worldPerPixel = 2f * camera.orthographicSize / visibleHeight;
        var matrix = Matrix4x4.TRS(new Vector3(world.x, world.y, brain.transform.position.z), Quaternion.identity,
            new Vector3(texture.width * worldPerPixel, texture.height * worldPerPixel, 1f));
        projection.Draw(texture, matrix, opacity);
        return world;
    }

    private void Tick(Vector2 visitor)
    {
        if (--remaining == 0)
        {
            image++;
            if (image >= ImageDurations.Length)
            {
                Stop();
                return;
            }
            remaining = ImageDurations[image];
            frameCounter = 0;
            frame = image;
            lastPosition = position = mediaPosition;
            lastAlpha = alpha = 0f;
            PlayBeep();
        }
        else if (image >= 0)
        {
            lastPosition = position;
            position = mediaPosition;
            lastAlpha = alpha;
            alpha = 1f;
            if (image == 2 && ++frameCounter == FrameCycle)
            {
                frame = frame == 2 ? 3 : 2;
                frameCounter = 0;
                PlayBeep();
            }
        }

        if (Random.value < 1f / 30f)
        {
            idealPosition += RandomOffset(30f);
            mediaPosition += RandomOffset(30f);
        }
        UpdateMovement(visitor);
    }

    private void UpdateMovement(Vector2 visitor)
    {
        Vector2 nextBody = brain.WorldToRoom(brain.Destination);
        Vector2 candidate = brain.WorldToRoom(brain.ConstrainBodyPosition(brain.RoomToWorld(RandomRoomPoint())));
        if (Vector2.Distance(candidate, nextBody) > 30f &&
            BodyScore(candidate, visitor) + 40f < BodyScore(nextBody, visitor))
        {
            nextBody = candidate;
            brain.AdvanceShowMediaMovement(brain.RoomToWorld(candidate));
        }
        else
        {
            brain.AdvanceShowMediaMovement(null);
        }

        consistentPosition += (int)Mathf.Lerp(1f, 10f,
            Vector2.Distance(mediaPosition, idealPosition) / 200f);
        TryProjectionPosition(RandomRoomPoint(), visitor, nextBody, 40f);
        TryProjectionPosition(idealPosition + RandomOffset(40f), visitor, nextBody, 20f);
        if (consistentPosition > 300)
            mediaPosition = Vector2.MoveTowards(Vector2.Lerp(mediaPosition, idealPosition, 0.1f), idealPosition, 10f);
    }

    private float BodyScore(Vector2 point, Vector2 visitor)
    {
        if (room != null && room.IsSolid(point))
            return float.PositiveInfinity;
        int proximity = room != null ? room.TerrainProximity(point, 16) : 8;
        return Mathf.Abs(Vector2.Distance(point, visitor) - 400f) - Mathf.Min(proximity, 8) * 10f +
            Mathf.Max(proximity - 8, 0) * 10f;
    }

    private void TryProjectionPosition(Vector2 candidate, Vector2 visitor, Vector2 bodyGoal, float improvement)
    {
        if (ProjectionScore(candidate, visitor, bodyGoal) + improvement < ProjectionScore(idealPosition, visitor, bodyGoal))
        {
            idealPosition = candidate;
            consistentPosition = 0;
        }
    }

    private float ProjectionScore(Vector2 point, Vector2 visitor, Vector2 bodyGoal)
    {
        if (room != null && room.IsSolid(point))
            return float.PositiveInfinity;
        int proximity = room != null ? room.TerrainProximity(point, 9) : 9;
        float score = Mathf.Abs(Vector2.Distance(point, visitor) - 250f) - proximity * 30f -
            Vector2.Distance(point, bodyGoal) * 0.5f;
        if (arm != null && arm.joints != null)
            foreach (Vector3 joint in arm.joints)
                score -= Clearance(point, joint) * 10f;
        if (cable != null && cable.trunkPos != null)
            for (int i = 0; i < cable.trunkPos.Length; i += 3)
                score -= Clearance(point, cable.trunkPos[i]);
        return score;
    }

    private float Clearance(Vector2 point, Vector3 world) =>
        Mathf.Min(Vector2.Distance(point, brain.WorldToRoom(world)), 100f);

    private Vector2 RandomRoomPoint() => new Vector2(Random.value, Random.value) * brain.RoomSizePixels;

    private static Vector2 RandomOffset(float radius) => Random.insideUnitCircle.normalized * (Random.value * radius);

    private void PlayBeep()
    {
        AudioClip clip = Random.value < 0.5f ? beepA : beepB;
        if (clip != null)
            sound.PlayOneShot(clip, 0.5f);
    }

    internal void Stop()
    {
        if (!IsPlaying)
            return;
        IsPlaying = false;
        projection.Hide();
        if (screen != null)
            screen.SetActive(false);
        if (halo != null)
            halo.MediaSuppressesPulses = false;
        if (brain != null)
            brain.SetShowMedia(false);
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(screen);
        projection?.Dispose();
    }
}
