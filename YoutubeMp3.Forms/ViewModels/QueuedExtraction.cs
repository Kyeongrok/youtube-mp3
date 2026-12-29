namespace YoutubeMp3.Forms.ViewModels;

/// <summary>MP3 추출 대기열의 항목. 대기열[0]이 현재 처리 중인 항목이다.
/// AfterDownload는 다 받은 뒤 그 곡을 어떻게 할지다.</summary>
public sealed record QueuedExtraction(string Url, string Title, string AudioQuality, AfterDownload AfterDownload = AfterDownload.PlayNow);

/// <summary>다 받은 곡을 어떻게 할지.</summary>
public enum AfterDownload
{
    /// <summary>전체 곡에 넣기만 하고 재생은 건드리지 않는다.</summary>
    None,

    /// <summary>바로 재생한다.</summary>
    PlayNow,

    /// <summary>지금 재생 중인 곡 다음 차례에 넣는다.</summary>
    PlayNext,
}
