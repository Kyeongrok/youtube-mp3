using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using YoutubeMp3.Editor;
using YoutubeMp3.Editor.ViewModels;
using YoutubeMp3.Forms.UI.Views;
using YoutubeMp3.Main.Services;

namespace YoutubeMp3.Forms.ViewModels;

/// <summary>
/// 곡이 끝났을 때 다음에 무엇을 할지 결정하는 반복 모드.
/// ToggleRepeatModeCommand로 이 순서대로 순환한다.
/// </summary>
public enum RepeatMode
{
    /// <summary>목록 끝에 도달하면 처음으로 돌아가 계속 재생한다(기본값).</summary>
    RepeatAll,

    /// <summary>목록을 한 번 끝까지 재생한 뒤 정지한다.</summary>
    StopAfterList,

    /// <summary>현재 곡만 반복 재생한다.</summary>
    RepeatOne,

    /// <summary>다음 곡을 무작위로 고른다.</summary>
    Shuffle,
}

/// <summary>재생목록 한 곡. 현재 재생 곡 표시를 위해 IsCurrent를 관찰 가능하게 둔다.</summary>
public partial class PlaylistItem : ObservableObject
{
    public PlaylistItem(string path)
    {
        _path = path;
        _name = System.IO.Path.GetFileName(path);
        _ = LoadDurationAsync();
    }

    /// <summary>목록 오른쪽 끝에 보이는 곡 길이(예: 3:42). 읽기 전이나 읽지 못하면 빈 문자열.</summary>
    [ObservableProperty]
    private string _durationText = "";

    /// <summary>재생을 시작해 실제 길이를 알게 되면 그 값으로 바꾼다(헤더로 읽은 길이가 틀릴 수 있다).</summary>
    public void SetDuration(TimeSpan duration) => DurationText = TrackDuration.Format(duration);

    private async Task LoadDurationAsync()
    {
        var duration = await TrackDuration.ReadAsync(Path);
        if (duration is { } value && DurationText.Length == 0)
            DurationText = TrackDuration.Format(value);
    }

    [ObservableProperty]
    private string _path;

    [ObservableProperty]
    private string _name;

    /// <summary>전체 곡에 들어온 때. 「최근 추가된 곡」을 이 순서로 보여 준다.</summary>
    public DateTime AddedAt { get; set; }

    // 지금 재생 중인 곡이면 true. 리스트에서 ▶·강조 색으로 구분하는 데 바인딩된다.
    [ObservableProperty]
    private bool _isCurrent;

    /// <summary>디스크에서 파일명을 바꾼 뒤 호출해 목록에 반영한다.</summary>
    public void Rename(string newPath)
    {
        Path = newPath;
        Name = System.IO.Path.GetFileName(newPath);
    }
}

/// <summary>플레이어 목록 위 탭 하나: 「전체 곡」(Playlist가 null) 또는 저장한 재생목록 하나.
/// 탭을 바꿔도 보는 목록만 바뀌고, 재생은 곡을 재생한 탭의 목록에서 계속 이어진다.</summary>
public partial class ListTab : ObservableObject
{
    public ListTab(SavedPlaylist? playlist, ObservableCollection<PlaylistItem> items, string? title = null)
    {
        Playlist = playlist;
        Items = items;
        _title = title;
        if (playlist is not null)
        {
            playlist.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SavedPlaylist.Name))
                    OnPropertyChanged(nameof(Title));
            };
        }
    }

    private readonly string? _title;

    /// <summary>null이면 「전체 곡」 또는 「최근 추가된 곡」(목록 위 드롭다운으로 고른다).</summary>
    public SavedPlaylist? Playlist { get; }

    /// <summary>탭에 보이는 곡들. 곡 객체는 모든 탭이 같은 것을 써서 재생 중 표시·길이가 함께 보인다.</summary>
    public ObservableCollection<PlaylistItem> Items { get; }

    public string Title => Playlist?.Name ?? _title ?? "전체 곡";

    /// <summary>「전체 곡」인지. 드롭다운 메뉴에서 이 줄에만 곡 수를 보인다.</summary>
    public bool IsLibrary => Playlist is null && _title is null;

    /// <summary>드롭다운에서 지금 고른 보기(전체 곡 / 최근 추가된 곡)면 true. 메뉴에 ✓로 표시한다.</summary>
    [ObservableProperty]
    private bool _isViewChosen;

    /// <summary>지금 재생 중인 곡이 이 탭의 목록에서 나왔는지. 탭에 ▶로 표시한다.</summary>
    [ObservableProperty]
    private bool _isPlaying;
}

/// <summary>
/// 드래그앤드롭으로 채우는 재생목록 플레이어. 목록은 앱 데이터 폴더의 텍스트 파일에
/// 저장했다가 다음 실행 때 자동으로 불러온다. 재생은 WPF MediaPlayer로 처리한다.
/// </summary>
public partial class PlayerViewModel : ObservableObject
{
    // 지원 확장자(오디오). 드롭된 폴더는 하위까지 훑어 이 확장자만 담는다.
    private static readonly string[] SupportedExtensions =
        { ".mp3", ".wav", ".m4a", ".aac", ".flac", ".ogg", ".wma" };

