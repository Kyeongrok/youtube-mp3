using Velopack;
using Velopack.Sources;

namespace YoutubeMp3.Forms;

/// <summary>
/// GitHub 릴리즈에 올라간 Velopack 패키지로 설치판을 업데이트한다.
/// Setup.exe로 설치한 경우에만 동작하고, 단일 exe·zip 판에서는 아무 일도 하지 않는다.
/// </summary>
public class UpdateService
{
    private const string RepositoryUrl = "https://github.com/Kyeongrok/youtube-mp3";

    private readonly UpdateManager _updateManager = new(new GithubSource(RepositoryUrl, null, false));
    private UpdateInfo? _pendingUpdate;

    public bool IsInstalled => _updateManager.IsInstalled;

    /// <summary>새 판이 있으면 그 버전 문자열을, 없거나 확인하지 못하면 null을 돌려준다.</summary>
    public async Task<string?> CheckForUpdateAsync()
    {
        if (!IsInstalled)
            return null;

        try
        {
            _pendingUpdate = await _updateManager.CheckForUpdatesAsync();
            return _pendingUpdate?.TargetFullRelease.Version.ToString();
        }
        catch
        {
            // 네트워크가 없거나 GitHub이 막혀도 앱 사용에는 지장이 없게 조용히 넘어간다.
            return null;
        }
    }

    public async Task DownloadUpdateAsync(Action<int>? onProgress = null)
    {
        if (_pendingUpdate is null)
            return;
        await _updateManager.DownloadUpdatesAsync(_pendingUpdate, onProgress);
    }

    public void ApplyUpdateAndRestart()
    {
        if (_pendingUpdate is null)
            return;
        _updateManager.ApplyUpdatesAndRestart(_pendingUpdate.TargetFullRelease);
    }
}
