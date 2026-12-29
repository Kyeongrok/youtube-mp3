using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using YoutubeMp3.Forms.UI.Views;
using YoutubeMp3.Main.Services;

namespace YoutubeMp3.Forms.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly IYoutubeService _youtubeService;
    private readonly IAudioGainService _audioGainService;
    private readonly PlayerViewModel _playerViewModel;
    private readonly FileTransferViewModel _fileTransferViewModel;
    private readonly AppSettings _settings;

    public MainWindowViewModel(
        IYoutubeService youtubeService,
        IAudioGainService audioGainService,
        PlayerViewModel playerViewModel,
        FileTransferViewModel fileTransferViewModel,
        AppSettings settings)
    {
        _youtubeService = youtubeService;
        _audioGainService = audioGainService;
        _playerViewModel = playerViewModel;
        _fileTransferViewModel = fileTransferViewModel;
        _settings = settings;
        _playerViewModel.ControlsPosition = _settings.PlayerControlsPosition;

        ExtractionQueue.CollectionChanged += (_, _) => OnPropertyChanged(nameof(PendingQueueDisplay));

        IsYoutubeLoggedIn = _settings.IsYoutubeLoggedIn;
        if (IsYoutubeLoggedIn)
        {
            // 추천을 누르기 전 다운로드에도 쓰도록 지난번에 꺼내 둔 로그인 쿠키를 먼저 지정한다(추천 때 새로 꺼낸다).
            if (File.Exists(YoutubeLogin.CookieFilePath))
                _youtubeService.SetCookieFile(YoutubeLogin.CookieFilePath);
            CookieFileDisplay = "YouTube 로그인됨";
        }
        RefreshCookieFile();

        // 재생목록 컨텍스트 메뉴의 "볼륨 조정"에서 온 요청 - 대상 파일을 지정하고 화면을 전환한다.
        _playerViewModel.VolumeAdjustRequested += path =>
        {
            SetVolumeFiles(new[] { path });
            ShowVolume();
        };
    }

    /// <summary>
    /// 창 로드 시 호출. FFmpeg 등 필수 실행 파일이 없으면 백그라운드에서 자동 설치한다.
    /// FFmpeg가 없으면 다운로드·볼륨 조절 모두 불가하므로 시작하자마자 준비해 둔다.
    /// </summary>
    public async Task InitializeAsync()
    {
        var downloadStarted = false;
        try
        {
            var progress = new Progress<AudioDownloadProgress>(p =>
            {
                downloadStarted = true;
                Status = p.Status;
            });
            await _youtubeService.PrepareBinariesAsync(progress);

            // 실제로 내려받거나 yt-dlp 새 버전을 확인한 경우에만 상태 문구를 마무리한다(할 일이 없으면 조용히 넘어간다).
            if (downloadStarted)
                Status = "준비 완료";
        }
        catch (Exception ex)
        {
            Status = $"필수 프로그램 준비 실패: {ex.Message}";
        }

        await CheckForUpdateAsync();
    }

    /// <summary>설치판(Setup.exe로 깐 것)이면 GitHub 릴리즈에서 새 판을 찾아 받아 두고, 재시작할지 묻는다.
    /// 단일 exe·zip 판은 설치판이 아니라 아무 일도 하지 않는다.</summary>
    private async Task CheckForUpdateAsync()
    {
        var updater = new UpdateService();
        var newVersion = await updater.CheckForUpdateAsync();
        if (newVersion is null)
            return;

        try
        {
            Status = $"새 버전 {newVersion} 받는 중...";
            await updater.DownloadUpdateAsync(p => Status = $"새 버전 {newVersion} 받는 중... {p}%");
        }
        catch (Exception ex)
        {
            Status = $"업데이트 받기 실패: {ex.Message}";
            return;
        }

        var restart = MessageBox.Show(
            $"새 버전 {newVersion}을 받았습니다.\n지금 다시 시작해 업데이트할까요?\n(아니요를 누르면 다음에 앱을 켤 때 적용됩니다)",
            "업데이트",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information) == MessageBoxResult.Yes;
        if (restart)
        {
            updater.ApplyUpdateAndRestart();
            return;
        }

        // 받아 둔 판은 다음 실행 때 VelopackApp.Run()이 알아서 적용한다.
        Status = $"새 버전 {newVersion}은 다음에 앱을 켤 때 적용됩니다";
    }

    public ObservableCollection<VideoSearchResult> SearchResults { get; } = new();

    public ObservableCollection<QueuedExtraction> ExtractionQueue { get; } = new();

    // ── 페이지 전환 (LazyRegion) ──────────────────────────────────

    // 뷰 계층이 주입하는 페이지들. VM이 View 타입에 직접 의존하지 않도록 object로 보관한다.
    private object? _extractionPage;
    private object? _volumePage;
    private object? _playerPage;
    private object? _fileTransferPage;

    // LazyRegion에 표시할 현재 페이지. 값이 바뀌면 애니메이션으로 전환된다.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExtractionActive))]
    [NotifyPropertyChangedFor(nameof(IsVolumeActive))]
    [NotifyPropertyChangedFor(nameof(IsPlayerActive))]
    [NotifyPropertyChangedFor(nameof(IsFileTransferActive))]
    private object? _currentPage;

    // 타이틀바 버튼에서 지금 보고 있는 화면을 강조하는 데 쓴다.
    public bool IsExtractionActive => ReferenceEquals(CurrentPage, _extractionPage);
    public bool IsVolumeActive => ReferenceEquals(CurrentPage, _volumePage);
    public bool IsPlayerActive => ReferenceEquals(CurrentPage, _playerPage);
    public bool IsFileTransferActive => ReferenceEquals(CurrentPage, _fileTransferPage);

    /// <summary>뷰가 만든 페이지들을 받아 초기 화면(플레이어)을 세팅한다.</summary>
    public void InitializePages(object extractionPage, object volumePage, object playerPage, object fileTransferPage)
    {
        _extractionPage = extractionPage;
        _volumePage = volumePage;
        _playerPage = playerPage;
        _fileTransferPage = fileTransferPage;
        CurrentPage = _playerPage;
    }

    /// <summary>플레이어 화면의 재생 조작이 바인딩하는 뷰모델. 화면을 옮겨 다녀도 같은 인스턴스를 쓴다.</summary>
    public PlayerViewModel Player => _playerViewModel;

    /// <summary>설정 값이 바뀌면 발생한다. 창 크기처럼 뷰가 직접 적용해야 하는 설정이 있어 알려 준다.</summary>
    public event Action? SettingsChanged;

    /// <summary>타이틀바 맨 왼쪽 햄버거(☰) 버튼 - 설정 창을 연다.</summary>
    /// <summary>햄버거 메뉴 「재생목록 관리」: 저장한 재생목록을 보고 만들기·열기·이름 바꾸기·삭제를 한다.</summary>
    [RelayCommand]
    private void ShowPlaylistManager()
    {
        if (PlaylistManagerDialog.Show(Application.Current?.MainWindow, _playerViewModel))
            ShowPlayer();
    }

    [RelayCommand]
    private void OpenSettings()
    {
        if (SettingsDialog.Edit(Application.Current?.MainWindow, _settings))
        {
            _playerViewModel.ControlsPosition = _settings.PlayerControlsPosition;
            SettingsChanged?.Invoke();
        }
    }

    /// <summary>Youtube Mp3 추출 화면으로 이동한다.</summary>
    [RelayCommand]
    private void ShowExtraction()
    {
        CurrentPage = _extractionPage;
        RefreshCookieFile();

        // 검색 전 빈 화면 대신 내 추천 영상을 먼저 보여 준다. 쿠키가 없으면 어차피 빈 결과라 부르지 않는다.
        if (SearchResults.Count == 0 && (IsYoutubeLoggedIn || _youtubeService.HasCookieFile) && ShowRecommendedCommand.CanExecute(null))
            ShowRecommendedCommand.Execute(null);
    }

    /// <summary>데시벨 조정 화면으로 이동한다.</summary>
    [RelayCommand]
    private void ShowVolume() => CurrentPage = _volumePage;

    /// <summary>플레이어 화면으로 이동한다.</summary>
    [RelayCommand]
    private void ShowPlayer() => CurrentPage = _playerPage;

    /// <summary>휴대폰 전송 화면으로 이동한다. 들어가자마자 최신 다운로드 목록으로 QR을 준비한다.</summary>
    [RelayCommand]
    private void ShowFileTransfer()
    {
        CurrentPage = _fileTransferPage;
        _fileTransferViewModel.RefreshFiles();
    }

    // 다른 화면으로 넘어가면 전송 서버(포트)를 계속 열어둘 이유가 없으므로 정리한다.
    partial void OnCurrentPageChanged(object? value)
    {
        if (!ReferenceEquals(value, _fileTransferPage))
            _fileTransferViewModel.StopSession();
    }

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _isSearching;

    [ObservableProperty]
    private bool _isLoadingMoreResults;

    [ObservableProperty]
    private bool _hasMoreResults;

    [ObservableProperty]
    private VideoSearchResult? _selectedSearchResult;

    // 검색 API에 페이지 토큰이 없어 "더 보기"를 누를 때마다 이 개수만큼 늘려 재검색한다.
    private const int SearchPageSize = 20;
    private int _requestedResultCount = SearchPageSize;

    [ObservableProperty]
    private string _url = string.Empty;

    // MP3 추출 시 ffmpeg 오디오 비트레이트. 값을 바꿔도 이미 대기열에 들어간 항목엔 영향 없다.
    public string[] AudioQualityOptions { get; } = { "128K", "192K", "320K" };

    [ObservableProperty]
    private string _selectedAudioQuality = "192K";

    // 브라우저에서 직접 쿠키를 읽는 방식(--cookies-from-browser)은 최신 Windows 크로미움 브라우저에서
    // DB 잠금·DPAPI 복호화 문제로 거의 항상 실패해 빼고, 내보낸 쿠키 파일만 지원한다.
    [ObservableProperty]
    private string _cookieFileDisplay = string.Empty;

    /// <summary>
    /// 다운로드 폴더의 cookies*.txt(브라우저 확장 프로그램이 내보낼 때마다 "cookies (7).txt"처럼 번호가 붙는다)와
    /// 마지막으로 지정한 쿠키 파일 중 가장 최근에 만들어진 것을 쓴다. 쿠키는 금방 만료돼 자주 새로 내보내므로,
    /// 앱 시작·추출 화면 진입·추천 버튼 때마다 다시 살펴 새 파일을 곧바로 잡는다.
    /// </summary>
    private void RefreshCookieFile()
    {
        // 앱에 로그인해 뒀으면 그 쿠키를 쓰고 다운로드 폴더의 파일은 보지 않는다.
        if (IsYoutubeLoggedIn)
            return;

        var candidates = new List<FileInfo>();
        try
        {
            var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (Directory.Exists(downloads))
                candidates.AddRange(new DirectoryInfo(downloads).GetFiles("cookies*.txt"));
        }
        catch
        {
            // 폴더를 못 읽으면 저장된 경로만 본다.
        }

        if (!string.IsNullOrWhiteSpace(_settings.CookieFilePath) && File.Exists(_settings.CookieFilePath))
            candidates.Add(new FileInfo(_settings.CookieFilePath));

        var newest = candidates.OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
        if (newest is null || newest.FullName == _currentCookieFile)
            return;

        _currentCookieFile = newest.FullName;
        _youtubeService.SetCookieFile(newest.FullName);
        CookieFileDisplay = $"파일: {newest.Name}";
    }

    private string? _currentCookieFile;

    /// <summary>앱 안의 내장 브라우저로 YouTube에 로그인돼 있는지. 쿠키 파일을 매번 내보내지 않아도 된다.</summary>
    [ObservableProperty]
    private bool _isYoutubeLoggedIn;

    partial void OnIsYoutubeLoggedInChanged(bool value)
    {
        _settings.IsYoutubeLoggedIn = value;
        _settings.Save();
    }

    /// <summary>"YouTube 로그인" 버튼 - 앱 안에서 한 번 로그인해 두면 이후 추천·다운로드에 계속 쓴다.</summary>
    [RelayCommand]
    private async Task LoginYoutubeAsync()
    {
        if (!await YoutubeLogin.ShowLoginWindowAsync(Application.Current?.MainWindow))
        {
            Status = "YouTube 로그인을 마치지 않았습니다.";
            return;
        }

        IsYoutubeLoggedIn = true;
        _currentCookieFile = null;
        CookieFileDisplay = "YouTube 로그인됨";
        Status = "YouTube에 로그인했습니다.";

        await LoadRecommendedAsync(promptLogin: false);
    }

    [RelayCommand]
    private async Task LogoutYoutubeAsync()
    {
        if (Application.Current?.MainWindow is { } owner)
            await YoutubeLogin.LogoutAsync(owner);

        IsYoutubeLoggedIn = false;
        _youtubeService.SetCookieFile(null);
        _currentCookieFile = null;
        CookieFileDisplay = string.Empty;
        RefreshCookieFile();
        Status = "YouTube에서 로그아웃했습니다.";
    }

    /// <summary>
    /// 앱에 로그인돼 있으면 쿠키를 새로 꺼내 yt-dlp에 지정한다. 로그인이 풀렸으면(구글이 세션을 끊은 경우 등)
    /// 로그인 상태를 내리고 false를 돌려준다.
    /// </summary>
    private async Task<bool> RefreshLoginCookiesAsync()
    {
        if (!IsYoutubeLoggedIn || Application.Current?.MainWindow is not { } owner)
            return false;

        var path = await YoutubeLogin.ExportCookiesAsync(owner);
        if (path is null)
        {
            IsYoutubeLoggedIn = false;
            CookieFileDisplay = string.Empty;
            RefreshCookieFile();
            return false;
        }

        _youtubeService.SetCookieFile(path);
        CookieFileDisplay = "YouTube 로그인됨";
        return true;
    }

    /// <summary>"Sign in to confirm you're not a bot" 오류가 뜨면, 브라우저 확장 프로그램으로
    /// 내보낸 cookies.txt를 지정해 우회한다.</summary>
    [RelayCommand]
    private void SelectCookieFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "쿠키 파일 선택 (브라우저 확장 프로그램으로 내보낸 cookies.txt)",
            Filter = "쿠키 파일 (*.txt)|*.txt|모든 파일 (*.*)|*.*",
        };

        if (dialog.ShowDialog() != true)
            return;

        _currentCookieFile = dialog.FileName;
        _youtubeService.SetCookieFile(dialog.FileName);
        CookieFileDisplay = $"파일: {Path.GetFileName(dialog.FileName)}";
        _settings.CookieFilePath = dialog.FileName;
        _settings.Save();
    }

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private double _progressPercentage;

    [ObservableProperty]
    private bool _isDownloading;

    [ObservableProperty]
    private string? _lastDownloadedFilePath;

    private bool CanSearch() => !IsSearching && !string.IsNullOrWhiteSpace(SearchQuery);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private async Task SearchAsync()
    {
        IsSearching = true;
        Status = "검색 중...";
        SearchResults.Clear();
        _requestedResultCount = SearchPageSize;
        HasMoreResults = false;
        _isShowingRecommendations = false;

        try
        {
            var results = await _youtubeService.SearchAsync(SearchQuery, _requestedResultCount);
            foreach (var result in results)
                SearchResults.Add(result);

            HasMoreResults = results.Count >= _requestedResultCount;
            Status = SearchResults.Count > 0 ? $"검색 결과 {SearchResults.Count}건" : "검색 결과가 없습니다.";
        }
        catch (Exception ex)
        {
            Status = $"검색 오류: {ex.Message}";
        }
        finally
        {
            IsSearching = false;
        }
    }

    // 지금 목록이 검색 결과가 아니라 추천 피드인지. "더 보기"가 무엇을 다시 불러올지 정한다.
    private bool _isShowingRecommendations;

    private bool CanShowRecommended() => !IsSearching;

    /// <summary>검색창 옆 "추천" 버튼 - 로그인 쿠키로 내 YouTube 홈 추천 영상을 검색 결과 자리에 보여 준다.</summary>
    [RelayCommand(CanExecute = nameof(CanShowRecommended))]
    private Task ShowRecommendedAsync() => LoadRecommendedAsync(promptLogin: true);

    /// <param name="promptLogin">로그인 정보가 하나도 없을 때 로그인 창을 띄울지. 로그인 직후 호출할 때는 끈다.</param>
    private async Task LoadRecommendedAsync(bool promptLogin)
    {
        IsSearching = true;
        Status = "추천 영상 불러오는 중...";

        if (IsYoutubeLoggedIn && !await RefreshLoginCookiesAsync())
            Status = "YouTube 로그인이 풀렸습니다. 다시 로그인하세요.";

        RefreshCookieFile();
        if (!_youtubeService.HasCookieFile)
        {
            IsSearching = false;
            // 로그인 정보가 하나도 없으면 바로 로그인 창을 띄운다. 로그인하면 그 안에서 추천을 다시 불러온다.
            if (promptLogin)
                await LoginYoutubeAsync();
            else
                Status = "추천 영상은 YouTube 로그인이 필요합니다.";
            return;
        }

        SearchResults.Clear();
        _requestedResultCount = SearchPageSize;
        HasMoreResults = false;
        _isShowingRecommendations = true;

        try
        {
            var results = await _youtubeService.GetRecommendedAsync(_requestedResultCount);
            foreach (var result in results)
                SearchResults.Add(result);

            HasMoreResults = results.Count >= _requestedResultCount;
            Status = SearchResults.Count > 0
                ? $"추천 영상 {SearchResults.Count}건"
                : IsYoutubeLoggedIn
                    ? "추천 영상이 없습니다. YouTube에서 영상을 몇 개 본 뒤 다시 시도해 보세요."
                    : "추천 영상이 없습니다. 쿠키가 만료됐을 수 있으니 'YouTube 로그인'으로 앱에서 로그인해 보세요.";
        }
        catch (Exception ex)
        {
            Status = $"추천 영상 오류: {ex.Message}";
        }
        finally
        {
            IsSearching = false;
        }
    }

    private bool CanLoadMoreResults() => !IsSearching && !IsLoadingMoreResults && HasMoreResults;

    /// <summary>검색 결과 목록 맨 아래의 "더 보기"로 다음 페이지를 이어 붙인다.</summary>
    [RelayCommand(CanExecute = nameof(CanLoadMoreResults))]
    private async Task LoadMoreResultsAsync()
    {
        IsLoadingMoreResults = true;

        try
        {
            _requestedResultCount += SearchPageSize;
            var results = _isShowingRecommendations
                ? await _youtubeService.GetRecommendedAsync(_requestedResultCount)
                : await _youtubeService.SearchAsync(SearchQuery, _requestedResultCount);

            var existingUrls = SearchResults.Select(r => r.Url).ToHashSet();
            var newResults = results.Where(r => !existingUrls.Contains(r.Url)).ToList();
            foreach (var result in newResults)
                SearchResults.Add(result);

            // 재검색해도 새 항목이 없으면 더 가져올 결과가 없다고 본다.
            HasMoreResults = newResults.Count > 0 && results.Count >= _requestedResultCount;
            Status = _isShowingRecommendations ? $"추천 영상 {SearchResults.Count}건" : $"검색 결과 {SearchResults.Count}건";
        }
        catch (Exception ex)
        {
            Status = $"검색 오류: {ex.Message}";
        }
        finally
        {
            IsLoadingMoreResults = false;
        }
    }

    private bool _isProcessingExtractionQueue;

    // 대기열 맨 앞[0]이 지금 처리 중인 항목이므로, 2번째부터가 "대기 중"이다.
    public string PendingQueueDisplay => ExtractionQueue.Count > 1
        ? $"대기 중 ({ExtractionQueue.Count - 1}건): " + string.Join(", ", ExtractionQueue.Skip(1).Select(job => job.Title))
        : string.Empty;

    private bool CanDownload() => !string.IsNullOrWhiteSpace(Url);

    /// <summary>클립보드의 텍스트(주소)를 URL 칸에 붙여넣는다. 앞뒤 공백·줄바꿈은 걷어 낸다.</summary>
    private bool TryPasteUrl()
    {
        try
        {
            var text = Clipboard.ContainsText() ? Clipboard.GetText().Trim() : string.Empty;
            if (text.Length == 0)
            {
                Status = "클립보드에 붙여넣을 주소가 없습니다";
                return false;
            }

            Url = text;
            return true;
        }
        catch (Exception ex)
        {
            // 다른 프로그램이 클립보드를 잡고 있으면 실패할 수 있다.
            Status = $"붙여넣기 실패: {ex.Message}";
            return false;
        }
    }

    // 클립보드에 유튜브 주소가 있을 때만 "붙여넣고 추출" 버튼을 보여 준다.
    [ObservableProperty]
    private bool _isClipboardYoutubeUrl;

    private static readonly System.Text.RegularExpressions.Regex YoutubeUrlPattern = new(
        @"^(https?://)?((www|m|music)\.)?(youtube\.com/(watch\?|shorts/|live/|embed/|playlist\?)|youtu\.be/)\S+$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    public static bool IsYoutubeUrl(string? text) =>
        !string.IsNullOrWhiteSpace(text) && YoutubeUrlPattern.IsMatch(text.Trim());

    /// <summary>클립보드가 바뀌거나 추출 화면이 열릴 때 불려, 붙여넣기 버튼 표시 여부를 갱신한다.</summary>
    public void RefreshClipboardUrl()
    {
        try
        {
            IsClipboardYoutubeUrl = Clipboard.ContainsText() && IsYoutubeUrl(Clipboard.GetText());
        }
        catch
        {
            // 다른 프로그램이 클립보드를 잡고 있으면 읽기에 실패한다. 다음 변경 때 다시 확인한다.
        }
    }

    /// <summary>클립보드 주소를 붙여넣고 받기만 한다(재생하지 않음).</summary>
    [RelayCommand]
    private void PasteAndDownloadOnly()
    {
        if (TryPasteUrl() && CanDownload())
            DownloadOnly();
    }

    /// <summary>클립보드 주소를 붙여넣고 곧바로 추출 대기열에 넣는다. 붙여넣을 주소가 없으면 추출하지 않는다.</summary>
    [RelayCommand]
    private void PasteAndDownload()
    {
        // 붙여넣기에 실패하면 URL 칸에 남아 있던 예전 주소로 추출되지 않게 멈춘다.
        if (TryPasteUrl() && CanDownload())
            Download();
    }

    /// <summary>클립보드 주소를 붙여넣고, 추출이 끝나면 지금 곡 다음 차례로 재생목록에 넣는다.</summary>
    [RelayCommand]
    private void PasteAndAddNext()
    {
        if (TryPasteUrl() && CanDownload())
            AddNext();
    }

    // 다운로드 중에도 버튼을 막지 않고 대기열에 쌓아, 처리 중인 항목이 끝나는 대로 이어서 추출한다.
    [RelayCommand(CanExecute = nameof(CanDownload))]
    private void Download() => Enqueue(AfterDownload.PlayNow);

    /// <summary>받아서 전체 곡에 넣기만 하고 재생은 건드리지 않는다.</summary>
    [RelayCommand(CanExecute = nameof(CanDownload))]
    private void DownloadOnly() => Enqueue(AfterDownload.None);

    /// <summary>추출은 같지만, 끝나면 바로 재생하지 않고 지금 곡 다음 차례로 재생목록에 넣는다.</summary>
    [RelayCommand(CanExecute = nameof(CanDownload))]
    private void AddNext() => Enqueue(AfterDownload.PlayNext);

    private void Enqueue(AfterDownload afterDownload)
    {
        var title = SelectedSearchResult is { } selected && selected.Url == Url ? selected.Title : Url;
        ExtractionQueue.Add(new QueuedExtraction(Url, title, SelectedAudioQuality, afterDownload));

        if (!_isProcessingExtractionQueue)
            _ = ProcessExtractionQueueAsync();
    }

    private async Task ProcessExtractionQueueAsync()
    {
        _isProcessingExtractionQueue = true;
        IsDownloading = true;

        try
        {
            while (ExtractionQueue.Count > 0)
            {
                var job = ExtractionQueue[0];
                ProgressPercentage = 0;
                Status = $"준비 중... ({job.Title})";

                var progress = new Progress<AudioDownloadProgress>(p =>
                {
                    ProgressPercentage = p.Percentage;
                    Status = p.Status;
                });

                try
                {
                    var outputDirectory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "YoutubeMp3");
                    Directory.CreateDirectory(outputDirectory);

                    var filePath = await _youtubeService.DownloadAudioAsync(job.Url, outputDirectory, job.AudioQuality, progress);
                    ProgressPercentage = 100;
                    Status = $"완료: {Path.GetFileName(filePath)}";
                    LastDownloadedFilePath = filePath;
                    if (job.AfterDownload == AfterDownload.None)
                    {
                        // 받기만 한다. 듣던 곡도 화면도 그대로 둔다.
                        _playerViewModel.AddToLibrary(filePath);
                    }
                    else if (job.AfterDownload == AfterDownload.PlayNext)
                    {
                        // 듣던 곡은 그대로 두고 다음 차례로만 넣는다. 화면도 넘기지 않는다.
                        _playerViewModel.AddNext(filePath);
                        Status = $"완료 · 다음 곡으로 추가: {Path.GetFileName(filePath)}";
                    }
                    else
                    {
                        // 추출이 끝나면 재생목록에 넣고 바로 재생하며, 플레이어 화면으로 넘어간다.
                        _playerViewModel.AddAndPlay(filePath);
                        ShowPlayer();
                    }
                }
                catch (Exception ex)
                {
                    Status = $"오류 ({job.Title}): {ex.Message}";
                }
                finally
                {
                    ExtractionQueue.RemoveAt(0);
                }
            }
        }
        finally
        {
            IsDownloading = false;
            _isProcessingExtractionQueue = false;
        }
    }

    private bool CanOpenFolder() => !string.IsNullOrEmpty(LastDownloadedFilePath);

    [RelayCommand(CanExecute = nameof(CanOpenFolder))]
    private void OpenFolder()
    {
        if (string.IsNullOrEmpty(LastDownloadedFilePath))
            return;

        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{LastDownloadedFilePath}\"")
        {
            UseShellExecute = true,
        });
    }

    // ── MP3 볼륨(dB) 조절 ────────────────────────────────────────

    // 볼륨을 조절할 mp3 경로. 비어 있으면 증가/감소 버튼이 비활성.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(VolumeUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(VolumeDownCommand))]
    private string _volumeFilePath = string.Empty;

    // 표시용 파일명.
    [ObservableProperty]
    private string _volumeFileName = "(파일 없음)";

    // 증가/감소할 데시벨 양. 기본 3.
    [ObservableProperty]
    private double _volumeDb = 3;

    // 조절 성공 시 원본 mp3를 지울지 여부. 원본까지 남기면 폴더가 금방 지저분해지므로 기본 삭제.
    [ObservableProperty]
    private bool _deleteOriginalFileAfterAdjust = true;

    // 조절 성공 시 결과 mp3를 재생목록에 넣을지 여부. 조절한 파일은 대개 바로 들어보므로 기본 추가.
    [ObservableProperty]
    private bool _addToPlaylistAfterAdjust = true;

    // 조절 중 여부(재진입 방지·버튼 비활성).
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(VolumeUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(VolumeDownCommand))]
    private bool _isAdjustingVolume;

    /// <summary>볼륨을 조절할 mp3 파일을 고른다.</summary>
    [RelayCommand]
    private void OpenVolumeFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "MP3 파일 열기",
            Filter = "MP3 오디오 (*.mp3)|*.mp3",
        };

        // 다운로드 폴더가 있으면 거기서 시작한다.
        var musicDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "YoutubeMp3");
        if (Directory.Exists(musicDirectory))
            dialog.InitialDirectory = musicDirectory;

        if (dialog.ShowDialog() != true)
            return;

        SetVolumeFile(dialog.FileName);
    }

    /// <summary>드롭된 경로들 중 첫 mp3 파일을 볼륨 조절 대상으로 지정한다.</summary>
    public void SetVolumeFiles(IEnumerable<string> paths)
    {
        var mp3 = paths.FirstOrDefault(p =>
            File.Exists(p) && Path.GetExtension(p).Equals(".mp3", StringComparison.OrdinalIgnoreCase));

        if (mp3 is null)
        {
            Status = "mp3 파일만 볼륨 조절이 가능합니다";
            return;
        }

        SetVolumeFile(mp3);
    }

    private void SetVolumeFile(string path)
    {
        VolumeFilePath = path;
        VolumeFileName = Path.GetFileName(path);
        Status = $"볼륨 조절 대상: {VolumeFileName}";
    }

    private bool CanAdjustVolume() => !IsAdjustingVolume && File.Exists(VolumeFilePath);

    /// <summary>지정한 dB만큼 볼륨을 키워 새 mp3로 저장한다.</summary>
    [RelayCommand(CanExecute = nameof(CanAdjustVolume))]
    private Task VolumeUpAsync() => AdjustVolumeAsync(VolumeDb);

    /// <summary>지정한 dB만큼 볼륨을 줄여 새 mp3로 저장한다.</summary>
    [RelayCommand(CanExecute = nameof(CanAdjustVolume))]
    private Task VolumeDownAsync() => AdjustVolumeAsync(-VolumeDb);

    private async Task AdjustVolumeAsync(double gainDb)
    {
        IsAdjustingVolume = true;
        Status = "볼륨 조절 중...";
        try
        {
            var inputPath = VolumeFilePath;
            var outputPath = await _audioGainService.AdjustGainAsync(inputPath, gainDb);
            var resultStatus = $"완료: {Path.GetFileName(outputPath)} ({gainDb:+0.#;-0.#}dB)";

            if (DeleteOriginalFileAfterAdjust)
            {
                try
                {
                    // 그 파일을 재생 중이면 MediaPlayer가 핸들을 잡고 있어 삭제가 실패한다. 먼저 재생을 끊는다.
                    _playerViewModel.ReleaseFile(inputPath);
                    await FileOperations.DeleteAsync(inputPath);
                    _playerViewModel.ReplacePath(inputPath, outputPath);
                    VolumeFilePath = outputPath;
                    VolumeFileName = Path.GetFileName(outputPath);
                    resultStatus += " · 기존 파일 삭제됨";
                }
                catch (Exception ex)
                {
                    resultStatus += $" · 기존 파일 삭제 실패: {ex.Message}";
                }
            }

            // 원본을 지운 경우엔 ReplacePath로 이미 목록에 들어가 있고, AddFiles는 같은 경로를 두 번 넣지 않는다.
            if (AddToPlaylistAfterAdjust)
            {
                _playerViewModel.AddFiles(new[] { outputPath });
                resultStatus += " · 재생목록에 추가됨";
            }

            Status = resultStatus;
            LastDownloadedFilePath = outputPath; // '폴더 열기'로 결과 파일을 바로 확인
        }
        catch (Exception ex)
        {
            Status = $"오류: {ex.Message}";
        }
        finally
        {
            IsAdjustingVolume = false;
        }
    }

    partial void OnSearchQueryChanged(string value) => SearchCommand.NotifyCanExecuteChanged();

    partial void OnIsSearchingChanged(bool value)
    {
        SearchCommand.NotifyCanExecuteChanged();
        LoadMoreResultsCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsLoadingMoreResultsChanged(bool value) => LoadMoreResultsCommand.NotifyCanExecuteChanged();

    partial void OnHasMoreResultsChanged(bool value) => LoadMoreResultsCommand.NotifyCanExecuteChanged();

    partial void OnSelectedSearchResultChanged(VideoSearchResult? value)
    {
        if (value is null)
            return;

        Url = value.Url;
    }

    partial void OnUrlChanged(string value)
    {
        DownloadCommand.NotifyCanExecuteChanged();
        DownloadOnlyCommand.NotifyCanExecuteChanged();
        AddNextCommand.NotifyCanExecuteChanged();
    }

    partial void OnLastDownloadedFilePathChanged(string? value) => OpenFolderCommand.NotifyCanExecuteChanged();
}
