namespace YoutubeMp3.Forms.ViewModels;

/// <summary>MP3 추출 대기열의 항목. 대기열[0]이 현재 처리 중인 항목이다.
/// PlayNext면 끝난 뒤 바로 재생하지 않고 지금 곡 다음 차례로 재생목록에 넣는다.</summary>
public sealed record QueuedExtraction(string Url, string Title, string AudioQuality, bool PlayNext = false);
