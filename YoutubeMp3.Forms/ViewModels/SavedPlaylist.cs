using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using NAudio.Wave;

namespace YoutubeMp3.Forms.ViewModels;

/// <summary>이름을 붙여 저장해 두는 재생목록. 곡은 파일 경로로 기억한다.
/// 재생목록 관리 창에 이름·곡 수가 바로 반영되도록 변경을 알린다.</summary>
public partial class SavedPlaylist : ObservableObject
{
    [ObservableProperty]
    private string _name = "";

    public List<string> Paths { get; set; } = new();

    /// <summary>관리 창에 보이는 곡 수. Paths를 바꾼 뒤 NotifyCountChanged로 갱신한다.</summary>
    [JsonIgnore]
    public int Count => Paths.Count;

    public void NotifyCountChanged() => OnPropertyChanged(nameof(Count));
}

/// <summary>저장한 재생목록들을 %AppData%\YoutubeMp3\playlists.json 에 읽고 쓴다.</summary>
public static class SavedPlaylistStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "YoutubeMp3", "playlists.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static List<SavedPlaylist> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return new();
            return JsonSerializer.Deserialize<List<SavedPlaylist>>(File.ReadAllText(FilePath)) ?? new();
        }
        catch
        {
            // 읽기 실패는 무시(빈 목록으로 시작).
            return new();
        }
    }

    public static void Save(IEnumerable<SavedPlaylist> playlists)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            // 쓰는 도중 꺼져도 기존 파일이 깨지지 않게 임시 파일에 쓴 뒤 바꿔 넣는다.
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(playlists, Options));
            File.Move(temp, FilePath, overwrite: true);
        }
        catch
        {
            // 저장 실패는 무시.
        }
    }
}

/// <summary>곡 길이를 백그라운드에서 읽는다. 목록이 길어도 화면이 멈추지 않게 한 번에 두 곡씩만 연다.</summary>
public static class TrackDuration
{
    private static readonly SemaphoreSlim Gate = new(2);

    public static async Task<TimeSpan?> ReadAsync(string path)
    {
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run<TimeSpan?>(() =>
            {
                try
                {
                    // MediaFoundationReader는 파일 전체를 훑지 않고 헤더로 길이를 알아내 긴 파일도 빠르다.
                    using var reader = new MediaFoundationReader(path);
                    return reader.TotalTime;
                }
                catch
                {
                    return null;
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>1시간 미만은 m:ss, 이상은 h:mm:ss.</summary>
    public static string Format(TimeSpan time) =>
        time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : $"{(int)time.TotalMinutes}:{time.Seconds:00}";
}
