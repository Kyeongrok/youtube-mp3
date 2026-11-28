package com.kyeongrok.youtubemp3

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.media.AudioAttributes
import android.media.AudioFocusRequest
import android.media.AudioManager
import android.media.MediaPlayer
import androidx.core.content.ContextCompat
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow

data class PlayerState(
    val track: Track? = null,
    val isPlaying: Boolean = false,
    val positionMs: Int = 0,
    val durationMs: Int = 0,
    val queueIndex: Int = 0,
    val queueSize: Int = 0,
    /** 지금 재생 순서대로 늘어놓은 곡들이다. 재생목록이든 내 음악이든 튼 곳의 목록이 그대로 들어온다. */
    val queue: List<Track> = emptyList(),
    val repeatMode: RepeatMode = RepeatMode.StopAfterList,
)

/** 곡이 끝났을 때 다음에 무엇을 할지. PC 앱과 같은 네 가지이고 [Player.cycleRepeatMode]로 이 순서대로 돈다. */
enum class RepeatMode(val label: String) {
    RepeatAll("🔁 전체 반복"),
    StopAfterList("➡ 재생 후 정지"),
    RepeatOne("🔂 한 곡 반복"),
    Shuffle("🔀 셔플"),
}

object Player {
    private const val PREFS = "player"
    private const val KEY_REPEAT_MODE = "repeatMode"

    private var mediaPlayer: MediaPlayer? = null
    private var appContext: Context? = null
    private var queue = emptyList<Track>()
    private var repeatMode = RepeatMode.StopAfterList
    private var repeatModeLoaded = false
    private val mutableState = MutableStateFlow(PlayerState())
    val state = mutableState.asStateFlow()

    /** 저장해 둔 반복 모드를 한 번만 읽어 온다. 다음 실행 때도 마지막으로 고른 모드를 그대로 쓴다. */
    private fun loadRepeatMode(context: Context) {
        if (repeatModeLoaded) return
        repeatModeLoaded = true
        val saved = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getString(KEY_REPEAT_MODE, null)
        repeatMode = RepeatMode.entries.firstOrNull { it.name == saved } ?: RepeatMode.StopAfterList
        mutableState.value = mutableState.value.copy(repeatMode = repeatMode)
    }

    /** 전체 반복 → 재생 후 정지 → 한 곡 반복 → 셔플 순으로 바꾸고 저장한다. */
    fun cycleRepeatMode(context: Context) {
        loadRepeatMode(context)
        repeatMode = RepeatMode.entries[(repeatMode.ordinal + 1) % RepeatMode.entries.size]
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit()
            .putString(KEY_REPEAT_MODE, repeatMode.name).apply()
        mutableState.value = mutableState.value.copy(repeatMode = repeatMode)
    }

