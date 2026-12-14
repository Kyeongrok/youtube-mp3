using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using YoutubeMp3.Forms.ViewModels;

namespace YoutubeMp3.Forms.UI.Views;

/// <summary>햄버거 메뉴 「재생목록 관리」: 저장한 재생목록을 보고 새로 만들기·열기·이름 바꾸기·삭제를 한다.</summary>
public partial class PlaylistManagerDialog : Window
{
    /// <summary>선택한 재생목록이 있을 때만 버튼을 켜는 변환기.</summary>
    public static readonly IValueConverter NotNull = new NotNullConverter();

    private readonly PlayerViewModel _player;

    public PlaylistManagerDialog(PlayerViewModel player)
    {
        InitializeComponent();
        _player = player;
        DataContext = player;
        Loaded += (_, _) =>
        {
            if (PlaylistList.Items.Count > 0)
                PlaylistList.SelectedIndex = 0;
            PlaylistList.Focus();
        };
    }

    /// <summary>창을 띄우고, 재생목록을 열어 재생을 시작했으면 true를 돌려준다(그때 플레이어 화면으로 옮긴다).</summary>
    public static bool Show(Window? owner, PlayerViewModel player)
    {
        var dialog = new PlaylistManagerDialog(player);
        if (owner is not null)
            dialog.Owner = owner;
        dialog.ShowDialog();
        return dialog._opened;
    }

    private bool _opened;

    private SavedPlaylist? Selected => PlaylistList.SelectedItem as SavedPlaylist;

    private void OnCreateClick(object sender, RoutedEventArgs e)
    {
        var created = _player.CreatePlaylist();
        if (created is null)
            return;
        PlaylistList.SelectedItem = created;
        PlaylistList.ScrollIntoView(created);
    }

    private void OnOpenClick(object sender, RoutedEventArgs e) => OpenSelected();

    private void OnListDoubleClick(object sender, MouseButtonEventArgs e) => OpenSelected();

    private void OpenSelected()
    {
        if (Selected is not { } playlist)
            return;
        if (playlist.Count == 0)
        {
            MessageBox.Show(this, $"'{playlist.Name}'은(는) 빈 재생목록입니다.\n플레이어에서 곡을 우클릭해 「재생목록에 추가」로 넣으세요.",
                "재생목록 관리", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _player.OpenSavedPlaylist(playlist);
        // 파일이 모두 없어졌으면 열리지 않으므로 창을 그대로 둔다(안내는 플레이어 상태 줄에 나온다).
        if (_player.Playlist.Count > 0)
        {
            _opened = true;
            Close();
        }
    }

    private void OnRenameClick(object sender, RoutedEventArgs e)
    {
        if (Selected is { } playlist)
            _player.RenameSavedPlaylist(playlist);
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e) => DeleteSelected();

    private void DeleteSelected()
    {
        if (Selected is not { } playlist)
            return;
        var index = PlaylistList.SelectedIndex;
        _player.DeleteSavedPlaylist(playlist);
        // 지운 뒤에도 바로 이어서 고를 수 있게 근처 항목을 선택해 둔다.
        if (PlaylistList.Items.Count > 0)
            PlaylistList.SelectedIndex = Math.Min(index, PlaylistList.Items.Count - 1);
    }

    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.F2 when Selected is { } playlist:
                _player.RenameSavedPlaylist(playlist);
                e.Handled = true;
                break;
            case Key.Delete:
                DeleteSelected();
                e.Handled = true;
                break;
            case Key.Enter:
                OpenSelected();
                e.Handled = true;
                break;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private sealed class NotNullConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not null;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
