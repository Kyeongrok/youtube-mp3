using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using YoutubeMp3.Forms.ViewModels;

namespace YoutubeMp3.Forms.UI.Views;

public partial class PlayerView : UserControl
{
    // 물결(ripple) 원의 기본 반지름. 클릭 지점에서 이만큼 크기로 시작해 행 전체를 덮을 때까지 커진다.
    private const double RippleRadius = 10;

    private Point _dragStart;
    private PlaylistItem? _dragItem;

    // 좌/우 방향키 한 번에 앞/뒤로 옮기는 양.
    private const double ArrowSeekSeconds = 10;

    private Window? _hostWindow;

    public PlayerView()
    {
        InitializeComponent();

        // 추출이 끝난 곡이 맨 아래에 붙으면 그 곡이 보이도록 내려 준다.
        // 플레이어 화면으로 막 넘어오는 중일 수 있어 배치가 끝난 뒤에 스크롤한다.
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is PlayerViewModel oldViewModel)
                oldViewModel.RevealRequested -= OnRevealRequested;
            if (e.NewValue is PlayerViewModel newViewModel)
                newViewModel.RevealRequested += OnRevealRequested;
        };

        // 목록·진행바 어디에 포커스가 있든(또는 없든) 방향키가 먹도록 창 단위로 받는다.
        // 플레이어 화면이 떠 있는 동안에만 연결해 다른 화면의 방향키를 가로채지 않는다.
        Loaded += (_, _) =>
        {
            _hostWindow = Window.GetWindow(this);
            if (_hostWindow is not null)
                _hostWindow.PreviewKeyDown += OnWindowPreviewKeyDown;
        };
        Unloaded += (_, _) =>
        {
            if (_hostWindow is not null)
                _hostWindow.PreviewKeyDown -= OnWindowPreviewKeyDown;
            _hostWindow = null;
        };
    }

    private void OnRevealRequested(PlaylistItem item) =>
        Dispatcher.BeginInvoke(() => PlaylistBox.ScrollIntoView(item), System.Windows.Threading.DispatcherPriority.ContextIdle);

    // 음량 슬라이더 위에서 휠 한 칸에 5씩 올리고 내린다.
    // 보기 드롭다운에서 하나를 고르면 메뉴를 닫는다(보기 전환은 Command가 한다).
    private void OnLibraryViewClick(object sender, RoutedEventArgs e) => LibraryViewToggle.IsChecked = false;

    private void OnVolumeMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (DataContext is PlayerViewModel viewModel)
            viewModel.ChangePlaybackVolumeBy(e.Delta > 0 ? 5 : -5);
        e.Handled = true;
    }

    // ── 저장한 재생목록 ─────────────────────────────────────────

    // 곡 우클릭 메뉴를 열 때 「재생목록에 추가」 하위 항목을 지금 저장된 재생목록으로 채운다.
    // 재생목록이 없어도 「+ 새 재생목록」은 늘 있어 바로 만들어 넣을 수 있다.
    private void OnListContextMenuOpened(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PlayerViewModel viewModel)
            return;

        AddToPlaylistMenu.Items.Clear();
        AddToPlaylistMenu.IsEnabled = PlaylistBox.SelectedItems.Count > 0;
        // 보고 있는 재생목록은 빼고, 지금 재생 중인 재생목록은 ▶로 표시해 맨 위에 둔다(넣으면 재생이 끊기지 않고 차례가 오면 나온다).
        var targets = viewModel.SavedPlaylists
            .Where(p => !ReferenceEquals(p, viewModel.ViewedPlaylist))
            .OrderByDescending(p => ReferenceEquals(p, viewModel.PlayingPlaylist))
            .ToList();
        foreach (var playlist in targets)
        {
            var playing = ReferenceEquals(playlist, viewModel.PlayingPlaylist) ? "▶ " : "";
            AddToPlaylistMenu.Items.Add(CreateMenuItem($"{playing}{playlist.Name} ({playlist.Paths.Count}곡)",
                () => viewModel.AddSelectionToSavedPlaylist(playlist)));
        }

        if (targets.Count > 0)
            AddToPlaylistMenu.Items.Add(new Separator());
        AddToPlaylistMenu.Items.Add(CreateMenuItem("+ 새 재생목록", viewModel.AddSelectionToNewPlaylist));
    }

    // 아래쪽 「재생목록」 버튼: 저장한 재생목록마다 보기·처음부터 재생·이름 바꾸기·삭제, 맨 아래에 새 재생목록.
    private void OnSavedPlaylistsClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PlayerViewModel viewModel || sender is not Button button)
            return;

        var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Top };
        // 코드로 만든 메뉴는 이 화면의 리소스를 물려받지 않으므로 다크 메뉴 스타일을 직접 붙인다.
        menu.Resources.MergedDictionaries.Add(Resources);
        if (viewModel.SavedPlaylists.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = "저장한 재생목록이 없습니다", IsEnabled = false });
        }

        foreach (var playlist in viewModel.SavedPlaylists)
        {
            var item = new MenuItem { Header = $"{playlist.Name} ({playlist.Paths.Count}곡)" };
            item.Items.Add(CreateMenuItem("보기(재생은 그대로)", () => viewModel.ShowSavedPlaylist(playlist)));
            item.Items.Add(CreateMenuItem("처음부터 재생", () => viewModel.OpenSavedPlaylist(playlist)));
            item.Items.Add(CreateMenuItem("이름 바꾸기", () => viewModel.RenameSavedPlaylist(playlist)));
            item.Items.Add(CreateMenuItem("삭제", () => viewModel.DeleteSavedPlaylist(playlist)));
            menu.Items.Add(item);
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("+ 새 재생목록", viewModel.CreateEmptyPlaylist));
        menu.IsOpen = true;
    }

    private static MenuItem CreateMenuItem(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }

    // ── 키보드: ← 10초 뒤로, → 10초 앞으로 ─────────────────────────

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Right) || !IsVisible || DataContext is not PlayerViewModel viewModel)
            return;

        // 글자 입력 중이면 커서 이동이 우선이다.
        if (Keyboard.FocusedElement is TextBoxBase)
            return;

        viewModel.SeekBy(e.Key == Key.Right ? ArrowSeekSeconds : -ArrowSeekSeconds);
        e.Handled = true; // 진행바·목록이 방향키를 따로 처리하지 않게 한다.
    }

    // ── 드롭: 외부 파일 추가 / 내부 순서 변경 ────────────────────

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effects = DragDropEffects.Copy;      // 탐색기에서 파일 추가
        else if (e.Data.GetDataPresent(typeof(PlaylistItem)))
            e.Effects = DragDropEffects.Move;      // 목록 내 순서 변경
        else
            e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DataContext is not PlayerViewModel viewModel)
            return;

        if (e.Data.GetDataPresent(DataFormats.FileDrop) &&
            e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            viewModel.AddFiles(paths);
            return;
        }

        if (e.Data.GetDataPresent(typeof(PlaylistItem)) &&
            e.Data.GetData(typeof(PlaylistItem)) is PlaylistItem dragged)
        {
            var target = ItemUnderPoint(e.GetPosition(PlaylistBox));
            viewModel.MoveItem(dragged, target);
        }
    }

    // ── 목록 내 드래그로 순서 변경 시작 ──────────────────────────

    private void OnListPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _dragItem = ItemFromElement(e.OriginalSource as DependencyObject);
    }

    private void OnListPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragItem is null)
            return;

        var pos = e.GetPosition(null);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var item = _dragItem;
        _dragItem = null;
        DragDrop.DoDragDrop(PlaylistBox, item, DragDropEffects.Move);
    }

    // 우클릭 위치의 곡을 먼저 선택해 둬야 컨텍스트 메뉴의 삭제/볼륨 조정이 그 곡에 적용된다
    // (ListBoxItem은 왼쪽 버튼에만 기본 선택 처리를 한다).
    private void OnListPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not PlayerViewModel viewModel)
            return;

        // 이미 여러 곡을 골라 둔 상태에서 그중 하나를 우클릭하면 선택을 그대로 둬 메뉴가 전체에 적용되게 한다.
        var item = ItemFromElement(e.OriginalSource as DependencyObject);
        if (item is not null && !PlaylistBox.SelectedItems.Contains(item))
            viewModel.SelectedItem = item;
    }

    // ListBox.SelectedItems는 바인딩이 안 되므로 바뀔 때마다 VM에 넘긴다.
    private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is PlayerViewModel viewModel)
            viewModel.SetSelection(PlaylistBox.SelectedItems.OfType<PlaylistItem>());
    }

    // Delete 키: 선택한 곡(들)을 재생목록에서 뺀다(파일은 지우지 않는다).
    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || DataContext is not PlayerViewModel viewModel)
            return;

        viewModel.RemoveSelectedCommand.Execute(null);
        e.Handled = true;
    }

    private void OnItemDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not PlayerViewModel viewModel || viewModel.SelectedItem is null)
            return;

        if (ContainerFromElement(e.OriginalSource as DependencyObject) is { } container)
            PlayRipple(container, e.GetPosition(container));

        viewModel.PlayItemCommand.Execute(viewModel.SelectedItem);
    }

    // 클릭한 지점에서 원이 퍼지며 사라진다(머티리얼 ripple). 재생이 시작됐다는 즉각적인 반응.
    private static void PlayRipple(ListBoxItem container, Point center)
    {
        if (container.Template?.FindName("Ripple", container) is not Ellipse ripple)
            return;

        // 템플릿 안에 둔 Freezable은 얼어 있어 애니메이션을 걸 수 없다. 매번 새 변환을 붙인다.
        var scale = new ScaleTransform(0, 0);
        ripple.RenderTransform = scale;

        Canvas.SetLeft(ripple, center.X - RippleRadius);
        Canvas.SetTop(ripple, center.Y - RippleRadius);

        // 클릭 지점에서 가장 먼 모서리까지 덮을 만큼 키운다.
        var dx = Math.Max(center.X, container.ActualWidth - center.X);
        var dy = Math.Max(center.Y, container.ActualHeight - center.Y);
        var target = Math.Sqrt((dx * dx) + (dy * dy)) / RippleRadius;

        var duration = new Duration(TimeSpan.FromMilliseconds(900));
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var grow = new DoubleAnimation(0, target, duration) { EasingFunction = ease };

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        ripple.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.35, 0, duration) { EasingFunction = ease });
    }

    // ── 진행바 탐색: 잡고 있는 동안 타이머가 위치를 덮어쓰지 않게 ──

    private void OnSeekStart(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PlayerViewModel viewModel)
            viewModel.IsSeeking = true;
    }

    private void OnSeekEnd(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PlayerViewModel viewModel)
            viewModel.IsSeeking = false;
    }

    // ── 헬퍼 ─────────────────────────────────────────────────────

    private static PlaylistItem? ItemFromElement(DependencyObject? source) =>
        ContainerFromElement(source)?.DataContext as PlaylistItem;

    private static ListBoxItem? ContainerFromElement(DependencyObject? source)
    {
        while (source is not null and not ListBoxItem)
            source = VisualTreeHelper.GetParent(source);
        return source as ListBoxItem;
    }

    private PlaylistItem? ItemUnderPoint(Point point)
    {
        var hit = VisualTreeHelper.HitTest(PlaylistBox, point);
        return ItemFromElement(hit?.VisualHit);
    }
}
