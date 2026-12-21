using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

// Build-time helper. The pet itself never uses it: when the player is launched
// with "-previewCapture <folder>" it writes one transparent frame and quits, so a
// change to the arm can be checked on the real transparent window instead of the
// editor game view. "-previewPuppet x,y" pins the puppet so the same run can
// capture an idle pose and a pose at the side of the screen.
[DefaultExecutionOrder(5)]
public class PreviewCapture : MonoBehaviour
{
    public string outputDirectory;
    public string fileName = "capture.png";
    public float captureDelay = 1.4f;
    public float quitDelay = 0.6f;

    public static int? ArmSeed { get; private set; }
    public static bool IsPuppetPinned { get; private set; }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);
#endif

    private Vector2? puppetPosition;
    private Vector2? brainRouteStart;
    private Vector2? brainRouteDestination;
    private Vector2? laterPuppetPosition;
    private float laterPuppetTime;
    private Vector2? oscillatingPuppetCenter;
    private float oscillatingPuppetStart;
    private float oscillatingPuppetAmplitude;
    private float oscillatingPuppetFrequency;
    private Vector2? previewDragPosition;
    private float previewDragStart;
    private float previewDragEnd;
    private bool previewDragActive;
    private Vector2? previewManualTarget;
    private float previewManualStart;
    private float previewManualMove;
    private float previewManualEnd;
    private bool previewManualActive;
    private Vector2? previewCursorOffset;
    private float? previewBandSpacing;
    private Vector2? previewCursorScreenPosition;
    private float sequenceInterval;
    private float nextFrame;
    private int sequenceFrame;
    private StreamWriter poseTrace;
    private OracleArm arm;
    private OracleUmbilicalGraphics umbilicalGraphics;
    private OracleHaloGraphics halo;
    private SSOraclePetBrain brain;
    private SSRoomPearls roomPearls;
    private SSOraclePetBrain.BehaviorMode? previewRestingMode;
    private float elapsed;
    private float nextPoseFlush;
    private bool requested;

    private void Awake()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        for (int i = 0; i < arguments.Length - 1; i++)
        {
            if (arguments[i] == "-previewCapture")
                outputDirectory = arguments[i + 1];
            else if (arguments[i] == "-previewName")
                fileName = arguments[i + 1];
            else if (arguments[i] == "-previewPuppet")
                puppetPosition = ParseVector(arguments[i + 1]);
            else if (arguments[i] == "-previewBrainRoute")
            {
                string[] parts = arguments[i + 1].Split(',');
                if (parts.Length == 4)
                {
                    brainRouteStart = ParseVector(parts[0] + "," + parts[1]);
                    brainRouteDestination = ParseVector(parts[2] + "," + parts[3]);
                }
            }
            else if (arguments[i] == "-previewPuppetAfter")
            {
                string[] parts = arguments[i + 1].Split(',');
                if (parts.Length == 3 &&
                    float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float time))
                {
                    laterPuppetTime = Mathf.Max(0f, time);
                    laterPuppetPosition = ParseVector(parts[1] + "," + parts[2]);
                }
            }
            else if (arguments[i] == "-previewPuppetOscillate")
            {
                string[] parts = arguments[i + 1].Split(',');
                if (parts.Length == 5 &&
                    float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float start) &&
                    float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float amplitude) &&
                    float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float frequency))
                {
                    oscillatingPuppetCenter = ParseVector(parts[1] + "," + parts[2]);
                    oscillatingPuppetStart = Mathf.Max(0f, start);
                    oscillatingPuppetAmplitude = Mathf.Abs(amplitude);
                    oscillatingPuppetFrequency = Mathf.Max(0.1f, frequency);
                }
            }
            else if (arguments[i] == "-previewCursorOffset")
                previewCursorOffset = ParseVector(arguments[i + 1]);
            else if (arguments[i] == "-previewBandSpacing" &&
                     float.TryParse(arguments[i + 1], NumberStyles.Float,
                         CultureInfo.InvariantCulture, out float spacing) && spacing >= 1f)
                previewBandSpacing = spacing;
            else if (arguments[i] == "-previewRestMode" &&
                     Enum.TryParse(arguments[i + 1], out SSOraclePetBrain.BehaviorMode mode) &&
                     (mode == SSOraclePetBrain.BehaviorMode.Idle ||
                      mode == SSOraclePetBrain.BehaviorMode.Meditate))
                previewRestingMode = mode;
            else if (arguments[i] == "-previewDragWindow")
            {
                string[] parts = arguments[i + 1].Split(',');
                if (parts.Length == 4 &&
                    float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float start) &&
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float end) &&
                    end > start)
                {
                    previewDragStart = Mathf.Max(0f, start);
                    previewDragEnd = end;
                    previewDragPosition = ParseVector(parts[2] + "," + parts[3]);
                }
            }
            else if (arguments[i] == "-previewManualTarget")
            {
                string[] parts = arguments[i + 1].Split(',');
                if (parts.Length == 5 &&
                    float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float start) &&
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float move) &&
                    float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float end) &&
                    start <= move && move < end)
                {
                    previewManualStart = Mathf.Max(0f, start);
                    previewManualMove = move;
                    previewManualEnd = end;
                    previewManualTarget = ParseVector(parts[3] + "," + parts[4]);
                }
            }
            else if (arguments[i] == "-previewSequence" &&
                     int.TryParse(arguments[i + 1], out int fps) && fps > 0)
                sequenceInterval = 1f / Mathf.Clamp(fps, 1, 30);
            else if (arguments[i] == "-previewArmSeed" &&
                     int.TryParse(arguments[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture,
                         out int seed))
                ArmSeed = seed;
            else if (arguments[i] == "-previewDelay" &&
                     float.TryParse(arguments[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture,
                         out float delay))
                captureDelay = Mathf.Max(0.1f, delay);
        }

        IsPuppetPinned = puppetPosition.HasValue || laterPuppetPosition.HasValue ||
                         oscillatingPuppetCenter.HasValue;

        if (string.IsNullOrEmpty(outputDirectory))
        {
            enabled = false;
            return;
        }

        try
        {
            Directory.CreateDirectory(outputDirectory);
            if (sequenceInterval > 0f)
            {
                poseTrace = File.CreateText(Path.Combine(outputDirectory, "arm-pose.csv"));
                poseTrace.WriteLine("time,screenshot,track,contactX,contactY,socketError,maxChordRatio,jointPositions,mode,bodyX,bodyY,headX,headY,cursorX,cursorY,destinationX,destinationY,attention,settledSeconds,carriageMoving,dragging,roomPearls,observedPearl,heldPearl,pearl30X,pearl30Y,haloX,haloY,haloScale,crossingRoute,routeDirection,requestedPuppetX,requestedPuppetY,bodyReachProjections,renderReachCorrections,activity,activePearl,activeX,activeY,eyesClosed,lastDraw");
                poseTrace.Flush();
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Preview capture folder unavailable: " + exception.Message);
            enabled = false;
        }
    }

    private static Vector2? ParseVector(string text)
    {
        string[] parts = text.Split(',');
        if (parts.Length != 2)
            return null;
        if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x))
            return null;
        if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y))
            return null;
        return new Vector2(x, y);
    }

    private void Start()
    {
        arm = FindAnyObjectByType<OracleArm>();
        umbilicalGraphics = FindAnyObjectByType<OracleUmbilicalGraphics>();
        if (previewBandSpacing.HasValue && umbilicalGraphics != null)
            umbilicalGraphics.bandSpacingPx = previewBandSpacing.Value;
        halo = FindAnyObjectByType<OracleHaloGraphics>();
        brain = FindAnyObjectByType<SSOraclePetBrain>();
        roomPearls = FindAnyObjectByType<SSRoomPearls>();
        if (previewRestingMode.HasValue && brain != null)
            brain.SetPreviewRestingMode(previewRestingMode.Value);
        string[] args = Environment.GetCommandLineArgs();
        int activityIndex = Array.IndexOf(args, "-previewActivity");
        if (activityIndex >= 0 && activityIndex + 1 < args.Length && brain != null &&
            Enum.TryParse(args[activityIndex + 1], out AmbientActivity.Activity activity))
        {
            if (!previewRestingMode.HasValue)
                brain.SetPreviewRestingMode(SSOraclePetBrain.BehaviorMode.Idle);
            int numberIndex = Array.IndexOf(args, "-previewPearl");
            int number = 0;
            if (numberIndex >= 0 && numberIndex + 1 < args.Length)
                int.TryParse(args[numberIndex + 1], out number);
            brain.Ambient.Preview(activity, Array.IndexOf(args, "-previewTag") >= 0 ||
                Array.IndexOf(args, "-previewDischarge") >= 0, number, Array.IndexOf(args, "-previewSound") >= 0);
        }
        if (brainRouteStart.HasValue && brainRouteDestination.HasValue && brain != null)
            brain.SetPreviewRoute(brainRouteStart.Value, brainRouteDestination.Value);
        if (previewCursorOffset.HasValue && brain != null && brain.targetCamera != null)
        {
            Vector3 cursorWorld = brain.transform.position +
                                  new Vector3(previewCursorOffset.Value.x, previewCursorOffset.Value.y, 0f);
            Vector3 cursorScreen = brain.targetCamera.WorldToScreenPoint(cursorWorld);
            previewCursorScreenPosition = new Vector2(cursorScreen.x, Screen.height - cursorScreen.y);
            SetPreviewCursorPosition();
        }
    }

    private void Update()
    {
        if (!enabled)
            return;

        SetPreviewCursorPosition();

        bool manualNow = previewManualTarget.HasValue &&
                         elapsed >= previewManualStart && elapsed < previewManualEnd;
        if (manualNow)
        {
            if (!previewManualActive)
                brain?.BeginManualDrag();
            previewManualActive = true;
            if (elapsed >= previewManualMove)
                brain?.SetManualDestination(previewManualTarget.Value);
        }
        else if (previewManualActive)
        {
            previewManualActive = false;
            brain?.EndManualDrag();
        }

        bool draggingNow = previewDragPosition.HasValue &&
                           elapsed >= previewDragStart && elapsed < previewDragEnd;
        if (draggingNow)
        {
            if (!previewDragActive)
                brain?.BeginManualDrag();
            previewDragActive = true;
            if (arm != null && arm.puppetBody != null)
                arm.RequestDragPosition(new Vector3(previewDragPosition.Value.x,
                    previewDragPosition.Value.y, arm.puppetBody.position.z));
        }
        else if (previewDragActive)
        {
            previewDragActive = false;
            brain?.EndManualDrag();
        }

        // Stage a repeatable reach-limit transition before the arm's Update.
        if (laterPuppetPosition.HasValue && elapsed >= laterPuppetTime)
            puppetPosition = laterPuppetPosition;
        if (oscillatingPuppetCenter.HasValue && elapsed >= oscillatingPuppetStart)
        {
            int halfCycle = Mathf.FloorToInt((elapsed - oscillatingPuppetStart) *
                                             oscillatingPuppetFrequency);
            float side = halfCycle % 2 == 0 ? -1f : 1f;
            puppetPosition = oscillatingPuppetCenter.Value +
                             Vector2.right * (side * oscillatingPuppetAmplitude);
        }

        // Keep the pose pinned while the arm settles.
        if (puppetPosition.HasValue && arm != null && arm.puppetBody != null)
        {
            Vector3 current = arm.puppetBody.position;
            arm.puppetBody.position = new Vector3(puppetPosition.Value.x, puppetPosition.Value.y, current.z);
        }

        elapsed += Time.unscaledDeltaTime;
    }

    private void SetPreviewCursorPosition()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (previewCursorScreenPosition.HasValue)
        {
            Vector2 position = previewCursorScreenPosition.Value;
            SetCursorPos(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.y));
        }