    private val attributes = AudioAttributes.Builder()
        .setUsage(AudioAttributes.USAGE_MEDIA)
        .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC)
        .build()

    /** 전화나 짧은 알림으로 잠깐 멈췄으면, 포커스가 돌아올 때 다시 튼다. */
    private var resumeOnGain = false

    /**
     * 다른 앱(유튜브 등)이 소리를 내기 시작하면 시스템이 알려 준다.
     * 아주 가져가면 멈추고, 잠깐이면 멈췄다가 돌아올 때 다시 튼다.
     */
    private val focusListener = AudioManager.OnAudioFocusChangeListener { change ->
        val player = mediaPlayer ?: return@OnAudioFocusChangeListener
        when (change) {
            AudioManager.AUDIOFOCUS_LOSS -> {
                resumeOnGain = false
                if (player.isPlaying) player.pause()
                abandonFocus()
            }
            AudioManager.AUDIOFOCUS_LOSS_TRANSIENT -> {
                resumeOnGain = player.isPlaying
                if (player.isPlaying) player.pause()
            }
            AudioManager.AUDIOFOCUS_LOSS_TRANSIENT_CAN_DUCK -> player.setVolume(0.2f, 0.2f)
            AudioManager.AUDIOFOCUS_GAIN -> {
                player.setVolume(1f, 1f)
                if (resumeOnGain) player.start()
                resumeOnGain = false
            }
        }
        refresh()
    }

    private val focusRequest = AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN)
        .setAudioAttributes(attributes)
        .setOnAudioFocusChangeListener(focusListener)
        .build()

    /** 이어폰을 뽑거나 블루투스가 끊기면 스피커로 소리가 새지 않게 멈춘다. */
    private val noisyReceiver = object : BroadcastReceiver() {
        override fun onReceive(context: Context, intent: Intent) {
            val player = mediaPlayer ?: return
            if (player.isPlaying) player.pause()
            resumeOnGain = false
            refresh()
        }
    }
    private var noisyRegistered = false

    fun play(context: Context, track: Track) = play(context, listOf(track), 0)

    fun play(context: Context, tracks: List<Track>, index: Int) {
        appContext = context.applicationContext
        loadRepeatMode(context.applicationContext)
        queue = tracks
        playFrom(index)
        if (mediaPlayer != null) PlaybackService.start(context)
    }

    /**
     * 지금 나오는 곡 바로 다음에 끼워 넣어, 이 곡이 끝나면 이어서 나오게 한다.
     * 재생 중인 목록이 없으면 그냥 바로 튼다. 이미 목록에 있던 같은 곡은 옛 자리에서 빼고 옮긴다.
     */
    fun insertNext(context: Context, track: Track) {
        val currentId = state.value.track?.id
        if (currentId == null || queue.isEmpty()) {
            play(context, track)
            return
        }
        if (track.id == currentId) return
        val rest = queue.filter { it.id != track.id }
        val current = rest.indexOfFirst { it.id == currentId }.takeIf { it >= 0 } ?: return
        val updated = rest.toMutableList().apply { add(current + 1, track) }
        queue = updated
        mutableState.value = mutableState.value.copy(queue = updated, queueIndex = current, queueSize = updated.size)
        // 끝나면 다음 곡을 고르는 콜백이 옛 자리를 기억하므로 새 자리로 다시 건다.
        mediaPlayer?.setOnCompletionListener { onCompleted(current) }
    }

    private fun audioManager() = appContext?.getSystemService(AudioManager::class.java)

    private fun requestFocus(): Boolean {
        val context = appContext ?: return false
        if (!noisyRegistered) {
            ContextCompat.registerReceiver(
                context,
                noisyReceiver,
                IntentFilter(AudioManager.ACTION_AUDIO_BECOMING_NOISY),
                ContextCompat.RECEIVER_NOT_EXPORTED,
            )
            noisyRegistered = true
        }
        return audioManager()?.requestAudioFocus(focusRequest) == AudioManager.AUDIOFOCUS_REQUEST_GRANTED
    }

    private fun abandonFocus() {
        audioManager()?.abandonAudioFocusRequest(focusRequest)
    }

    /** 마지막 곡에서 다음을 누르면 처음 곡으로, 첫 곡에서 이전을 누르면 마지막 곡으로 간다. */
    fun next() {
        if (queue.isEmpty()) return
        playFrom((state.value.queueIndex + 1) % queue.size)
    }

    /** 재생 순서에서 고른 곡으로 바로 넘어간다. */
    fun playAt(index: Int) {
        if (index in queue.indices) playFrom(index)
    }

    /**
     * 지금 재생 중 목록의 순서를 바꾼다. 나오고 있는 곡은 끊지 않고, 그 곡이 옮겨 간 자리를 따라가
     * 다음·이전 곡이 새 순서대로 이어지게 한다.
     */
    fun reorderQueue(ordered: List<Track>) {
        if (ordered.size != queue.size) return
        val currentId = state.value.track?.id
        queue = ordered
        val index = ordered.indexOfFirst { it.id == currentId }.takeIf { it >= 0 } ?: state.value.queueIndex
        mutableState.value = mutableState.value.copy(queue = ordered, queueIndex = index)
        // 끝나면 다음 곡을 고르는 콜백은 옛 자리를 기억하므로 새 자리로 다시 건다.
        mediaPlayer?.setOnCompletionListener { onCompleted(index) }
    }

    fun previous() {
        if (queue.isEmpty()) return
        playFrom((state.value.queueIndex - 1 + queue.size) % queue.size)
    }

    /** 파일이 지워졌거나 재생할 수 없으면 건너뛰고 뒤의 곡을 튼다. */
    private fun playFrom(index: Int) {
        release()
        val context = appContext ?: return
        for (position in index until queue.size) {
            val track = queue[position]
            val player = MediaPlayer.create(context, track.uri, null, attributes, 0) ?: continue
            player.setOnCompletionListener { onCompleted(position) }
            mediaPlayer = player
            resumeOnGain = false
            val granted = requestFocus()
            if (granted) player.start()
            mutableState.value = PlayerState(
                track,
                isPlaying = granted,
                durationMs = player.duration,
                queueIndex = position,
                queueSize = queue.size,
                queue = queue,
                repeatMode = repeatMode,
            )
            return
        }
        mutableState.value = PlayerState(repeatMode = repeatMode)
    }

    /** 곡이 끝까지 재생되면 반복 모드에 따라 다음 곡을 고른다. */
    private fun onCompleted(position: Int) {
        if (queue.isEmpty()) return
        when (repeatMode) {
            RepeatMode.RepeatOne -> playFrom(position)
            RepeatMode.RepeatAll -> playFrom((position + 1) % queue.size)
            RepeatMode.Shuffle -> {
                val next = if (queue.size == 1) 0 else queue.indices.filter { it != position }.random()
                playFrom(next)
            }
            RepeatMode.StopAfterList -> if (position + 1 < queue.size) {
                playFrom(position + 1)
            } else {
                mutableState.value = mutableState.value.copy(isPlaying = false, positionMs = 0)
                abandonFocus()
            }
        }
    }

    fun togglePause() {
        val player = mediaPlayer ?: return
        resumeOnGain = false
        if (player.isPlaying) {
            player.pause()
        } else if (requestFocus()) {
            player.setVolume(1f, 1f)
            player.start()
        }
        refresh()
    }

    /** 잠금화면·이어폰의 재생/일시정지 버튼처럼 원하는 상태가 정해진 경우다. */
    fun togglePauseIf(playing: Boolean) {
        if (mediaPlayer?.isPlaying == playing) togglePause()
    }

    /** 알림의 닫기 버튼: 재생을 끝내고 알림도 치운다. */
    fun stop() {
        release()
        abandonFocus()
        resumeOnGain = false
        queue = emptyList()
        mutableState.value = PlayerState(repeatMode = repeatMode)
    }

    /** 지금 위치에서 deltaMs만큼 앞뒤로 옮긴다. 곡의 처음과 끝을 넘지 않는다. */
    fun seekBy(deltaMs: Int) {
        val player = mediaPlayer ?: return
        seekTo((player.currentPosition + deltaMs).coerceIn(0, player.duration))
    }

    fun seekTo(positionMs: Int) {
        mediaPlayer?.seekTo(positionMs)
        refresh()
    }

    fun refresh() {
        val player = mediaPlayer ?: return
        mutableState.value = mutableState.value.copy(isPlaying = player.isPlaying, positionMs = player.currentPosition)
    }

    fun stopIfPlaying(track: Track) {
        if (state.value.track?.id == track.id) stop()
    }

    private fun release() {
        mediaPlayer?.release()
        mediaPlayer = null
    }
}
