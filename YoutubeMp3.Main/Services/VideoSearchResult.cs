namespace YoutubeMp3.Main.Services;

/// <param name="ThumbnailUrl">영상 ID로 만든 썸네일 주소(320x180). 검색 결과마다 따로 조회하지 않아도 된다.</param>
public sealed record VideoSearchResult(string Title, string Channel, string Duration, string Url, string ThumbnailUrl);
