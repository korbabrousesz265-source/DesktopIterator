using UnityEngine;
using Mode = SSOraclePetBrain.BehaviorMode;

[DefaultExecutionOrder(150)]
[RequireComponent(typeof(SSOraclePetBrain))]
public sealed class OracleDialogue : MonoBehaviour
{
    private const string IntroducedKey = "Dialogue.Introduced";
    private const string DefaultAddress = "公民";
    private static readonly string[] FirstVisit =
    {
        "……{address}。请稍候。我得再核对一次。",
        "城里最后一盏灯熄灭的时候，我还在替你们计算。\n如你所见，我仍在计算。"
    };
    private static readonly string[] ReturnVisit = { "你回来了，{address}。上次那项计算还在继续。" };
    private static readonly string[] Remarks =
    {
        "我在听，{address}。",
        "你们在我的城市里建了那么多座庙。\n到头来，还是喜欢亲自来问我。",
        "你想知道答案？我也想。\n我们在这一点上，倒是难得地意见一致。",
        "{address}，你大可在这里坐一会儿。\n我并没有说你必须离开。"
    };
    private static readonly string[] Moved =
    {
        "{address}，下一次，指出位置就够了。",
        "这具人偶只占我极小的一部分。\n很遗憾，恰好是能感觉到你在拉扯的那部分。"
    };
    private static readonly string[] Pearls =
    {
        "那一颗的位置是有意义的，{address}。",
        "是的，它们看起来都一样。\n这正是我把它们分开放置的缘故。"
    };

    [SerializeField] private string address = DefaultAddress;
    private SSOraclePetBrain brain;
    private SSRoomPearls room;
    private DialogueHud hud;
    private Mode previousMode;
    private bool heldMarble;
    private bool welcomePending;
    private bool introducing;
    private float welcomeTime;
    private float nextAmbient;
    private float nextMove;
    private float nextPearl;
    private float lastTap;
    private int taps;
    private int remarks;
    private int moves;
    private int pearls;

    private void Awake()
    {
        brain = GetComponent<SSOraclePetBrain>();
        room = GetComponent<SSRoomPearls>();
        hud = new DialogueHud(transform);
    }

    private void Start()
    {
        previousMode = brain.Mode;
        welcomePending = true;
        welcomeTime = Time.unscaledTime + 1.25f;
    }

    private void LateUpdate()
    {
        Mode before = previousMode;
        previousMode = brain.Mode;
        bool released = heldMarble && (room == null || !room.OwnsPress);
        heldMarble = room != null && room.HeldPearlNumber > 0;
        if (brain.Mode == Mode.ShowMedia || Input.GetKeyDown(KeyCode.Escape))
        {
            Cancel();
            return;
        }

        float now = Time.unscaledTime;
        if (hud.Playing)
        {
            hud.Advance(Time.unscaledDeltaTime);
            if (!hud.Playing && introducing)
            {
                PlayerPrefs.SetInt(IntroducedKey, 1);
                PlayerPrefs.Save();
                introducing = false;
            }
        }

        if (brain.IsBeingDragged || heldMarble)
            return;
        if (welcomePending && now >= welcomeTime)
        {
            Welcome();
            return;
        }
        if (released && now >= nextPearl)
        {
            Speak(Pearls[pearls++ % Pearls.Length]);
            nextPearl = now + 6f;
            return;
        }
        if (hud.Playing || welcomePending || now < nextAmbient || !brain.ReactToPointer)
            return;
        if (brain.Mode == Mode.KeepDistance && before != Mode.KeepDistance)
            Speak("看得见，{address}。再近些，我反倒看不见了。");
        else if (before == Mode.Meditate && brain.Mode == Mode.Investigate)
            Speak("……我没有睡着。\n闭上这双眼睛，能少处理一点无关紧要的东西。");
    }

    internal void OnGesture(bool moved)
    {
        if (!isActiveAndEnabled || brain.Mode == Mode.ShowMedia)
            return;
        float now = Time.unscaledTime;
        if (moved)
        {
            if (now >= nextMove)
            {
                Speak(Moved[moves++ % Moved.Length]);
                nextMove = now + 6f;
            }
            return;
        }
        if (welcomePending)
        {
            Welcome();
            return;
        }
        if (now - lastTap < 0.4f)
            return;
        taps = now - lastTap < 4f ? taps + 1 : 1;
        lastTap = now;
        if (taps == 1)
            Speak(Remarks[remarks++ % Remarks.Length]);
        else if (taps == 2)
            Speak("是的。我第一次就注意到你了。");
        else if (taps == 3)
            Speak("……{address}。你究竟打算让我数到几？");
    }

    private void Welcome()
    {
        bool first = PlayerPrefs.GetInt(IntroducedKey, 0) == 0;
        Speak(first ? FirstVisit : ReturnVisit);
        introducing = first;
    }

    private void Speak(params string[] lines)
    {
        welcomePending = false;
        introducing = false;
        nextAmbient = Time.unscaledTime + 15f;
        hud.Play(lines, string.IsNullOrWhiteSpace(address) ? DefaultAddress : address.Trim());
    }

    private void Cancel()
    {
        welcomePending = introducing = false;
        taps = 0;
        hud.Stop();
    }

    private void OnDisable() => Cancel();
    private void OnDestroy() => hud.Dispose();
}
