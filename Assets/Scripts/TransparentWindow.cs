using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;

public class TransparentWindow : MonoBehaviour
{
    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, uint dwNewLong);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("Dwmapi.dll")]
    private static extern uint DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS margins);

    // 【新增】用于强制修改窗口位置和大小的 API
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    private struct MARGINS
    {
        public int cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight;
    }

    const int GWL_STYLE = -16;
    const uint WS_POPUP = 0x80000000;
    const uint WS_VISIBLE = 0x10000000;

    const int GWL_EXSTYLE = -20;
    const uint WS_EX_LAYERED = 0x00080000;
    const uint WS_EX_TRANSPARENT = 0x00000020;

    // 【新增】表示将窗口置于最顶层的句柄
    private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const uint SWP_NO_SIZE_MOVE_OR_ACTIVATE = 0x0013;

    private IntPtr hWnd;
    private Camera mainCam;
    private PuppetDrag puppetDrag;
    private SSRoomPearls roomPearls;
    private ShowMediaSettings mediaSettings;
    private bool isClickThrough = false;
    private bool alwaysOnTop = true;

    IEnumerator Start()
    {
        Application.runInBackground = true;
        mainCam = Camera.main;
        puppetDrag = FindAnyObjectByType<PuppetDrag>();
        roomPearls = FindAnyObjectByType<SSRoomPearls>();
        mediaSettings = FindAnyObjectByType<ShowMediaSettings>();

        // 【新增】强制让 Unity 的内部渲染分辨率等于你物理显示器的分辨率
        int screenWidth = Screen.currentResolution.width;
        int screenHeight = Screen.currentResolution.height;
        Screen.SetResolution(screenWidth, screenHeight, FullScreenMode.Windowed);

#if !UNITY_EDITOR
        // Unity applies Screen.SetResolution at the end of the frame. Set the
        // native frame afterwards, against this player's own window.
        using (var process = System.Diagnostics.Process.GetCurrentProcess())
        {
            do
            {
                yield return null;
                process.Refresh();
                hWnd = process.MainWindowHandle;
            } while (hWnd == IntPtr.Zero);
        }

        SetWindowLong(hWnd, GWL_STYLE, WS_POPUP | WS_VISIBLE);
        SetWindowLong(hWnd, GWL_EXSTYLE, WS_EX_LAYERED);
        SetWindowPos(hWnd, alwaysOnTop ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0,
            screenWidth, screenHeight, SWP_FRAMECHANGED);

        MARGINS margins = new MARGINS { cxLeftWidth = -1 };
        DwmExtendFrameIntoClientArea(hWnd, ref margins);
#else
        yield break;
#endif
    }

    internal void SetAlwaysOnTop(bool value)
    {
        alwaysOnTop = value;
        if (hWnd != IntPtr.Zero)
            SetWindowPos(hWnd, alwaysOnTop ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0,
                SWP_NO_SIZE_MOVE_OR_ACTIVATE);
    }

    void Update()
    {
#if !UNITY_EDITOR
        if (hWnd != IntPtr.Zero)
        {
            Vector2 mousePos = mainCam.ScreenToWorldPoint(Input.mousePosition);
            Collider2D hit = Physics2D.OverlapPoint(mousePos);

            bool inPuppetGrabArea = puppetDrag != null && puppetDrag.IsCursorWithinGrabRadius;
            bool inPearlGrabArea = roomPearls != null && roomPearls.CanGrabAt(mousePos);
            bool inProjection = mediaSettings != null && mediaSettings.ContainsPointer(Input.mousePosition);
            bool inStudy = roomPearls != null && roomPearls.Study != null &&
                           roomPearls.Study.ContainsPointer(Input.mousePosition);
            bool inProjectionTrigger = mediaSettings != null && mediaSettings.ContainsPuppet(Input.mousePosition);
            bool holdingButton = Input.GetMouseButton(0) || Input.GetMouseButton(1);
            if (hit != null || inPuppetGrabArea || inPearlGrabArea || inProjection || inStudy || inProjectionTrigger ||
                (!isClickThrough && holdingButton))
            {
                if (isClickThrough)
                {
                    SetClickThrough(false);
                    isClickThrough = false;
                }
            }
            else
            {
                if (!isClickThrough)
                {
                    SetClickThrough(true);
                    isClickThrough = true;
                }
            }
        }
#endif
    }

    private void SetClickThrough(bool clickThrough)
    {
        uint exStyle = (uint)GetWindowLong(hWnd, GWL_EXSTYLE);
        if (clickThrough)
        {
            SetWindowLong(hWnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT);
        }
        else
        {
            SetWindowLong(hWnd, GWL_EXSTYLE, exStyle & ~WS_EX_TRANSPARENT);
        }
    }
}
