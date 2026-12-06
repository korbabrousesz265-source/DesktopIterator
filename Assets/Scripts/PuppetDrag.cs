using UnityEngine;

public class PuppetDrag : MonoBehaviour
{
    [Header("鼠标抓取")]
    [Tooltip("A generous capture radius lets a press reach the puppet before KeepDistance moves its visible collider away.")]
    [Min(0f)] public float dragGrabRadius = 1.35f;

    private Vector3 offset;
    private Camera mainCam;
    private OracleArm oracleArm;
    private SSOraclePetBrain puppetBrain;
    private SSRoomPearls roomPearls;
    private ShowMediaSettings mediaSettings;
    private bool isDragging;

    public int DragRequestCount { get; private set; }
    public Vector3 LastRequestedPosition { get; private set; }
    public bool IsCursorWithinGrabRadius => mainCam != null &&
        Vector2.Distance(transform.position, GetCursorWorldPoint()) <= dragGrabRadius;

    // 屏幕边界
    private float minX, maxX, minY, maxY;

    void Start()
    {
        mainCam = Camera.main;
        oracleArm = FindAnyObjectByType<OracleArm>();
        puppetBrain = GetComponent<SSOraclePetBrain>();
        roomPearls = GetComponent<SSRoomPearls>();
        mediaSettings = GetComponent<ShowMediaSettings>();
        CalculateScreenBounds();
    }

    // 计算屏幕的物理边界
    void CalculateScreenBounds()
    {
        float camHeight = mainCam.orthographicSize;
        float camWidth = camHeight * mainCam.aspect;

        // 【修改这里】将 1.5f 改小，比如改成 0.5f 或者直接 0f
        // 如果设置为 0f，人偶的中心点（蓝点）可以一直拖到屏幕的最边缘
        float padding = 0.5f;

        minX = mainCam.transform.position.x - camWidth + padding;
        maxX = mainCam.transform.position.x + camWidth - padding;
        minY = mainCam.transform.position.y - camHeight + padding;
        maxY = mainCam.transform.position.y + camHeight - padding;
    }

    // 当鼠标在 Box Collider 2D 上按下时触发
    void OnMouseDown()
    {
        BeginDrag(GetCursorWorldPoint());
    }

    private void BeginDrag(Vector2 cursorWorldPoint)
    {
        if (isDragging || (roomPearls != null && roomPearls.OwnsPress) ||
            (mediaSettings != null && mediaSettings.ContainsPointer(Input.mousePosition)))
            return;

        if (mediaSettings != null)
            mediaSettings.Close();
        isDragging = true;
        if (puppetBrain != null)
            puppetBrain.BeginManualDrag();

        // Keep the clicked offset so grabbing during KeepDistance does not snap the puppet.
        offset = transform.position - new Vector3(cursorWorldPoint.x, cursorWorldPoint.y, transform.position.z);
    }

    private void UpdateDraggedPosition()
    {
        CalculateScreenBounds();
        Vector2 mouseWorld = GetCursorWorldPoint();
        Vector3 newPos = new Vector3(mouseWorld.x, mouseWorld.y, transform.position.z) + offset;

        // 核心魔法：使用 Mathf.Clamp 将坐标死死限制在刚才计算的屏幕边界内
        newPos.x = Mathf.Clamp(newPos.x, minX, maxX);
        newPos.y = Mathf.Clamp(newPos.y, minY, maxY);

        if (oracleArm != null && oracleArm.isActiveAndEnabled && oracleArm.puppetBody == transform)
        {
            DragRequestCount++;
            LastRequestedPosition = newPos;
            oracleArm.RequestDragPosition(newPos);
        }
        else
        {
            DragRequestCount++;
            LastRequestedPosition = newPos;
            transform.position = newPos;
        }
    }

    void OnMouseUp()
    {
        if (isDragging)
            UpdateDraggedPosition();
        EndDrag();
    }

    private void Update()
    {
        // The transparent desktop window becomes interactive around the pet,
        // so grab presses still work while KeepDistance is moving the body.
        if (!isDragging && Input.GetMouseButtonDown(0) && IsCursorWithinGrabRadius)
            BeginDrag(GetCursorWorldPoint());

        if (!isDragging)
            return;

        if (!Input.GetMouseButton(0))
        {
            UpdateDraggedPosition();
            EndDrag();
            return;
        }

        // Continue sampling after the pointer leaves the puppet collider. Unity's
        // OnMouseDrag callback can stop at that boundary, while a desktop drag must
        // keep driving the arm until the button is released.
        UpdateDraggedPosition();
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
        EndDrag();
    }

    private void EndDrag()
    {
        if (!isDragging)
            return;

        isDragging = false;
        if (puppetBrain != null)
            puppetBrain.EndManualDrag();
    }
}
