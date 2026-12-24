using System.Drawing;
using PaletteNudge.Strings;

namespace PaletteNudge.Shell;

/// <summary>트레이 아이콘이 보이는 상태 세 가지(FR-022).</summary>
internal enum TrayState
{
    /// <summary>CSP를 찾았고 활성 창이라 슬롯이 동작한다.</summary>
    Normal,

    /// <summary>CSP를 찾는 중이거나, 실행 중이 아니거나, 활성 창이 아니다.</summary>
    Waiting,

    /// <summary>CSP를 찾지 못했거나 권한 차이로 키를 보낼 수 없다(FR-008).</summary>
    Caution,
}

/// <summary>
/// 트레이 아이콘의 상태와 모양을 정한다(FR-022). 아이콘 그림이 생기기 전까지 Windows 기본 아이콘을 쓰고,
/// 상태와 아이콘을 잇는 곳은 이 클래스 한 곳이다(main-app design 6.3절).
/// </summary>
internal sealed class TrayStatusViewModel
{
    private bool? _isCspFound;
    private bool _isCspActive;
    private bool _blocksKeys;

    /// <summary>상태가 바뀌었다.</summary>
    public event EventHandler? Changed;

    public TrayState State { get; private set; } = TrayState.Waiting;

    /// <summary>아이콘에 마우스를 올렸을 때의 문구.</summary>
    public string Text => State switch
    {
        TrayState.Normal => Ui.Get("tray.state.normal"),
        TrayState.Caution => Ui.Get("tray.state.caution"),
        _ => Ui.Get("tray.state.waiting"),
    };

    /// <summary>나중에 그림을 넣을 때 이 한 곳만 바꾼다.</summary>
    public Icon Icon => State switch
    {
        TrayState.Normal => SystemIcons.Information,
        TrayState.Caution => SystemIcons.Warning,
        _ => SystemIcons.Application,
    };

    /// <param name="isFound">CSP 설치를 찾았으면 true, 찾지 못했으면 false, 찾는 중이면 null.</param>
    public void SetCspFound(bool? isFound)
    {
        _isCspFound = isFound;
        Update();
    }

    public void SetCspActive(bool isActive)
    {
        _isCspActive = isActive;
        Update();
    }

    public void SetKeysBlocked(bool blocksKeys)
    {
        _blocksKeys = blocksKeys;
        Update();
    }

    private void Update()
    {
        var state = (_isCspFound, _isCspActive, _blocksKeys) switch
        {
            (false, _, _) or (_, _, true) => TrayState.Caution,
            (true, true, _) => TrayState.Normal,
            _ => TrayState.Waiting,
        };
        if (state != State)
        {
            State = state;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
