package com.kyeongrok.youtubemp3

import android.content.Context
import android.util.Log
import com.yausername.ffmpeg.FFmpeg
import com.yausername.youtubedl_android.YoutubeDL
import com.yausername.youtubedl_android.YoutubeDLRequest
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.File
import java.util.concurrent.TimeUnit

data class VideoSearchResult(
    val title: String,
    val channel: String,
    val duration: String,
    val url: String,
)

/**
 * yt-dlp 실행을 맡는다(데스크톱의 YoutubeService에 해당).
 * 유튜브가 바뀌면 앱에 들어 있는 yt-dlp는 금방 낡으므로, 켤 때 하루 한 번 최신판으로 올린다.
 */
object Engine {
    private const val TAG = "Engine"
    private const val PREFS = "engine"
    private const val KEY_LAST_UPDATE = "lastUpdate"

    private val ready = CompletableDeferred<Unit>()
    private val ffmpegReady = CompletableDeferred<Unit>()

    fun start(context: Context) {
        val appContext = context.applicationContext
        CoroutineScope(SupervisorJob() + Dispatchers.IO).launch {
            try {
                YoutubeDL.getInstance().init(appContext)
                FFmpeg.getInstance().init(appContext)
                ffmpegReady.complete(Unit)
                updateIfStale(appContext)
                ready.complete(Unit)
            } catch (e: Exception) {
                ffmpegReady.completeExceptionally(e)
                ready.completeExceptionally(e)
            }
        }
    }

    /** 함께 깔린 FFmpeg를 다른 곳(편집 화면)에서 쓰기 전에 풀려 있기를 기다린다. yt-dlp 업데이트는 기다리지 않는다. */
    suspend fun awaitFFmpeg() = ffmpegReady.await()

    private fun updateIfStale(context: Context) {
        val prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        val now = System.currentTimeMillis()
        if (now - prefs.getLong(KEY_LAST_UPDATE, 0) < TimeUnit.DAYS.toMillis(1)) return

        try {
            val status = YoutubeDL.getInstance().updateYoutubeDL(context, YoutubeDL.UpdateChannel.STABLE)
            Log.i(TAG, "yt-dlp update: $status")
            prefs.edit().putLong(KEY_LAST_UPDATE, now).apply()
        } catch (e: Exception) {
            // 오프라인 등으로 실패해도 들어 있는 버전으로 계속 쓴다.
            Log.w(TAG, "yt-dlp update failed", e)
        }
    }

    suspend fun search(query: String, maxResults: Int = 20): List<VideoSearchResult> {
        ready.await()
        return withContext(Dispatchers.IO) {
            val request = YoutubeDLRequest("ytsearch$maxResults:$query")
                .addOption("--flat-playlist")
                .addOption("--dump-single-json")
            parseSearchResults(YoutubeDL.getInstance().execute(request, null, false, null).out)
        }
    }

    /**
     * 로그인 쿠키로 계정의 YouTube 홈 추천 영상을 가져온다(PC판 GetRecommendedAsync와 같다).
     * :ytrec는 YouTube 홈이고 끝이 없으므로 받을 개수를 정해 둔다. 쿠키가 무효면 빈 목록이 온다.
     */
    suspend fun recommended(cookieFile: File, maxResults: Int = 30): List<VideoSearchResult> {
        ready.await()
        return withContext(Dispatchers.IO) {
            val request = YoutubeDLRequest(":ytrec")
                .addOption("--flat-playlist")
                .addOption("--dump-single-json")
                .addOption("--playlist-end", maxResults.toString())
                .addOption("--cookies", cookieFile.absolutePath)
            parseSearchResults(YoutubeDL.getInstance().execute(request, null, false, null).out)
        }
    }

    // 검색·추천 모두 --flat-playlist 항목이다. 채널·재생목록 같은 항목은 ID가 11자리 영상 ID가 아니므로 걸러 낸다.
    private fun parseSearchResults(json: String): List<VideoSearchResult> {
        val entries = JSONObject(json).optJSONArray("entries") ?: return emptyList()
        return (0 until entries.length()).map(entries::getJSONObject)
            .filter { it.optString("id").length == 11 }
            .map { entry ->
                VideoSearchResult(
                    title = entry.optString("title").ifEmpty { "(제목 없음)" },
                    channel = entry.optString("channel").takeUnless { it.isEmpty() || it == "null" }
                        ?: entry.optString("uploader").takeUnless { it == "null" }.orEmpty(),
                    duration = formatDuration(entry.optDouble("duration")),
                    url = "https://www.youtube.com/watch?v=${entry.getString("id")}",
                )
            }
    }

    /** [outputDirectory]에 MP3 한 개를 받아 그 파일을 돌려준다. */
    suspend fun downloadAudio(
        url: String,
        outputDirectory: File,
        audioQuality: String,
        processId: String,
        onProgress: (percent: Float, totalSize: String?) -> Unit,
    ): File {
        ready.await()
        return withContext(Dispatchers.IO) {
            val request = YoutubeDLRequest(url)
                .addOption("--no-playlist")
                .addOption("--extract-audio")
                .addOption("--audio-format", "mp3")
                .addOption("--audio-quality", audioQuality)
                // PC판과 같이 mp3로 바꾸는 FFmpeg 단계에서 음량을 -14 LUFS로 맞춘다. 변환과 한 번에 처리돼 재인코딩이 늘지 않는다.
                // loudnorm은 192kHz로 올려 내보내므로 mp3가 받는 44.1kHz로 다시 지정한다.
                .addOption("--postprocessor-args", "ExtractAudio+ffmpeg_o:-af loudnorm=I=-14:TP=-1.5:LRA=11 -ar 44100")
                .addOption("--embed-metadata")
                .addOption("-o", File(outputDirectory, "%(title)s.%(ext)s").absolutePath)

            // yt-dlp 진행 줄("[download]  45.3% of ~3.21MiB at ...")에서 받을 전체 용량을 꺼낸다.
            YoutubeDL.getInstance().execute(request, processId, false) { progress, _, line ->
                onProgress(progress, TOTAL_SIZE.find(line.orEmpty())?.groupValues?.get(1))
            }
            outputDirectory.listFiles { file -> file.extension == "mp3" }?.firstOrNull()
                ?: error("MP3 파일이 만들어지지 않았습니다.")
        }
    }

    private val TOTAL_SIZE = Regex("""of\s+~?\s*([\d.]+\s*[KMG]i?B)""")

    /** 바이트 수를 "4.2MB"처럼 읽기 쉽게 바꾼다. */
    fun formatSize(bytes: Long): String = when {
        bytes >= 1L shl 30 -> "%.2fGB".format(bytes / (1L shl 30).toDouble())
        bytes >= 1L shl 20 -> "%.1fMB".format(bytes / (1L shl 20).toDouble())
        bytes >= 1L shl 10 -> "%.0fKB".format(bytes / (1L shl 10).toDouble())
        else -> "${bytes}B"
    }

    fun cancel(processId: String) {
        YoutubeDL.getInstance().destroyProcessById(processId)
    }

    private fun formatDuration(seconds: Double): String {
        if (seconds.isNaN()) return ""
        val total = seconds.toLong()
        val hours = total / 3600
        val minutes = total % 3600 / 60
        val rest = total % 60
        return if (hours > 0) "%d:%02d:%02d".format(hours, minutes, rest) else "%d:%02d".format(minutes, rest)
    }
}
