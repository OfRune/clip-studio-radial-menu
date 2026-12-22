using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using PaletteNudge.Features;
using PaletteNudge.Slots;

namespace PaletteNudge.Views;

/// <summary>
/// 슬롯 줄의 "기능 고르기"로 여는 목록(shortcut-mapping FR-003, D17). 기능을 골라 연결 버튼이나 Enter, 두 번 누르기로 그 슬롯에 연결하고 닫는다.
/// Esc나 창 밖을 누르면 연결하지 않고 닫는다.
/// </summary>
public partial class FeaturePickerWindow : Window
{
    private readonly SlotListViewModel _slots;
    private readonly SlotRow _slot;
    private readonly FeatureListViewModel _features;
    private bool _isClosing;
    private bool _linksOnClose;

    internal FeaturePickerWindow(SlotListViewModel slots, SlotRow slot, FeatureListViewModel features)
    {
        InitializeComponent();
        (_slots, _slot, _features) = (slots, slot, features);
        Title = slot.FeatureTitle;
        DataContext = features;
        features.SearchText = "";
        slots.SelectFeature(null);
        ShowRows();
        features.PropertyChanged += OnFeaturesChanged;
        slots.PropertyChanged += OnSlotsChanged;
        Deactivated += (_, _) => CloseOnce();
        Loaded += (_, _) => SearchBox.Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _isClosing = true;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _features.PropertyChanged -= OnFeaturesChanged;
        _slots.PropertyChanged -= OnSlotsChanged;
        if (_linksOnClose)
        {
            _slots.LinkPickedFeature(_slot);
        }

        _slots.SelectFeature(null);
        base.OnClosed(e);
    }

    private void OnFeaturesChanged(object? sender, PropertyChangedEventArgs e) => ShowRows();

    private void OnSlotsChanged(object? sender, PropertyChangedEventArgs e) => ShowGuide();

    /// <summary>찾을 때마다 새 목록이 오므로 묶음을 다시 정한다.</summary>
    private void ShowRows()
    {
        var view = new ListCollectionView(_features.Rows.ToList());
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(FeatureRow.Group)));
        List.ItemsSource = view;
        ShowGuide();
    }

    private void ShowGuide()
    {
        GuideText.Text = _slots.FeatureGuideText;
        LinkButton.IsEnabled = _slots.CanPickFeature;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) => _slots.SelectFeature(List.SelectedItem as FeatureRow);

    private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(List, source) is ListBoxItem)
        {
            Link();
        }
    }

    private void OnLinkClick(object sender, RoutedEventArgs e) => Link();

    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseOnce();

    // 대화 상자로 띄우지 않은 창은 IsCancel로 닫히지 않으므로 Esc를 직접 받는다. 검색 칸에 글자를 쓰는 중이어도 닫는다
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseOnce();
        }
    }

    private void Link()
    {
        if (_slots.CanPickFeature && !_isClosing)
        {
            _linksOnClose = true;
            Close();
        }
    }

    private void CloseOnce()
    {
        if (!_isClosing)
        {
            Close();
        }
    }
}
