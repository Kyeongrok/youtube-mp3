package com.kyeongrok.youtubemp3

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Bitmap
import android.webkit.CookieManager
import android.webkit.WebView
import android.webkit.WebViewClient
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.foundation.layout.Row
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import java.io.File
import kotlin.coroutines.resume

/**
 * PC판 YoutubeLogin과 같은 역할: 앱 안 WebView로 YouTube에 한 번 로그인해 두고,
 * 필요할 때 그 쿠키를 yt-dlp용 cookies.txt로 꺼낸다. WebView 쿠키는 앱이 꺼져도 남는다.
 */
object YoutubeLogin {
    private const val YOUTUBE_URL = "https://www.youtube.com/"
    const val LOGIN_URL =
        "https://accounts.google.com/ServiceLogin?service=youtube&continue=https%3A%2F%2Fwww.youtube.com%2F"

    private fun cookieFile(context: Context) = File(context.filesDir, "youtube-login-cookies.txt")

    private fun cookies(): String? = try {
        CookieManager.getInstance().getCookie(YOUTUBE_URL)
    } catch (_: Exception) {
        null // WebView가 없는 기기
    }

    /** YouTube가 로그인한 사용자에게만 심는 쿠키가 있는지. */
    fun isLoggedIn(): Boolean {
        val names = cookies()?.split(';')?.map { it.substringBefore('=').trim() } ?: return false
        return names.any { it == "LOGIN_INFO" || it == "SAPISID" || it == "__Secure-3PAPISID" }
    }

    /**
     * 로그인돼 있으면 보이지 않는 WebView로 YouTube를 한 번 열어 쿠키를 새로 고친 뒤 cookies.txt로 저장한다.
     * 로그인돼 있지 않으면 null.
     */
    suspend fun exportCookies(context: Context): File? {
        if (!isLoggedIn()) return null
        withContext(Dispatchers.Main) { refreshCookies(context) }
        if (!isLoggedIn()) return null
        val text = toNetscapeFormat(cookies() ?: return null)
        return withContext(Dispatchers.IO) { cookieFile(context).apply { writeText(text) } }
    }

    // YouTube 페이지를 한 번 열면 만료가 가까운 로그인 쿠키를 YouTube가 새것으로 바꿔 준다. 오래 걸리면 그냥 진행한다.
    @SuppressLint("SetJavaScriptEnabled")
    private suspend fun refreshCookies(context: Context) {
        val webView = WebView(context.applicationContext)
        try {
            webView.settings.javaScriptEnabled = true
            webView.settings.domStorageEnabled = true
            webView.settings.userAgentString = browserUserAgent(webView.settings.userAgentString)
            withTimeoutOrNull(15_000) {
                suspendCancellableCoroutine { continuation ->
                    webView.webViewClient = object : WebViewClient() {
                        override fun onPageFinished(view: WebView, url: String) {
                            if (continuation.isActive) continuation.resume(Unit)
                        }
                    }
                    webView.loadUrl(YOUTUBE_URL)
                }
            }
            CookieManager.getInstance().flush()
        } finally {
            webView.destroy()
        }
    }

    fun logout(context: Context) {
        try {
            CookieManager.getInstance().removeAllCookies(null)
            CookieManager.getInstance().flush()
        } catch (_: Exception) {
        }
        cookieFile(context).delete()
    }

    /**
     * 구글은 WebView("; wv")에서의 로그인을 막으므로 일반 크롬처럼 보이게 그 표시를 뗀다.
     */
    fun browserUserAgent(default: String): String =
        default.replace("; wv", "").replace(Regex("""Version/\d+(\.\d+)*\s"""), "")

    // WebView는 이름=값만 알려 주므로 도메인·만료는 YouTube 쿠키에 맞게 채운다(만료는 1년 뒤로).
    private fun toNetscapeFormat(cookies: String): String {
        val expires = System.currentTimeMillis() / 1000 + 365L * 24 * 3600
        val builder = StringBuilder("# Netscape HTTP Cookie File\n")
        cookies.split(';').map(String::trim).filter { '=' in it }.forEach { pair ->
            val name = pair.substringBefore('=')
            val value = pair.substringAfter('=')
            builder.append(".youtube.com\tTRUE\t/\tTRUE\t").append(expires)
                .append('\t').append(name).append('\t').append(value).append('\n')
        }
        return builder.toString()
    }
}

/** 전체 화면 로그인 창. 로그인을 마쳐 YouTube로 돌아오면 저절로 닫히고 [onLoggedIn]을 부른다. */
@SuppressLint("SetJavaScriptEnabled")
@Composable
fun YoutubeLoginDialog(onDismiss: () -> Unit, onLoggedIn: () -> Unit) {
    var loading by remember { mutableStateOf(true) }
    Dialog(onDismissRequest = onDismiss, properties = DialogProperties(usePlatformDefaultWidth = false)) {
        Surface(Modifier.fillMaxSize()) {
            Column(Modifier.fillMaxSize()) {
                Row(Modifier.fillMaxWidth().padding(start = 16.dp), verticalAlignment = Alignment.CenterVertically) {
                    Text(
                        "YouTube 로그인 - 로그인하면 자동으로 닫힙니다",
                        Modifier.weight(1f),
                        style = MaterialTheme.typography.titleSmall,
                    )
                    TextButton(onClick = onDismiss) { Text("닫기") }
                }
                if (loading) LinearProgressIndicator(Modifier.fillMaxWidth())
                AndroidView(
                    modifier = Modifier.weight(1f).fillMaxWidth(),
                    factory = { context ->
                        WebView(context).apply {
                            settings.javaScriptEnabled = true
                            settings.domStorageEnabled = true
                            settings.userAgentString = YoutubeLogin.browserUserAgent(settings.userAgentString)
                            CookieManager.getInstance().setAcceptCookie(true)
                            CookieManager.getInstance().setAcceptThirdPartyCookies(this, true)
                            webViewClient = object : WebViewClient() {
                                override fun onPageStarted(view: WebView, url: String, favicon: Bitmap?) {
                                    loading = true
                                }

                                override fun onPageFinished(view: WebView, url: String) {
                                    loading = false
                                    // 로그인 과정(accounts.google.com)을 지나 YouTube로 돌아왔을 때만 확인한다.
                                    if (url.contains("youtube.com") && YoutubeLogin.isLoggedIn()) {
                                        CookieManager.getInstance().flush()
                                        onLoggedIn()
                                    }
                                }
                            }
                            loadUrl(YoutubeLogin.LOGIN_URL)
                        }
                    },
                    onRelease = WebView::destroy,
                )
            }
        }
    }
}