#endif
    }

    private void LateUpdate()
    {
        if (sequenceInterval > 0f && elapsed < captureDelay)
        {
            string screenshot = string.Empty;
            if (elapsed >= nextFrame)
            {
                screenshot = $"frame-{sequenceFrame++:0000}.png";
                ScreenCapture.CaptureScreenshot(Path.Combine(outputDirectory, screenshot));
                nextFrame += sequenceInterval;
                if (nextFrame < elapsed)
                    nextFrame = elapsed + sequenceInterval;
            }
            WritePoseTrace(screenshot);
        }

        if (!requested && elapsed >= captureDelay)
        {
            requested = true;
            string path = Path.Combine(outputDirectory, fileName);
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("Preview capture written to " + path);
        }
        else if (requested && elapsed >= captureDelay + quitDelay)
        {
            Application.Quit();
        }
    }
    private void WritePoseTrace(string screenshot)
    {
        if (poseTrace == null || arm == null || arm.joints == null)
            return;

        Vector3[] points = arm.joints;
        float maxRatio = 0f;
        for (int i = 0; i < points.Length - 1; i++)
            maxRatio = Mathf.Max(maxRatio, Vector2.Distance(points[i], points[i + 1]) / arm.segmentLengths[i]);
        float socketError = Vector2.Distance(points[points.Length - 1], arm.AttachmentPosition);
        Vector2 contact = arm.CarriageContact;
        Vector2 body = arm.puppetBody != null ? arm.puppetBody.position : Vector3.zero;
        Vector2 head = brain != null && brain.head != null ? brain.head.position : Vector3.zero;
        Vector2 cursor = brain != null ? brain.CursorWorldPoint : Vector2.zero;
        Vector2 destination = brain != null ? brain.Destination : Vector2.zero;
        string mode = brain != null ? brain.Mode.ToString() : "";
        float attention = brain != null ? brain.AttentionWeight : 0f;
        float settled = brain != null ? brain.SettledDuration : 0f;
        bool dragging = brain != null && brain.IsBeingDragged;
        int roomPearlCount = roomPearls != null ? roomPearls.Count : 0;
        int observedPearl = brain != null ? brain.ObservedPearlNumber : 0;
        int heldPearl = roomPearls != null ? roomPearls.HeldPearlNumber : 0;
        Vector2 pearl30 = roomPearls != null ? roomPearls.GetMarblePosition(30) : Vector2.zero;
        Vector2 haloCenter = halo != null ? halo.OrbitCenter : Vector2.zero;
        float haloScale = halo != null ? halo.detailScale : 0f;
        Vector2 requestedPuppet = puppetPosition ?? Vector2.zero;
        string pointText = string.Join("|", Array.ConvertAll(points,
            point => FormattableString.Invariant($"{point.x:F5} {point.y:F5}")));
        AmbientActivity ambient = brain != null ? brain.Ambient : null;
        IteratorPearl active = ambient?.CurrentPearl;
        Vector2 presented = active != null ? (Vector2)active.transform.position : Vector2.zero;
        poseTrace.WriteLine(FormattableString.Invariant(
            $"{elapsed:F5},{screenshot},{arm.RenderTrackPosition:F5},{contact.x:F5},{contact.y:F5},{socketError:F5},{maxRatio:F5},{pointText},{mode},{body.x:F5},{body.y:F5},{head.x:F5},{head.y:F5},{cursor.x:F5},{cursor.y:F5},{destination.x:F5},{destination.y:F5},{attention:F5},{settled:F5},{arm.IsCarriageMoving},{dragging},{roomPearlCount},{observedPearl},{heldPearl},{pearl30.x:F5},{pearl30.y:F5},{haloCenter.x:F5},{haloCenter.y:F5},{haloScale:F5},{arm.IsCrossingRoute},{arm.CrossingRouteDirection},{requestedPuppet.x:F5},{requestedPuppet.y:F5},{arm.BodyReachProjectionCount},{arm.RenderReachCorrectionCount},{ambient?.CurrentActivity},{active?.Number ?? 0},{presented.x:F5},{presented.y:F5},{brain != null && brain.EyesClosed},{ambient?.LastDraw:F5}"));
        if (elapsed >= nextPoseFlush)
        {
            poseTrace.Flush();
            nextPoseFlush = elapsed + 0.1f;
        }
    }

    private void OnDestroy()
    {
        poseTrace?.Dispose();
    }

}

public static class PreviewCaptureBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        for (int i = 0; i < arguments.Length; i++)
        {
            if (arguments[i] != "-previewCapture")
                continue;

            GameObject holder = new GameObject("Preview capture");
            UnityEngine.Object.DontDestroyOnLoad(holder);
            holder.AddComponent<PreviewCapture>();
            return;
        }
    }
}
