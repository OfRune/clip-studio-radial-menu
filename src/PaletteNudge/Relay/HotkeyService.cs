namespace PaletteNudge.Relay;

/// <summary>
/// 정한 키를 CSP가 활성 창인 동안만 Windows에 등록해서 받는다(FR-005, FR-007).
/// 키마다 부르는 쪽이 정한 번호로 구분하므로 바로 실행 키가 아닌 키도 더할 수 있다.
/// </summary>
/// <param name="register">번호와 가상 키 코드로 등록한다. 등록했으면 null, 아니면 Windows 오류 코드를 돌려준다.</param>
/// <param name="unregister">번호의 등록을 푼다.</param>
internal sealed class HotkeyService(Func<int, int, int?> register, Action<int> unregister)
{
    private readonly SortedDictionary<int, int> _keys = [];
    private readonly SortedSet<int> _registered = [];
    private bool _isActive;

    /// <summary>등록한 키가 눌렸다. 값은 번호다.</summary>
    public event Action<int>? Pressed;

    /// <summary>등록을 시도했다. 값은 번호와 Windows 오류 코드(성공하면 null)다.</summary>
    public event Action<int, int?>? RegistrationTried;

    /// <summary>지금 Windows에 등록되어 있는 번호.</summary>
    public IReadOnlyCollection<int> Registered => _registered;

    /// <param name="id">번호.</param>
    /// <param name="virtualKey">받을 키. 받지 않으려면 null.</param>
    public void SetKey(int id, int? virtualKey)
    {
        // 연결만 바뀌어도 불리므로, 같은 키면 등록을 풀었다 다시 하지 않는다
        if (virtualKey == (_keys.TryGetValue(id, out var current) ? current : null))
        {
            return;
        }

        if (_registered.Remove(id))
        {
            unregister(id);
        }

        _keys.Remove(id);
        if (virtualKey is { } key)
        {
            _keys[id] = key;
            if (_isActive)
            {
                Register(id, key);
            }
        }
    }

    /// <summary>CSP가 활성 창이 되면 모두 등록하고, 아니게 되면 모두 푼다.</summary>
    public void SetActive(bool isActive)
    {
        if (isActive == _isActive)
        {
            return;
        }

        _isActive = isActive;
        if (isActive)
        {
            foreach (var (id, key) in _keys)
            {
                Register(id, key);
            }

            return;
        }

        foreach (var id in _registered)
        {
            unregister(id);
        }

        _registered.Clear();
    }

    /// <summary>창이 받은 메시지의 번호를 넘긴다. 이미 등록을 푼 키의 늦은 메시지는 버린다.</summary>
    public void OnMessage(int id)
    {
        if (_registered.Contains(id))
        {
            Pressed?.Invoke(id);
        }
    }

    private void Register(int id, int key)
    {
        var errorCode = register(id, key);
        if (errorCode is null)
        {
            _registered.Add(id);
        }

        RegistrationTried?.Invoke(id, errorCode);
    }
}