    // 재생목록 저장 위치: %AppData%\YoutubeMp3\playlist.txt (한 줄에 경로 하나).
    private static readonly string PlaylistPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "YoutubeMp3", "playlist.txt");

    // 반복 모드 저장 위치: 다음 실행 때도 마지막으로 고른 모드를 그대로 사용한다.
    private static readonly string RepeatModePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "YoutubeMp3", "repeatmode.txt");

    // 곡을 전체 곡에 넣은 때: %AppData%\YoutubeMp3\added.txt (한 줄에 "ticks\t경로"). 「최근 추가된 곡」 순서에 쓴다.
    private static readonly string AddedTimesPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "YoutubeMp3", "added.txt");

    // 「최근 추가된 곡」에 보이는 곡 수(휴대폰 앱과 같다).
    private const int RecentLimit = 50;

    // added.txt에서 읽은 넣은 때. 곡 객체를 만들 때 쓴다.
    private readonly Dictionary<string, DateTime> _addedTimes = new(StringComparer.OrdinalIgnoreCase);

    // 재생 음량 저장 위치: 다음 실행 때도 마지막 음량(0~100)으로 시작한다.
    private static readonly string PlaybackVolumePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "YoutubeMp3", "volume.txt");

    private readonly IFileTransferService _fileTransferService;
    private readonly MediaPlayer _player = new();
    private readonly DispatcherTimer _timer;

    // 컨텍스트 메뉴 "휴대폰 전송"으로 띄운 서버와 QR 창. 같은 곡을 다시 고르면 서버를 그대로 재사용한다.
    private FileTransferSession? _phoneSession;
    private string? _phoneSessionPath;
    private PhoneTransferWindow? _phoneWindow;
    private readonly Random _random = new();
    private PlaylistItem? _current;
    private bool _suppressSeek;

    // ReleaseFile로 미디어를 닫은 상태. 이때 Play()는 소스가 없어 아무 일도 안 하므로 다시 열어야 한다.
    private bool _mediaClosed;

    // 사용자가 진행바를 잡고 있는 동안엔 타이머가 위치를 덮어쓰지 않게 한다.
    public bool IsSeeking { get; set; }

    /// <summary>재생목록 컨텍스트 메뉴에서 "볼륨 조정"을 고르면 해당 파일 경로와 함께 발생한다.
    /// PlayerViewModel은 볼륨 조절 화면을 모르므로, 화면 전환은 이 이벤트를 구독하는 MainWindowViewModel이 맡는다.</summary>
    public event Action<string>? VolumeAdjustRequested;

    /// <summary>재생 조작 위치: Bottom·Top(가로 줄) / Left·Right(세로 막대). 설정 창에서 바꾼다.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsControlsVertical))]
    private string _controlsPosition = "Bottom";

    /// <summary>재생 조작이 세로 막대(왼쪽·오른쪽)인지. 이때는 시간을 진행바 옆에 보여 준다.</summary>
    public bool IsControlsVertical => ControlsPosition is "Left" or "Right";

    public PlayerViewModel(IFileTransferService fileTransferService)
    {
        _fileTransferService = fileTransferService;

        _player.MediaOpened += OnMediaOpened;
        _player.MediaEnded += (_, _) => AdvanceOnMediaEnded();

        // 재생 위치를 주기적으로 진행바에 반영한다.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += OnTick;
        _timer.Start();

        _libraryTab = new ListTab(null, Library) { IsViewChosen = true };
        _recentTab = new ListTab(null, new ObservableCollection<PlaylistItem>(), "최근 추가된 곡");
        LibraryViews = new[] { _libraryTab, _recentTab };
        _libraryView = _libraryTab;
        Tabs.Add(_libraryTab);
        Tabs.Add(_recentTab);
        LoadAddedTimes();
        LoadPlaylist();
        foreach (var saved in SavedPlaylistStore.Load())
            AddSavedPlaylistTab(saved);
        // 예전에는 재생목록을 열면 전체 목록이 그 재생목록으로 바뀌어 곡들이 빠졌다. 재생목록에 든 곡은 전체 곡에도 넣어 되살린다.
        var restored = 0;
        foreach (var tab in SavedTabs)
            foreach (var item in tab.Items)
                if (!Library.Contains(item))
                {
                    Library.Add(item);
                    restored++;
                }
        if (restored > 0 || Library.Any(i => !_addedTimes.ContainsKey(i.Path)))
            SavePlaylist();
        _addedTimes.Clear();
        RefreshRecent();
        Library.CollectionChanged += (_, _) => RefreshRecent();

        _selectedTab = _libraryTab;
        _playlist = Library;
        _queueTab = _libraryTab;
        LoadRepeatMode();
        LoadPlaybackVolume();
        ApplyPlaybackVolume();
    }

    /// <summary>「전체 곡」: 지금까지 넣은 모든 곡(playlist.txt). 저장한 재생목록을 열어도 바뀌지 않는다.</summary>
    public ObservableCollection<PlaylistItem> Library { get; } = new();

    /// <summary>목록 위 탭들: 맨 앞 「전체 곡」, 그 뒤로 저장한 재생목록마다 하나.</summary>
    public ObservableCollection<ListTab> Tabs { get; } = new();

    private readonly ListTab _libraryTab;

    // 「최근 추가된 곡」: 전체 곡을 넣은 때 최신순으로 RecentLimit곡까지. 전체 곡이 바뀔 때마다 맞춘다.
    private readonly ListTab _recentTab;

    /// <summary>목록 위 드롭다운 메뉴의 보기들: 「전체 곡」, 「최근 추가된 곡」.</summary>
    public IReadOnlyList<ListTab> LibraryViews { get; }

    /// <summary>드롭다운 버튼에 보이는 보기. 재생목록 탭을 보고 있어도 마지막으로 고른 보기를 기억한다.</summary>
    [ObservableProperty]
    private ListTab _libraryView;

    /// <summary>지금 드롭다운의 보기(전체 곡 / 최근 추가된 곡)를 보고 있는지. 아니면 재생목록 탭을 보고 있다.</summary>
    public bool IsLibraryViewSelected => SelectedTab?.Playlist is null;

    private bool IsRecentShown => ReferenceEquals(SelectedTab, _recentTab);

    private IEnumerable<ListTab> SavedTabs => Tabs.Where(t => t.Playlist is not null);

    /// <summary>드롭다운 메뉴에서 보기를 고른다.</summary>
    [RelayCommand]
    private void ShowLibraryView(ListTab? view)
    {
        if (view is not null)
            SelectedTab = view;
    }

    // 전체 곡이 바뀌면 「최근 추가된 곡」을 다시 맞춘다. 다시 채우지 않고 옮기기·넣기·빼기만 해 선택이 유지된다.
    private void RefreshRecent()
    {
        var wanted = Library.OrderByDescending(i => i.AddedAt).Take(RecentLimit).ToList();
        var items = _recentTab.Items;
        var keep = wanted.ToHashSet();
        for (var i = items.Count - 1; i >= 0; i--)
            if (!keep.Contains(items[i]))
                items.RemoveAt(i);
        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < items.Count && ReferenceEquals(items[i], wanted[i]))
                continue;
            var at = items.IndexOf(wanted[i]);
            if (at >= 0)
                items.Move(at, i);
            else
                items.Insert(i, wanted[i]);
        }
    }

    // 경로마다 곡 객체 하나. 전체 곡과 재생목록들이 같은 객체를 나눠 쓴다.
    private readonly Dictionary<string, PlaylistItem> _items = new(StringComparer.OrdinalIgnoreCase);

    // 재생을 이어 갈 목록(곡을 재생한 탭). 다른 탭을 보고 있어도 다음 곡은 여기서 고른다.
    private ListTab _queueTab;

    /// <summary>지금 보고 있는 탭.</summary>
    [ObservableProperty]
    private ListTab? _selectedTab;

    /// <summary>화면 목록에 보이는 곡들(지금 보고 있는 탭의 목록).</summary>
    [ObservableProperty]
    private ObservableCollection<PlaylistItem> _playlist;

    /// <summary>지금 보고 있는 재생목록. 「전체 곡」을 보고 있으면 null.</summary>
    public SavedPlaylist? ViewedPlaylist => SelectedTab?.Playlist;

    partial void OnSelectedTabChanged(ListTab? value)
    {
        // 보던 재생목록이 삭제되는 등 선택이 비면 전체 곡으로 돌아간다.
        if (value is null)
        {
            SelectedTab = LibraryView;
            return;
        }

        if (value.Playlist is null)
        {
            LibraryView = value;
            foreach (var view in LibraryViews)
                view.IsViewChosen = ReferenceEquals(view, value);
        }

        OnPropertyChanged(nameof(IsLibraryViewSelected));

        Playlist = value.Items;
        if (_current is not null && Playlist.Contains(_current))
            SelectedItem = _current;
        OnPropertyChanged(nameof(ViewedPlaylist));
    }

    /// <summary>이름을 붙여 저장한 재생목록들. 곡 우클릭 「재생목록에 추가」와 아래쪽 「재생목록」 버튼에서 쓴다.</summary>
    public ObservableCollection<SavedPlaylist> SavedPlaylists { get; } = new();

    private PlaylistItem GetItem(string path)
    {
        if (!_items.TryGetValue(path, out var item))
        {
            item = new PlaylistItem(path) { AddedAt = _addedTimes.TryGetValue(path, out var added) ? added : CreationTime(path) };
            _items[path] = item;
        }

        return item;
    }

    private ListTab TabOf(SavedPlaylist playlist) => Tabs.First(t => ReferenceEquals(t.Playlist, playlist));

    private ListTab? TabOf(ObservableCollection<PlaylistItem> list) => Tabs.FirstOrDefault(t => ReferenceEquals(t.Items, list));

    private void AddSavedPlaylistTab(SavedPlaylist playlist)
    {
        var items = new ObservableCollection<PlaylistItem>();
        foreach (var path in playlist.Paths.Where(File.Exists))
        {
            var item = GetItem(path);
            if (!items.Contains(item))
                items.Add(item);
        }

        SavedPlaylists.Add(playlist);
        Tabs.Add(new ListTab(playlist, items));
    }

    /// <summary>목록이 바뀐 뒤 저장한다: 전체 곡이면 playlist.txt, 재생목록이면 playlists.json.</summary>
    private void Persist(ObservableCollection<PlaylistItem> list)
    {
        var tab = TabOf(list);
        if (tab?.Playlist is null)
        {
            if (ReferenceEquals(list, Library))
                SavePlaylist();
            return;
        }

        tab.Playlist.Paths = list.Select(i => i.Path).ToList();
        tab.Playlist.NotifyCountChanged();
        SavedPlaylistStore.Save(SavedPlaylists);
    }

    private void PersistAll()
    {
        SavePlaylist();
        foreach (var tab in SavedTabs)
        {
            tab.Playlist!.Paths = tab.Items.Select(i => i.Path).ToList();
            tab.Playlist.NotifyCountChanged();
        }

        SavedPlaylistStore.Save(SavedPlaylists);
    }

    private void SetQueue(ListTab tab)
    {
        _queueTab.IsPlaying = false;
        _queueTab = tab;
        _queueTab.IsPlaying = _current is not null;
    }

    private ObservableCollection<PlaylistItem> Queue => _queueTab.Items;

    /// <summary>지금 곡이 나오고 있는 재생목록. 전체 곡에서 재생 중이거나 재생 중인 곡이 없으면 null.</summary>
    public SavedPlaylist? PlayingPlaylist => _current is null ? null : _queueTab.Playlist;

    /// <summary>재생 음량(0~100). 파일 자체를 바꾸는 "볼륨 조정"과 달리 들리는 크기만 바꾼다.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VolumeIcon))]
    private double _playbackVolume = 100;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VolumeIcon))]
    private bool _isMuted;

    public string VolumeIcon => IsMuted || PlaybackVolume <= 0 ? "🔇" : PlaybackVolume < 50 ? "🔉" : "🔊";

    partial void OnPlaybackVolumeChanged(double value)
    {
        // 음소거 중에 슬라이더를 움직이면 소리를 다시 켠다.
        if (IsMuted && value > 0)
            IsMuted = false;
        ApplyPlaybackVolume();
        SavePlaybackVolume();
    }

    partial void OnIsMutedChanged(bool value) => ApplyPlaybackVolume();

    [RelayCommand]
    private void ToggleMute() => IsMuted = !IsMuted;

    /// <summary>마우스 휠 등으로 음량을 delta만큼 올리거나 내린다.</summary>
    public void ChangePlaybackVolumeBy(double delta) =>
        PlaybackVolume = Math.Clamp(PlaybackVolume + delta, 0, 100);

    private void ApplyPlaybackVolume() =>
        _player.Volume = IsMuted ? 0 : PlaybackVolume / 100.0;

    [ObservableProperty]
    private PlaylistItem? _selectedItem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayPauseLabel))]
    private bool _isPlaying;

    [ObservableProperty]
    private string _status = "오디오 파일을 여기로 드래그해 재생목록에 추가하세요";

    // 상단 '재생 중' 영역에 표시할 현재 곡 이름.
    [ObservableProperty]
    private string _currentName = "재생 중인 곡이 없습니다";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText))]
    private double _positionSeconds;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DurationText))]
    private double _durationSeconds;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RepeatModeLabel))]
    [NotifyPropertyChangedFor(nameof(RepeatModeIcon))]
    [NotifyPropertyChangedFor(nameof(RepeatModeToolTip))]
    [NotifyPropertyChangedFor(nameof(IsRepeatAll))]
    [NotifyPropertyChangedFor(nameof(IsStopAfterList))]
    [NotifyPropertyChangedFor(nameof(IsRepeatOne))]
    [NotifyPropertyChangedFor(nameof(IsShuffle))]
    private RepeatMode _repeatMode = RepeatMode.RepeatAll;

    // 재생목록 우클릭 메뉴의 반복 모드 체크 표시용.
    public bool IsRepeatAll => RepeatMode == RepeatMode.RepeatAll;
    public bool IsStopAfterList => RepeatMode == RepeatMode.StopAfterList;
    public bool IsRepeatOne => RepeatMode == RepeatMode.RepeatOne;
    public bool IsShuffle => RepeatMode == RepeatMode.Shuffle;

    /// <summary>재생목록 우클릭 메뉴에서 반복 모드를 직접 고른다(XAML에서 enum 이름 문자열로 넘어온다).</summary>
    [RelayCommand]
    private void SetRepeatMode(string? mode)
    {
        if (!Enum.TryParse<RepeatMode>(mode, out var parsed))
            return;
        RepeatMode = parsed;
        SaveRepeatMode();
    }

    public string PlayPauseLabel => IsPlaying ? "❚❚ 일시정지" : "▶ 재생";

    public string PositionText => FormatTime(PositionSeconds);

    public string DurationText => FormatTime(DurationSeconds);

    public string RepeatModeLabel => RepeatMode switch
    {
        RepeatMode.RepeatAll => "🔁 전체 반복",
        RepeatMode.StopAfterList => "➡ 재생 후 정지",
        RepeatMode.RepeatOne => "🔂 한 곡 반복",
        RepeatMode.Shuffle => "🔀 셔플",
        _ => string.Empty,
    };

    /// <summary>반복 모드 버튼에 아이콘만 보여 준다. 모드 이름은 툴팁으로 알린다.</summary>
    public string RepeatModeIcon => RepeatMode switch
    {
        RepeatMode.RepeatAll => "🔁",
        RepeatMode.StopAfterList => "➡",
        RepeatMode.RepeatOne => "🔂",
        RepeatMode.Shuffle => "🔀",
        _ => string.Empty,
    };

    public string RepeatModeToolTip =>
        $"{RepeatModeLabel} · 클릭할 때마다 전체 반복 → 재생 후 정지 → 한 곡 반복 → 셔플 순으로 바뀝니다";

    /// <summary>버튼을 누를 때마다 전체반복 → 후정지 → 한곡반복 → 셔플 순으로 순환한다.</summary>
    [RelayCommand]
    private void ToggleRepeatMode()
    {
        RepeatMode = RepeatMode switch
        {
            RepeatMode.RepeatAll => RepeatMode.StopAfterList,
            RepeatMode.StopAfterList => RepeatMode.RepeatOne,
            RepeatMode.RepeatOne => RepeatMode.Shuffle,
            RepeatMode.Shuffle => RepeatMode.RepeatAll,
            _ => RepeatMode.RepeatAll,
        };
        SaveRepeatMode();
    }

    private static string FormatTime(double seconds)
    {
        if (double.IsNaN(seconds) || seconds < 0)
            seconds = 0;
        return TimeSpan.FromSeconds(seconds).ToString(@"m\:ss");
    }

    /// <summary>드롭된 경로(파일/폴더)를 전체 곡에 추가한다. 재생목록 탭을 보고 있으면 그 재생목록에도 넣는다. 중복·미지원 파일은 건너뛴다.</summary>
    public void AddFiles(IEnumerable<string> paths)
    {
        var added = 0;
        foreach (var path in paths)
        {
            var files = Directory.Exists(path) ? SafeEnumerate(path) : new[] { path };
            foreach (var file in files)
            {
                // 「최근 추가된 곡」을 보고 있으면 전체 곡에 넣는 것으로 충분하다(맨 위에 나타난다).
                var showsLibrary = ViewedPlaylist is null;
                var toLibrary = TryAdd(Library, file);
                var toShown = !showsLibrary && TryAdd(Playlist, file);
                if (showsLibrary ? toLibrary : toShown)
                    added++;
            }
        }

        if (added > 0)
        {
            SavePlaylist();
            Persist(Playlist);
            Status = $"{added}곡 추가됨 · 총 {Playlist.Count}곡";
        }
    }

    /// <summary>목록에서 이 곡이 보이도록 화면에 스크롤을 요청한다.</summary>
    public event Action<PlaylistItem>? RevealRequested;

    /// <summary>파일을 전체 곡 맨 아래에 넣기만 한다. 재생 중인 곡과 보고 있는 탭은 그대로 둔다.</summary>
    public void AddToLibrary(string path)
    {
        if (TryAdd(Library, path))
            SavePlaylist();
    }

    /// <summary>파일을 전체 곡 맨 아래에 넣고 전체 곡 탭에서 바로 재생한다. 이미 있던 곡이면 맨 아래로 옮긴다.</summary>
    public void AddAndPlay(string path)
    {
        TryAdd(Library, path);
        if (!_items.TryGetValue(path, out var item) || !Library.Contains(item))
            return;

        var index = Library.IndexOf(item);
        if (index != Library.Count - 1)
            Library.Move(index, Library.Count - 1);
        SavePlaylist();

        SelectedTab = _libraryTab;
        PlayItem(item);
        RevealRequested?.Invoke(item);
    }

    /// <summary>곡을 전체 곡에 넣고, 지금 재생 중인 목록에서 지금 곡 바로 다음 차례로 둔다(재생 중인 곡이 없으면 맨 끝).
    /// 재생목록을 재생 중이면 그 재생목록에도 들어간다.</summary>
    public void AddNext(string path)
    {
        if (TryAdd(Library, path))
            SavePlaylist();
        if (!_items.TryGetValue(path, out var item) || !Library.Contains(item) || ReferenceEquals(item, _current))
            return;

        var queue = Queue;
        if (!queue.Contains(item))
            queue.Add(item);
        var index = queue.IndexOf(item);
        var currentIndex = _current is null ? -1 : queue.IndexOf(_current);
        var target = currentIndex < 0 ? queue.Count - 1 : (index > currentIndex ? currentIndex + 1 : currentIndex);
        if (index != target)
            queue.Move(index, target);
        Persist(queue);

        Status = $"다음 곡으로 추가됨: {Path.GetFileNameWithoutExtension(path)}";
        if (ReferenceEquals(queue, Playlist))
            RevealRequested?.Invoke(item);
    }

    /// <summary>드래그로 보고 있는 목록의 순서를 바꾼다. target이 null이면 맨 끝으로 이동한다.</summary>
    public void MoveItem(PlaylistItem source, PlaylistItem? target)
    {
        // 「최근 추가된 곡」은 넣은 때 순서라 순서를 바꾸지 않는다.
        if (IsRecentShown)
            return;

        var oldIndex = Playlist.IndexOf(source);
        if (oldIndex < 0)
            return;

        var newIndex = target is null ? Playlist.Count - 1 : Playlist.IndexOf(target);
        if (newIndex < 0 || oldIndex == newIndex)
            return;

        Playlist.Move(oldIndex, newIndex);
        Persist(Playlist);
    }

    private static IEnumerable<string> SafeEnumerate(string directory)
    {
        try
        {
            return Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories);
        }
        catch
        {
            return Enumerable.Empty<string>();
        }
    }

    private bool TryAdd(ObservableCollection<PlaylistItem> list, string path)
    {
        if (!File.Exists(path))
            return false;
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (!SupportedExtensions.Contains(ext))
            return false;

        var item = GetItem(path);
        if (list.Contains(item))
            return false;

        if (ReferenceEquals(list, Library))
            item.AddedAt = DateTime.Now;
        list.Add(item);
        return true;
    }

    /// <summary>보고 있는 목록의 곡을 재생한다(없으면 선택 곡 → 첫 곡 순으로). 이후 다음 곡은 이 목록에서 고른다.</summary>
    [RelayCommand]
    private void PlayItem(PlaylistItem? item)
    {
        item ??= SelectedItem ?? Playlist.FirstOrDefault();
        if (item is null)
            return;

        if (Playlist.Contains(item) && SelectedTab is not null)
            SetQueue(SelectedTab);
        PlayTrack(item);
    }

    // 재생할 목록은 그대로 두고 이 곡을 연다(다음·이전·반복·셔플).
    private void PlayTrack(PlaylistItem item)
    {
        SetCurrent(item);
        try
        {
            _player.Open(new Uri(item.Path, UriKind.Absolute));
            _mediaClosed = false;
            _suppressSeek = true;
            PositionSeconds = 0;
            DurationSeconds = 0;
            _suppressSeek = false;
            _player.Play();
            IsPlaying = true;
            Status = "재생 중";
        }
        catch (Exception ex)
        {
            IsPlaying = false;
            Status = $"재생 실패: {ex.Message}";
        }
    }

    /// <summary>재생/일시정지 토글. 재생 중인 곡이 없으면 선택/첫 곡을 재생한다.</summary>
    [RelayCommand]
    private void PlayPause()
    {
        if (_current is null)
        {
            PlayItem(null);
            return;
        }

        // 파일을 놓아주느라 닫아 둔 상태면 다시 열어서 처음부터 재생한다.
        if (_mediaClosed)
        {
            PlayTrack(_current);
            return;
        }

        if (IsPlaying)
        {
            _player.Pause();
            IsPlaying = false;
            Status = "일시정지";
        }
        else
        {
            _player.Play();
            IsPlaying = true;
            Status = "재생 중";
        }
    }

    /// <summary>지금 위치에서 deltaSeconds만큼 앞뒤로 옮긴다(방향키 ←/→). 곡의 처음과 끝을 넘지 않는다.</summary>
    public void SeekBy(double deltaSeconds)
    {
        if (_current is null || _mediaClosed)
            return;

        var target = _player.Position.TotalSeconds + deltaSeconds;
        if (_player.NaturalDuration.HasTimeSpan)
            target = Math.Min(target, _player.NaturalDuration.TimeSpan.TotalSeconds);
        target = Math.Max(0, target);

        _player.Position = TimeSpan.FromSeconds(target);
        _suppressSeek = true;
        PositionSeconds = target;
        _suppressSeek = false;
    }

    [RelayCommand]
    private void Stop()
    {
        _player.Stop();
        IsPlaying = false;
        _suppressSeek = true;
        PositionSeconds = 0;
        _suppressSeek = false;
        if (_current is not null)
            Status = "정지";
    }

    // 수동 '다음'은 셔플 모드에서는 무작위로, 그 외에는 목록 순서대로 넘어간다(끝이면 처음으로).
    [RelayCommand]
    private void Next()
    {
        if (RepeatMode == RepeatMode.Shuffle)
            PlayRandom();
        else
            PlaySequential(+1, wrap: true);
    }

    // 수동 '이전'은 반복 모드와 무관하게 항상 목록 순서를 따른다.
    [RelayCommand]
    private void Previous() => PlaySequential(-1, wrap: true);

    /// <summary>곡이 끝까지 재생되었을 때(자동) 반복 모드에 따라 다음 동작을 결정한다.</summary>
    private void AdvanceOnMediaEnded()
    {
        if (Queue.Count == 0)
            return;

        switch (RepeatMode)
        {
            case RepeatMode.RepeatOne:
                if (_current is not null)
                    PlayTrack(_current);
                return;
            case RepeatMode.Shuffle:
                PlayRandom();
                return;
            case RepeatMode.RepeatAll:
                PlaySequential(+1, wrap: true);
                return;
            case RepeatMode.StopAfterList:
            default:
                PlaySequential(+1, wrap: false, stopStatus: "재생 완료");
                return;
        }
    }

    private void PlaySequential(int step, bool wrap, string? stopStatus = null)
    {
        if (Queue.Count == 0)
            return;

        var idx = _current is null ? -1 : Queue.IndexOf(_current);
        var newIdx = idx + step;
        if (newIdx < 0 || newIdx >= Queue.Count)
        {
            if (!wrap)
            {
                _player.Stop();
                IsPlaying = false;
                if (stopStatus is not null)
                    Status = stopStatus;
                return;
            }

            newIdx = ((newIdx % Queue.Count) + Queue.Count) % Queue.Count;
        }

        PlayTrack(Queue[newIdx]);
    }

    private void PlayRandom()
    {
        if (Queue.Count == 0)
            return;
        if (Queue.Count == 1)
        {
            PlayTrack(Queue[0]);
            return;
        }

        PlaylistItem candidate;
        do
        {
            candidate = Queue[_random.Next(Queue.Count)];
        } while (ReferenceEquals(candidate, _current));

        PlayTrack(candidate);
    }

    // 목록에서 Ctrl/Shift+클릭으로 고른 곡들. ListBox.SelectedItems는 바인딩이 안 돼 뷰가 SetSelection으로 넘겨 준다.
    private IReadOnlyList<PlaylistItem> _selectedItems = Array.Empty<PlaylistItem>();

    /// <summary>뷰의 목록 선택이 바뀔 때 불린다. 제거·파일 삭제는 이 곡들 전체에 적용된다.</summary>
    public void SetSelection(IEnumerable<PlaylistItem> items) => _selectedItems = items.ToList();

    // 여러 곡을 골랐으면 그 곡들, 아니면 SelectedItem 하나. 목록 순서대로 돌려준다.
    private List<PlaylistItem> SelectionTargets()
    {
        var targets = Playlist.Where(_selectedItems.Contains).ToList();
        if (targets.Count == 0 && SelectedItem is not null)
            targets.Add(SelectedItem);
        return targets;
    }

    [RelayCommand]
    private void RemoveSelected()
    {
        var targets = SelectionTargets();
        if (targets.Count == 0)
            return;

        // 「최근 추가된 곡」에서 빼면 전체 곡에서 뺀다(그 목록은 전체 곡에서 만들어진다).
        if (IsRecentShown)
        {
            if (_current is not null && targets.Contains(_current) && ReferenceEquals(_queueTab, _recentTab))
                StopCurrent();
            RemoveFromList(Library, targets, targets.Count == 1 ? "전체 곡에서 뺌" : $"전체 곡에서 {targets.Count}곡 뺌");
            return;
        }

        var where = ViewedPlaylist is null ? "전체 곡" : $"'{ViewedPlaylist.Name}'";
        RemoveFromList(Playlist, targets, targets.Count == 1 ? $"{where}에서 뺌" : $"{where}에서 {targets.Count}곡 뺌");
    }

    /// <summary>선택한 곡들을 재생목록에서 빼는 것뿐 아니라 디스크의 실제 파일도 지운다. 되돌릴 수 없어 먼저 확인을 받는다.</summary>
    [RelayCommand]
    private async Task DeleteSelectedFileAsync()
    {
        var targets = SelectionTargets();
        if (targets.Count == 0)
            return;

        var question = targets.Count == 1
            ? $"'{targets[0].Name}' 파일을 디스크에서 완전히 삭제할까요?"
            : $"선택한 {targets.Count}개 파일을 디스크에서 완전히 삭제할까요?";
        var confirmed = MessageBox.Show(
            $"{question}\n이 작업은 되돌릴 수 없습니다.",
            "파일 삭제",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning) == MessageBoxResult.Yes;
        if (!confirmed)
            return;

        var deleted = new List<PlaylistItem>();
        string? error = null;
        foreach (var item in targets)
        {
            try
            {
                // 재생 중인 곡이면 핸들을 잡고 있어 삭제가 실패한다. 먼저 재생을 끊는다.
                ReleaseFile(item.Path);
                if (File.Exists(item.Path))
                    await FileOperations.DeleteAsync(item.Path);
                deleted.Add(item);
            }
            catch (Exception ex)
            {
                error = $"파일 삭제 실패 ({item.Name}): {ex.Message}";
            }
        }

        if (deleted.Count > 0)
            RemoveEverywhere(deleted, deleted.Count == 1 ? "파일 삭제됨" : $"{deleted.Count}개 파일 삭제됨");
        if (error is not null)
            Status = error;
    }

    /// <summary>선택한 곡의 실제 파일명을 바꾼다(확장자는 유지).</summary>
    [RelayCommand]
    private async Task RenameSelectedFileAsync()
    {
        if (SelectedItem is null)
            return;

        var item = SelectedItem;
        var extension = Path.GetExtension(item.Path);
        var currentBaseName = Path.GetFileNameWithoutExtension(item.Path);

        var newBaseName = RenameDialog.PromptForName(Application.Current.MainWindow, currentBaseName);
        if (string.IsNullOrWhiteSpace(newBaseName) || newBaseName == currentBaseName)
            return;

        if (newBaseName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            Status = "파일명에 사용할 수 없는 문자가 포함되어 있습니다";
            return;
        }

        var directory = Path.GetDirectoryName(item.Path)!;
        var newPath = Path.Combine(directory, newBaseName + extension);

        if (File.Exists(newPath))
        {
            Status = "같은 이름의 파일이 이미 존재합니다";
            return;
        }

        try
        {
            // 재생 중인 곡이면 MediaPlayer가 파일을 잡고 있어 이름이 바뀌지 않는다. 먼저 재생을 끊는다.
            ReleaseFile(item.Path);
            await FileOperations.MoveAsync(item.Path, newPath);
        }
        catch (Exception ex)
        {
            Status = $"파일명 변경 실패: {ex.Message}";
            return;
        }

        RenameItem(item, newPath);
        PersistAll();
        Status = $"파일명 변경됨 · {item.Name}";
    }

    /// <summary>선택한 곡을 편집기 창으로 열어 파형에서 구간을 골라 잘라낼 수 있게 한다.
    /// 편집기는 같은 프로세스 안의 창이라 별도 exe가 필요 없다(배포판에서도 그대로 동작한다).</summary>
    [RelayCommand]
    private async Task EditSelectedFileAsync()
    {
        if (SelectedItem is null)
            return;

        var item = SelectedItem;
        try
        {
            // 재생 중인 곡이면 MediaPlayer가 파일을 잡고 있어 편집기에서 덮어쓰기가 실패할 수 있다. 먼저 재생을 끊는다.
            ReleaseFile(item.Path);

            var editorViewModel = new EditorViewModel();
            // 소유자를 두지 않아 본 창에 가려지지 않고, 본 창을 닫아도 편집 중인 내용이 날아가지 않는다.
            new EditorWindow(editorViewModel).Show();
            Status = $"편집기 열림 · {item.Name}";

            await editorViewModel.LoadAsync(item.Path);
        }
        catch (Exception ex)
        {
            Status = $"편집기 실행 실패: {ex.Message}";
        }
    }

    /// <summary>선택한 곡을 같은 Wi-Fi의 휴대폰으로 받을 수 있게 QR 창을 바로 띄운다.
    /// 그 곡의 전송 서버가 이미 떠 있으면 재사용하고, 없으면(또는 다른 곡이면) 새로 띄운다.</summary>
    [RelayCommand]
    private void SendSelectedToPhone()
    {
        if (SelectedItem is null)
            return;

        var item = SelectedItem;
        try
        {
            var address = _fileTransferService.GetLocalAddresses().FirstOrDefault();
            if (address is null)
            {
                Status = "Wi-Fi/LAN에 연결되어 있지 않습니다";
                return;
            }

            if (_phoneSession is null ||
                !string.Equals(_phoneSessionPath, item.Path, StringComparison.OrdinalIgnoreCase))
            {
                _phoneSession?.Dispose();
                _phoneSession = null;
                _phoneSession = _fileTransferService.Start(item.Path);
                _phoneSessionPath = item.Path;
            }

            var url = $"http://{address}:{_phoneSession.Port}/{Uri.EscapeDataString(_phoneSession.FileName)}";

            if (_phoneWindow is null)
            {
                _phoneWindow = new PhoneTransferWindow { Owner = Application.Current.MainWindow };
                _phoneWindow.Closed += (_, _) => _phoneWindow = null;
                _phoneWindow.SetContent(item.Name, url, FileTransferViewModel.BuildQrImage(url));
                _phoneWindow.Show();
            }
            else
            {
                _phoneWindow.SetContent(item.Name, url, FileTransferViewModel.BuildQrImage(url));
                _phoneWindow.Activate();
            }

            Status = $"휴대폰 전송 준비됨 · {item.Name}";
        }
        catch (Exception ex)
        {
            Status = $"휴대폰 전송 준비 실패: {ex.Message}";
        }
    }

    // 목록 하나에서 곡들을 뺀다. 재생 중인 목록에서 지금 곡을 빼면 재생을 멈춘다.
    private void RemoveFromList(ObservableCollection<PlaylistItem> list, IReadOnlyCollection<PlaylistItem> items, string statusVerb)
    {
        foreach (var item in items)
        {
            if (ReferenceEquals(item, _current) && ReferenceEquals(list, Queue))
                StopCurrent();
            list.Remove(item);
        }

        Persist(list);
        Status = $"{statusVerb} · 총 {list.Count}곡";
    }

    // 파일이 없어진 곡을 전체 곡과 모든 재생목록에서 뺀다.
    private void RemoveEverywhere(IReadOnlyCollection<PlaylistItem> items, string statusVerb)
    {
        foreach (var item in items)
        {
            if (ReferenceEquals(item, _current))
                StopCurrent();
            foreach (var tab in Tabs)
                tab.Items.Remove(item);
            _items.Remove(item.Path);
        }

        PersistAll();
        Status = $"{statusVerb} · 총 {Playlist.Count}곡";
    }

    private void StopCurrent()
    {
        _player.Stop();
        IsPlaying = false;
        if (_current is not null)
            _current.IsCurrent = false;
        _current = null;
        _queueTab.IsPlaying = false;
        CurrentName = "재생 중인 곡이 없습니다";
    }

    // 파일명이 바뀐 곡의 경로를 고친다. 모든 목록이 같은 곡 객체를 쓰므로 한 번만 바꾸면 된다.
    private void RenameItem(PlaylistItem item, string newPath)
    {
        _items.Remove(item.Path);
        item.Rename(newPath);
        _items[newPath] = item;
        if (ReferenceEquals(item, _current))
            CurrentName = item.Name;
    }

    /// <summary>다른 화면에서 이 파일을 지우거나 옮길 수 있도록 재생을 끊고 파일 핸들을 놓는다.
    /// MediaPlayer는 Stop만으로는 파일을 계속 잡고 있어 Close까지 해야 삭제가 된다.
    /// 지금 재생 중인 곡이 아니면 아무 일도 하지 않는다.</summary>
    public void ReleaseFile(string path)
    {
        if (_current is null || !string.Equals(_current.Path, path, StringComparison.OrdinalIgnoreCase))
            return;

        _player.Stop();
        _player.Close();
        IsPlaying = false;
        _suppressSeek = true;
        PositionSeconds = 0;
        DurationSeconds = 0;
        _suppressSeek = false;
        Status = "재생 중지";
    }

    /// <summary>볼륨 조절처럼 원본을 새 파일로 대체했을 때, 재생목록 항목을 새 경로로 갈아끼운다.
    /// 그대로 두면 목록에 이미 지워진 파일이 남는다.</summary>
    public void ReplacePath(string oldPath, string newPath)
    {
        if (!_items.TryGetValue(oldPath, out var item))
            return;

        // 같은 dB로 두 번 조절하면 새 경로가 이미 목록에 있을 수 있다. 이때는 옛 곡 자리에 그 곡을 두고 옛 곡은 뺀다.
        if (_items.TryGetValue(newPath, out var existing) && !ReferenceEquals(existing, item))
        {
            foreach (var tab in Tabs)
            {
                var index = tab.Items.IndexOf(item);
                if (index < 0)
                    continue;
                if (tab.Items.Contains(existing))
                    tab.Items.RemoveAt(index);
                else
                    tab.Items[index] = existing;
            }

            if (ReferenceEquals(item, _current))
                StopCurrent();
            _items.Remove(oldPath);
            PersistAll();
            Status = "볼륨 조절본으로 교체됨";
            return;
        }

        RenameItem(item, newPath);
        PersistAll();
    }

    /// <summary>선택한 곡의 볼륨을 조절하러 볼륨 조절 화면으로 이동을 요청한다.</summary>
    /// <summary>탐색기에서 선택한 곡이 있는 폴더를 열고 그 파일을 선택해 둔다.</summary>
    [RelayCommand]
    private void OpenSelectedFileLocation()
    {
        if (SelectedItem is null)
            return;

        if (!File.Exists(SelectedItem.Path))
        {
            Status = "파일이 디스크에 없습니다";
            return;
        }

        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{SelectedItem.Path}\"")
        {
            UseShellExecute = true,
        });
    }

    [RelayCommand]
    private void AdjustSelectedVolume()
    {
        if (SelectedItem is null)
            return;

        VolumeAdjustRequested?.Invoke(SelectedItem.Path);
    }

    [RelayCommand]
    private void ClearPlaylist()
    {
        if (IsRecentShown)
        {
            Status = "최근 추가된 곡은 비울 수 없습니다 · 전체 곡에서 비우세요";
            return;
        }

        if (ReferenceEquals(Playlist, Queue) && _current is not null)
            StopCurrent();
        Playlist.Clear();
        Persist(Playlist);
        Status = ViewedPlaylist is null ? "전체 곡 목록을 비웠습니다" : $"'{ViewedPlaylist.Name}' 재생목록을 비웠습니다";
    }

    // 현재 곡 표시를 갱신한다(이전 곡의 강조 해제 + 새 곡 강조).
    private void SetCurrent(PlaylistItem item)
    {
        if (_current is not null)
            _current.IsCurrent = false;
        _current = item;
        _current.IsCurrent = true;
        _queueTab.IsPlaying = true;
        if (Playlist.Contains(item))
            SelectedItem = item;
        CurrentName = item.Name;
    }

    private void OnMediaOpened(object? sender, EventArgs e)
    {
        if (_player.NaturalDuration.HasTimeSpan)
        {
            DurationSeconds = _player.NaturalDuration.TimeSpan.TotalSeconds;
            _current?.SetDuration(_player.NaturalDuration.TimeSpan);
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_player.NaturalDuration.HasTimeSpan)
            DurationSeconds = _player.NaturalDuration.TimeSpan.TotalSeconds;

        // 사용자가 진행바를 조작 중일 땐 위치를 덮어쓰지 않는다.
        if (IsSeeking)
            return;

        _suppressSeek = true;
        PositionSeconds = _player.Position.TotalSeconds;
        _suppressSeek = false;
    }

    // 진행바(슬라이더) 값이 사용자에 의해 바뀌면 그 위치로 탐색한다.
    partial void OnPositionSecondsChanged(double value)
    {
        if (_suppressSeek || _current is null)
            return;
        _player.Position = TimeSpan.FromSeconds(value);
    }

    // ── 저장한 재생목록 ─────────────────────────────────────────

    /// <summary>선택한 곡들을 저장한 재생목록 끝에 넣는다. 이미 있는 곡은 건너뛴다.</summary>
    public void AddSelectionToSavedPlaylist(SavedPlaylist playlist)
    {
        var targets = SelectionTargets();
        if (targets.Count == 0)
            return;

        // 그 재생목록을 재생 중이어도 목록에 곧바로 붙어 재생이 끊기지 않고 차례가 오면 나온다.
        var items = TabOf(playlist).Items;
        var added = 0;
        foreach (var item in targets)
        {
            if (items.Contains(item))
                continue;
            items.Add(item);
            added++;
        }

        Persist(items);
        Status = added > 0
            ? $"'{playlist.Name}'에 {added}곡 추가함 · 총 {playlist.Paths.Count}곡"
            : $"'{playlist.Name}'에 이미 있는 곡입니다";
    }

    /// <summary>이름을 받아 새 재생목록을 만들고 선택한 곡들을 넣는다.</summary>
    public void AddSelectionToNewPlaylist()
    {
        if (SelectionTargets().Count == 0)
            return;
        var playlist = CreateSavedPlaylist();
        if (playlist is not null)
            AddSelectionToSavedPlaylist(playlist);
    }

    /// <summary>빈 재생목록을 만든다. 곡은 나중에 곡 우클릭 「재생목록에 추가」로 넣는다.</summary>
    public void CreateEmptyPlaylist()
    {
        var playlist = CreateSavedPlaylist();
        if (playlist is not null)
            Status = $"'{playlist.Name}' 재생목록을 만들었습니다 · 곡을 우클릭해 「재생목록에 추가」로 넣으세요";
    }

    /// <summary>재생목록 탭으로 가서 첫 곡부터 재생한다(재생목록 관리 창의 「열어서 재생」). 전체 곡 목록은 그대로 둔다.</summary>
    public void OpenSavedPlaylist(SavedPlaylist playlist)
    {
        var tab = TabOf(playlist);
        SelectedTab = tab;
        if (tab.Items.Count == 0)
        {
            Status = playlist.Paths.Count == 0
                ? $"'{playlist.Name}'은(는) 빈 재생목록입니다 · 전체 곡에서 곡을 우클릭해 「재생목록에 추가」로 넣으세요"
                : $"'{playlist.Name}'에 재생할 수 있는 곡이 없습니다(파일이 모두 없어짐)";
            return;
        }

        PlayItem(tab.Items[0]);
        Status = $"'{playlist.Name}' 재생목록 {tab.Items.Count}곡";
    }

    /// <summary>재생목록 탭으로 바꿔 보기만 한다. 재생은 끊지 않는다.</summary>
    public void ShowSavedPlaylist(SavedPlaylist playlist) => SelectedTab = TabOf(playlist);

    public void RenameSavedPlaylist(SavedPlaylist playlist)
    {
        var name = RenameDialog.PromptForName(ActiveWindow, playlist.Name, "재생목록 이름 바꾸기", "새 이름을 입력하세요");
        if (name is null || name == playlist.Name)
            return;

        playlist.Name = name;
        SavedPlaylistStore.Save(SavedPlaylists);
        Status = $"재생목록 이름을 '{name}'(으)로 바꿨습니다";
    }

    public void DeleteSavedPlaylist(SavedPlaylist playlist)
    {
        var confirmed = MessageBox.Show(
            ActiveWindow,
            $"'{playlist.Name}' 재생목록을 삭제할까요?\n곡 파일은 지워지지 않습니다.",
            "재생목록 삭제",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question) == MessageBoxResult.Yes;
        if (!confirmed)
            return;

        var tab = TabOf(playlist);
        SavedPlaylists.Remove(playlist);
        Tabs.Remove(tab);
        if (ReferenceEquals(SelectedTab, tab))
            SelectedTab = LibraryView;
        SavedPlaylistStore.Save(SavedPlaylists);
        Status = $"'{playlist.Name}' 재생목록을 삭제했습니다";
    }

    /// <summary>이름 입력·확인 창을 띄울 주인 창. 재생목록 관리 창에서 불렀으면 그 창 위에 뜬다.</summary>
    private static Window ActiveWindow =>
        Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current.MainWindow;

    /// <summary>빈 재생목록을 만들어 돌려준다(관리 창의 「새로 만들기」). 취소하면 null.</summary>
    public SavedPlaylist? CreatePlaylist() => CreateSavedPlaylist();

    private SavedPlaylist? CreateSavedPlaylist()
    {
        var name = RenameDialog.PromptForName(ActiveWindow, $"재생목록 {SavedPlaylists.Count + 1}", "새 재생목록", "재생목록 이름을 입력하세요");
        if (name is null)
            return null;

        var playlist = new SavedPlaylist { Name = name };
        AddSavedPlaylistTab(playlist);
        SavedPlaylistStore.Save(SavedPlaylists);
        return playlist;
    }

    private void LoadPlaylist()
    {
        try
        {
            if (!File.Exists(PlaylistPath))
                return;

            foreach (var line in File.ReadAllLines(PlaylistPath))
            {
                var path = line.Trim();
                if (path.Length == 0 || !File.Exists(path))
                    continue;
                var item = GetItem(path);
                if (!Library.Contains(item))
                    Library.Add(item);
            }

            if (Library.Count > 0)
                Status = $"전체 곡 {Library.Count}곡을 불러왔습니다";
        }
        catch
        {
            // 재생목록 로드 실패는 무시(빈 목록으로 시작).
        }
    }

    private void SavePlaylist()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PlaylistPath)!);
            File.WriteAllLines(PlaylistPath, Library.Select(i => i.Path));
            File.WriteAllLines(AddedTimesPath, Library.Select(i => $"{i.AddedAt.Ticks}\t{i.Path}"));
        }
        catch
        {
            // 저장 실패는 무시.
        }
    }

    private void LoadAddedTimes()
    {
        try
        {
            if (!File.Exists(AddedTimesPath))
                return;

            foreach (var line in File.ReadAllLines(AddedTimesPath))
            {
                var tab = line.IndexOf('\t');
                if (tab > 0 && long.TryParse(line[..tab], out var ticks))
                    _addedTimes[line[(tab + 1)..]] = new DateTime(ticks);
            }
        }
        catch
        {
            // 읽지 못하면 파일 만든 때로 대신한다.
        }
    }

    // added.txt가 생기기 전부터 있던 곡은 파일을 만든 때(내려받은 때)를 넣은 때로 본다.
    private static DateTime CreationTime(string path)
    {
        try
        {
            return File.GetCreationTime(path);
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    private void LoadRepeatMode()
    {
        try
        {
            if (File.Exists(RepeatModePath) &&
                Enum.TryParse<RepeatMode>(File.ReadAllText(RepeatModePath).Trim(), out var mode))
            {
                RepeatMode = mode;
            }
        }
        catch
        {
            // 로드 실패는 무시(기본값인 전체 반복으로 시작).
        }
    }

    private void LoadPlaybackVolume()
    {
        try
        {
            if (File.Exists(PlaybackVolumePath) &&
                double.TryParse(File.ReadAllText(PlaybackVolumePath).Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var volume))
            {
                PlaybackVolume = Math.Clamp(volume, 0, 100);
            }
        }
        catch
        {
            // 로드 실패는 무시(기본값 100으로 시작).
        }
    }

    private void SavePlaybackVolume()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PlaybackVolumePath)!);
            File.WriteAllText(PlaybackVolumePath,
                Math.Round(PlaybackVolume).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        catch
        {
            // 저장 실패는 무시.
        }
    }

    private void SaveRepeatMode()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RepeatModePath)!);
            File.WriteAllText(RepeatModePath, RepeatMode.ToString());
        }
        catch
        {
            // 저장 실패는 무시.
        }
    }
}
