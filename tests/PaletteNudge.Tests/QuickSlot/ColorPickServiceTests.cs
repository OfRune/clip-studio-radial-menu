using PaletteNudge.Features;
using PaletteNudge.Logging;
using PaletteNudge.QuickSlot;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.QuickSlot;

/// <summary>화면색 추출 단축키와 클릭 한 번으로 색을 정하는 순서(ui-ux FR-050).</summary>
public sealed class ColorPickServiceTests : ILog
{
    private readonly List<string> _steps = [];
    private readonly HashSet<int> _down = [];
    private readonly List<string> _logged = [];
    private (KeySequence? Keys, string Problem) _keys = (new KeySequence("화면색 추출", ['K']), "");
    private int _buttonChecksLeft;
    private bool _isCspActive = true;
    private bool _isOpen = true;
    private SendResult _result = SendResult.Sent;
    private Action _onDelay = () => { };

    [Fact]
    public async Task 단축키를_보내고_50밀리초_뒤에_그_자리를_한_번_클릭한다()
    {
        Assert.Equal("", await PickAsync());

        Assert.Equal(["보냄 화면색 추출", "기다림 50", "클릭 (30, 40)"], _steps);
    }

    [Fact]
    public async Task 단축키가_없으면_보내지_않고_첫_설정_도움을_안내한다()
    {
        _keys = (null, "단축키 없음");

        Assert.Contains("첫 설정 도움을 실행하거나", await PickAsync());

        Assert.Empty(_steps);
        Assert.Contains("단축키 없음", Assert.Single(_logged));
    }

    [Fact]
    public async Task 단축키가_있는데_보낼_수_없으면_이유와_CSP의_단축키_설정을_안내한다()
    {
        _keys = (null, "앱이 보낼 수 없는 키");

        var notice = await PickAsync();

        Assert.Contains("앱이 보낼 수 없는 키", notice);
        Assert.Contains("CSP의 단축키 설정", notice);
        Assert.Empty(_steps);
    }

    [Theory]
    [InlineData(0x10)]
    [InlineData(0x11)]
    [InlineData(0x12)]
    [InlineData(0x5B)]
    [InlineData(0x5C)]
    public async Task 수정키가_눌려_있으면_보내지_않고_이유만_로그에_남긴다(int modifier)
    {
        _down.Add(modifier);

        Assert.Equal("", await PickAsync());

        Assert.Empty(_steps);
        Assert.Contains("수정키", Assert.Single(_logged));
    }

    [Fact]
    public async Task 버튼_상태가_늦게_풀리면_기다렸다_보내고_계속_눌려_있으면_보내지_않는다()
    {
        _buttonChecksLeft = 2;
        await PickAsync();
        Assert.Contains("클릭 (30, 40)", _steps);

        _steps.Clear();
        _buttonChecksLeft = int.MaxValue;
        await PickAsync();
        Assert.DoesNotContain(_steps, step => step.StartsWith("보냄") || step.StartsWith("클릭"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 단축키를_보낸_뒤_원이_닫히거나_CSP가_활성이_아니면_클릭하지_않는다(bool isClosed)
    {
        _onDelay = () => (_isOpen, _isCspActive) = (!isClosed, isClosed);

        await PickAsync();

        Assert.Equal(["보냄 화면색 추출", "기다림 50"], _steps);
    }

    [Fact]
    public async Task 단축키를_보내지_못하면_클릭하지_않는다()
    {
        _result = SendResult.NotActive;

        await PickAsync();

        Assert.Equal(["보냄 화면색 추출"], _steps);
    }

    [Fact]
    public void CSP에_지정된_화면색_추출_단축키를_쓰고_없거나_앱이_받는_키면_이유를_알린다()
    {
        var slots = new SlotListViewModel([new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = 0x74 } }], this);
        (KeySequence? Keys, string Problem) Find(params MenuShortcut[] shortcuts)
        {
            slots.UseFeatures(FeatureDb.BuiltIn, new FeatureKeys(shortcuts, _ => null));
            return slots.FindFeatureKeys(ColorPickService.FeatureId);
        }

        var step = Assert.Single(Find(new MenuShortcut("applicationscreeneyecolorpicker", "K", 3)).Keys!.Steps);
        Assert.Equal(['K'], step.VirtualKeys);
        Assert.Equal([KeySequence.Alt, KeySequence.Shift], step.Modifiers.Order().Reverse());

        Assert.Equal((null, "단축키 없음"), Find());
        var (keys, problem) = Find(new MenuShortcut("applicationscreeneyecolorpicker", "F5", 0));
        Assert.Null(keys);
        Assert.NotEqual("", problem);
    }

    [Theory]
    [InlineData(0, 1920)]
    [InlineData(-1920, 4480)]
    [InlineData(-2560, 5120)]
    public void 클릭_좌표는_Windows가_되돌려도_같은_픽셀이다(int start, int length)
    {
        for (var value = start; value < start + length; value++)
        {
            var absolute = NativeMethods.ToAbsolute(value, start, length);
            Assert.Equal(value, start + (int)((long)absolute * length / 65536));
        }
    }

    void ILog.Write(string type, object data) => _logged.Add($"{type} {data}");

    void ILog.WriteError(string source, Exception error) => _logged.Add(error.ToString());

    private Task<string> PickAsync()
    {
        var service = new ColorPickService(
            () => _keys,
            new QuickSlotProbes(() => _isCspActive, _down.Contains, () => _buttonChecksLeft > 0 && _buttonChecksLeft-- > 0, () => (0, 0)),
            (keys, _) =>
            {
                _steps.Add($"보냄 {keys.Name}");
                return Task.FromResult(_result);
            },
            point =>
            {
                _steps.Add($"클릭 {point}");
                return null;
            },
            time =>
            {
                _steps.Add($"기다림 {time.TotalMilliseconds}");
                _onDelay();
                return Task.CompletedTask;
            },
            this);
        return service.PickAsync((30, 40), () => _isOpen);
    }
}
