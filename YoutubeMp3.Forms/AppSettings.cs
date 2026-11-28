using System.IO;
using System.Text.Json;

namespace YoutubeMp3.Forms;

/// <summary>
/// 타이틀바 맨 왼쪽 햄버거(☰) 버튼의 설정 창에서 바꾸는 사용자 설정.
/// %AppData%\YoutubeMp3\settings.json에 저장해 다음 실행에도 유지한다.
/// </summary>
public sealed class AppSettings
{
    /// <summary>플레이어 화면 최소 창 높이의 기본값.</summary>
    public const double DefaultPlayerMinimumHeight = 800;

    /// <summary>창이 너무 납작해지지 않도록 설정에서 받아들이는 최소값(MainWindow의 MinHeight와 맞춘다).</summary>
    public const double MinimumAllowedPlayerHeight = 300;

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "YoutubeMp3", "settings.json");

    /// <summary>플레이어 화면으로 갈 때 창을 이 높이까지 키운다. 이미 더 크면 그대로 둔다.</summary>
    public double PlayerMinimumHeight { get; set; } = DefaultPlayerMinimumHeight;

    /// <summary>마지막으로 지정한 쿠키 파일(cookies.txt). 추천 피드는 로그인 쿠키가 있어야 나오므로 다음 실행에도 유지한다.</summary>
    public string? CookieFilePath { get; set; }

    /// <summary>앱 안의 내장 브라우저로 YouTube에 로그인해 뒀는지. true면 추천·다운로드에 그 로그인 쿠키를 쓴다.</summary>
    public bool IsYoutubeLoggedIn { get; set; }

    /// <summary>플레이어의 재생 조작(이전/재생/정지/다음·음량·반복)을 재생목록의 어느 쪽에 둘지.
    /// Bottom(기본)·Top은 가로 줄, Left·Right는 세로 막대.</summary>
    public string PlayerControlsPosition { get; set; } = "Bottom";

    /// <summary>예전 설정(왼쪽 세로 켜기). 읽을 때 PlayerControlsPosition = Left로 옮기고 더는 쓰지 않는다.</summary>
    public bool PlayerControlsOnLeft { get; set; }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath));
                if (loaded is not null)
                {
                    // 손으로 고친 값이 말이 안 되면 기본값으로 되돌린다.
                    if (loaded.PlayerMinimumHeight < MinimumAllowedPlayerHeight)
                        loaded.PlayerMinimumHeight = DefaultPlayerMinimumHeight;
                    if (loaded.PlayerControlsOnLeft)
                    {
                        loaded.PlayerControlsPosition = "Left";
                        loaded.PlayerControlsOnLeft = false;
                    }
                    if (loaded.PlayerControlsPosition is not ("Bottom" or "Top" or "Left" or "Right"))
                        loaded.PlayerControlsPosition = "Bottom";
                    return loaded;
                }
            }
        }
        catch
        {
            // 설정 파일이 없거나 깨졌으면 기본값으로 시작한다.
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(
                SettingsPath,
                JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // 저장 실패는 무시(이번 실행에만 적용된다).
        }
    }
}
