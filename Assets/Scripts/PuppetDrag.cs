using UnityEngine;

public class PuppetDrag : MonoBehaviour
{
    [Header("鼠标抓取")]
    [Tooltip("A generous capture radius lets a press reach the puppet before KeepDistance moves its visible collider away.")]
    [Min(0f)] public float dragGrabRadius = 1.35f;

    private Vector2 pressScreenPosition;
    private Vector2 lastTargetScreenPosition;
    private Camera mainCam;
    private SSOraclePetBrain puppetBrain;
    private SSRoomPearls roomPearls;
    private ShowMediaSettings mediaSettings;
    private OracleDialogue dialogue;
    private bool pressedPuppet;
    private bool movedSincePress;
    private bool isDragging;

    public int DragRequestCount { get; private set; }
    public Vector3 LastRequestedPosition { get; private set; }
    public bool IsCursorWithinGrabRadius => mainCam != null &&
        Vector2.Distance(transform.position, GetCursorWorldPoint()) <= dragGrabRadius;

    void Start()
    {
        mainCam = Camera.main;
        puppetBrain = GetComponent<SSOraclePetBrain>();
        roomPearls = GetComponent<SSRoomPearls>();
        mediaSettings = GetComponent<ShowMediaSettings>();
        dialogue = GetComponent<OracleDialogue>();
    }

    // 当鼠标在 Box Collider 2D 上按下时触发
    void OnMouseDown()
    {
        BeginDrag();
    }

    private void BeginDrag()
    {
        // OnMouseDown can run before SSRoomPearls.Update claims the press.
        if (isDragging || (roomPearls != null &&
                (roomPearls.OwnsPress || roomPearls.CanGrabAt(GetCursorWorldPoint()))) ||
            (roomPearls != null && roomPearls.Study != null &&
                (roomPearls.Study.Active || roomPearls.Study.ContainsPointer(Input.mousePosition))) ||
            (mediaSettings != null && mediaSettings.ContainsPointer(Input.mousePosition)))
            return;

        if (mediaSettings != null)
            mediaSettings.Close();
        isDragging = true;
        pressedPuppet = mediaSettings != null && mediaSettings.ContainsPuppet(Input.mousePosition);
        movedSincePress = false;
        if (puppetBrain != null)
            puppetBrain.BeginManualDrag();
        pressScreenPosition = lastTargetScreenPosition = Input.mousePosition;
    }

    private void UpdateManualDestination()
    {
        Vector2 screenPosition = Input.mousePosition;
        if (Vector2.Distance(screenPosition, pressScreenPosition) < 4f ||
            Vector2.Distance(screenPosition, lastTargetScreenPosition) < 2f)
            return;

        lastTargetScreenPosition = screenPosition;
        movedSincePress = true;
        Vector2 mouseWorld = GetCursorWorldPoint();
        DragRequestCount++;
        LastRequestedPosition = new Vector3(mouseWorld.x, mouseWorld.y, transform.position.z);
        if (puppetBrain != null)
            puppetBrain.SetManualDestination(mouseWorld);
    }

    void OnMouseUp()
    {
        EndDrag();
    }

    private void Update()
    {
        // The transparent desktop window becomes interactive around the pet,
        // so grab presses still work while KeepDistance is moving the body.
        if (!isDragging && Input.GetMouseButtonDown(0) && IsCursorWithinGrabRadius)
            BeginDrag();

        if (!isDragging)
            return;

        if (!Input.GetMouseButton(0))
        {
            EndDrag();
            return;
        }

        // Continue sampling after the pointer leaves the puppet collider. Unity's
        // OnMouseDrag callback can stop at that boundary, while a desktop drag must
        // keep driving the arm until the button is released.
        UpdateManualDestination();
    }

    private Vector2 GetCursorWorldPoint()
    {
        if (mainCam == null)
            mainCam = Camera.main;
        if (mainCam == null)
            return transform.position;

        Vector3 screen = Input.mousePosition;
        screen.z = Mathf.Abs(transform.position.z - mainCam.transform.position.z);
        Vector3 world = mainCam.ScreenToWorldPoint(screen);
        return new Vector2(world.x, world.y);
    }

    private void OnDisable()
    {
        EndDrag(false);
    }

    private void EndDrag(bool released = true)
    {
        if (!isDragging)
            return;

        isDragging = false;
        if (puppetBrain != null)
            puppetBrain.EndManualDrag();
        if (released && dialogue != null && (movedSincePress || pressedPuppet))
            dialogue.OnGesture(movedSincePress);
    }
}
