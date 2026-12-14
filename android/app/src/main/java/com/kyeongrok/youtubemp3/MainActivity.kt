package com.kyeongrok.youtubemp3

import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.material.icons.filled.Home
import androidx.compose.material3.ElevatedCard
import androidx.compose.ui.graphics.vector.ImageVector
import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Color
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.compose.foundation.background
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.clickable
import androidx.compose.foundation.combinedClickable
import androidx.compose.material3.Checkbox
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.layout.width
import androidx.compose.material.icons.filled.KeyboardArrowUp
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.MoreVert
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material.icons.filled.Edit
import androidx.compose.material.icons.filled.Menu
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import androidx.compose.material.icons.filled.Search
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ColorScheme
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilledIconButton
import androidx.compose.material3.FloatingActionButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Slider
import androidx.compose.material3.Surface
import androidx.compose.material3.Tab
import androidx.compose.material3.TabRow
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.spring
import androidx.compose.animation.core.tween
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.gestures.drag
import androidx.compose.foundation.lazy.grid.rememberLazyGridState
import androidx.compose.material3.CardDefaults
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.pointer.positionChange
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.zIndex
import androidx.compose.ui.draw.shadow
import androidx.compose.foundation.gestures.detectDragGestures
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color as ComposeColor
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import kotlinx.coroutines.delay
import android.widget.Toast
import android.content.ClipboardManager
import android.content.Context
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.pager.HorizontalPager
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.runtime.rememberCoroutineScope
import kotlinx.coroutines.launch
import androidx.compose.material3.CircularProgressIndicator
import android.app.Activity
import androidx.compose.material3.OutlinedButton
import androidx.compose.material.icons.automirrored.filled.ExitToApp

// 목록 끝 항목이 화면 아래에 붙지 않도록 조금 띄운다.
internal val ListPadding = PaddingValues(bottom = 16.dp)

/** 앱 안의 화면들이다. None은 음악(YoutubeMp3) 화면이고 Home은 앱을 고르는 첫 화면이다. */
private enum class MiniGame { Home, None, Saju }

private class AppEntry(val label: String, val icon: ImageVector, val target: MiniGame)

private val GAME_ENTRIES = listOf(
    AppEntry("사주", AppIcons.Saju, MiniGame.Saju),
)

private val APP_ENTRIES = listOf(AppEntry("음악", AppIcons.Music, MiniGame.None)) + GAME_ENTRIES

/** 저장된 순서대로 늘어놓고, 저장된 뒤에 새로 생긴 앱은 맨 뒤에 붙인다. */
private fun orderedEntries(order: List<String>): List<AppEntry> {
    val saved = order.mapNotNull { name -> APP_ENTRIES.find { it.target.name == name } }
    return saved + APP_ENTRIES.filter { it !in saved }
}

class MainActivity : ComponentActivity() {
    private val viewModel: MainViewModel by viewModels()

    private val notificationPermission =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        requestNotificationPermission()
        handleShare(intent)

        setContent {
            val themeMode by viewModel.themeMode.collectAsStateWithLifecycle()
            val colorTheme by viewModel.colorTheme.collectAsStateWithLifecycle()
            val dark = isDarkTheme(themeMode)
            // 앱 테마가 시스템과 달라도 상태바 아이콘이 배경과 대비되도록 맞춘다.
            LaunchedEffect(dark) {
                val style = SystemBarStyle.auto(Color.TRANSPARENT, Color.TRANSPARENT) { dark }
                enableEdgeToEdge(statusBarStyle = style, navigationBarStyle = style)
            }
            val trimming by viewModel.trimming.collectAsStateWithLifecycle()
            AppTheme(dark, colorTheme) {
                Box(Modifier.fillMaxSize()) {
                    MainScreen(viewModel)
                    // 편집 화면은 어느 탭에서 열든 화면 전체를 덮는다.
                    trimming?.let { track -> TrimScreen(track, viewModel, onDismiss = viewModel::closeTrim) }
                }
            }
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handleShare(intent)
    }

    private fun handleShare(intent: Intent?) {
        if (intent?.action != Intent.ACTION_SEND) return
        intent.getStringExtra(Intent.EXTRA_TEXT)?.let(MainViewModel::extractUrl)?.let { url ->
            viewModel.download(url, url)
        }
        // 화면을 돌려도 같은 공유를 다시 처리하지 않도록 비운다.
        intent.action = null
    }

    private fun requestNotificationPermission() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
            checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) {
            notificationPermission.launch(Manifest.permission.POST_NOTIFICATIONS)
        }
    }
}

@Composable
private fun isDarkTheme(mode: ThemeMode) = when (mode) {
    ThemeMode.System -> isSystemInDarkTheme()
    ThemeMode.Light -> false
    ThemeMode.Dark -> true
}

@Composable
private fun AppTheme(dark: Boolean, color: ColorTheme, content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = if (dark) darkColorScheme() else lightScheme(color),
        content = { Surface(Modifier.fillMaxSize(), content = content) },
    )
}

private fun lightScheme(color: ColorTheme): ColorScheme {
    if (color == ColorTheme.Purple) return lightColorScheme()
    val primary = ComposeColor(color.primary)
    val container = ComposeColor(color.container)
    val onContainer = ComposeColor(color.onContainer)
    val secondaryContainer = ComposeColor(color.secondaryContainer)
    val background = ComposeColor(color.background)
    val variant = ComposeColor(color.surfaceVariant)
    return lightColorScheme(
        primary = primary,
        primaryContainer = container,
        onPrimaryContainer = onContainer,
        secondary = primary,
        secondaryContainer = secondaryContainer,
        onSecondaryContainer = onContainer,
        tertiary = primary,
        tertiaryContainer = container,
        onTertiaryContainer = onContainer,
        background = background,
        surface = background,
        surfaceVariant = variant,
        surfaceTint = primary,
        surfaceContainerLowest = ComposeColor.White,
        surfaceContainerLow = background,
        surfaceContainer = variant,
        surfaceContainerHigh = variant,
        surfaceContainerHighest = variant,
    )
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun MainScreen(viewModel: MainViewModel) {
    val context = LocalContext.current
    // 탭은 좌우로 쓸어서도 넘길 수 있도록 페이저로 둔다.
    val pager = rememberPagerState(initialPage = AppSettings.loadMusicTab(context).coerceIn(0, 3)) { 4 }
    val tab = pager.currentPage
    val tabScope = rememberCoroutineScope()
    val selectTab: (Int) -> Unit = { tabScope.launch { pager.animateScrollToPage(it) } }
    val downloads by Downloads.items.collectAsStateWithLifecycle()
    val update by viewModel.update.collectAsStateWithLifecycle()
    val updateProgress by viewModel.updateProgress.collectAsStateWithLifecycle()
    val homeOrder by viewModel.homeOrder.collectAsStateWithLifecycle()
    var updateAsked by rememberSaveable { mutableStateOf(false) }
    // 처음 켜면 마지막으로 쓰던 화면을, 기록이 없으면 앱 고르는 화면을 연다.
    var game by rememberSaveable {
        val last = AppSettings.loadLastScreen(context)
        mutableStateOf(MiniGame.entries.find { it.name == last && it != MiniGame.Home } ?: MiniGame.Home)
    }
    var settingsOpen by rememberSaveable { mutableStateOf(false) }

    var nowPlayingOpen by rememberSaveable { mutableStateOf(false) }
    // 화면을 돌려 다시 그릴 때는 들어온 것으로 치지 않도록 직전 화면을 함께 기억한다.
    var enteredGame by rememberSaveable { mutableStateOf<MiniGame?>(null) }
    LaunchedEffect(game) {
        if (game != MiniGame.Home) AppSettings.saveLastScreen(context, game.name)
        // 음악 화면은 마지막에 보던 탭으로 열고, 노래가 나오고 있으면 지금 재생 중 목록을 위에 띄운다.
        if (game != enteredGame && game == MiniGame.None && Player.state.value.isPlaying) nowPlayingOpen = true
        enteredGame = game
    }
    if (nowPlayingOpen) NowPlayingSheet(viewModel, onDismiss = { nowPlayingOpen = false })
    LaunchedEffect(tab) { AppSettings.saveMusicTab(context, tab) }
    BackHandler(game != MiniGame.Home) { game = MiniGame.Home }

    val checkingUpdate by viewModel.checkingUpdate.collectAsStateWithLifecycle()
    var confirmExit by remember { mutableStateOf(false) }
    val checkUpdate = {
        viewModel.checkForUpdate { result ->
            when (result) {
                // 예전에 '나중에'를 눌렀어도 직접 확인했으면 설치 안내를 다시 띄운다.
                is UpdateCheck.Newer -> updateAsked = false
                is UpdateCheck.UpToDate ->
                    Toast.makeText(context, "최신 버전입니다 (v${BuildConfig.VERSION_NAME})", Toast.LENGTH_SHORT).show()
                is UpdateCheck.Failed -> Toast.makeText(context, result.message, Toast.LENGTH_LONG).show()
            }
        }
    }
    val exitApp = {
        Downloads.items.value
            .filter { it.status == DownloadStatus.Queued || it.status == DownloadStatus.Running }
            .forEach { Downloads.cancel(it.id) }
        // 재생을 멈추면 재생 알림과 서비스도 스스로 내려간다.
        Player.stop()
        (context as? Activity)?.finishAndRemoveTask()
        Unit
    }
    val requestExit = {
        val busy = Downloads.items.value.any { it.status == DownloadStatus.Queued || it.status == DownloadStatus.Running }
        if (busy) confirmExit = true else exitApp()
    }
    if (confirmExit) {
        AlertDialog(
            onDismissRequest = { confirmExit = false },
            title = { Text("앱 종료") },
            text = { Text("진행 중인 다운로드가 취소됩니다. 종료할까요?") },
            confirmButton = {
                TextButton(onClick = {
                    confirmExit = false
                    exitApp()
                }) { Text("종료") }
            },
            dismissButton = { TextButton(onClick = { confirmExit = false }) { Text("취소") } },
        )
    }

    if (settingsOpen) {
        SettingsDialog(
            viewModel,
            onDismiss = { settingsOpen = false },
            checkingUpdate = checkingUpdate,
            onCheckUpdate = checkUpdate,
            onExit = {
                settingsOpen = false
                requestExit()
            },
        )
    }

    update?.takeIf { !updateAsked }?.let { release ->
        AlertDialog(
            onDismissRequest = { updateAsked = true },
            title = { Text("새 버전") },
            text = { Text("새 버전 ${release.version}이 나왔습니다. 받아서 설치할까요?") },
            confirmButton = {
                TextButton(onClick = {
                    updateAsked = true
                    viewModel.installUpdate()
                }) { Text("설치") }
            },
            dismissButton = { TextButton(onClick = { updateAsked = true }) { Text("나중에") } },
        )
    }

    Scaffold(
        topBar = {
            when (game) {
                MiniGame.Saju -> SajuTopBar(onBack = { game = MiniGame.Home })
                MiniGame.Home -> TopAppBar(
                    title = { AppTitle() },
                    actions = {
                        IconButton(onClick = { settingsOpen = true }) {
                            Icon(Icons.Filled.Settings, contentDescription = "설정")
                        }
                    },
                )
                MiniGame.None -> TopAppBar(title = { AppTitle() })
            }
        },
        bottomBar = { PlayerBar(onOpen = { nowPlayingOpen = true }) },
        // 한 손으로 누르기 쉽게 메뉴는 오른쪽 아래에 둔다.
        floatingActionButton = {
            if (game == MiniGame.None || game == MiniGame.Home) {
                MenuButton(
                    onGame = { game = it },
                    onSettings = { settingsOpen = true },
                    onCheckUpdate = checkUpdate,
                    onExit = requestExit,
                )
            }
        },
    ) { padding ->
        if (game == MiniGame.Home) {
            HomeScreen(
                modifier = Modifier.padding(padding),
                update = update?.version,
                updateProgress = updateProgress,
                onInstall = viewModel::installUpdate,
                onOpen = { game = it },
                entries = remember(homeOrder) { orderedEntries(homeOrder) },
                onReorder = { entries -> viewModel.setHomeOrder(entries.map { it.target.name }) },
                onExit = requestExit,
            )
            return@Scaffold
        }
        if (game == MiniGame.Saju) {
            Column(Modifier.padding(padding).fillMaxSize()) { SajuScreen(viewModel) }
            return@Scaffold
        }
        Column(Modifier.padding(padding).fillMaxSize()) {
            update?.let { release ->
                val progress = updateProgress
                if (progress == null) {
                    TextButton(onClick = viewModel::installUpdate, modifier = Modifier.fillMaxWidth()) {
                        Text("새 버전 ${release.version} 설치")
                    }
                } else {
                    LinearProgressIndicator(progress = { progress }, modifier = Modifier.fillMaxWidth())
                }
            }
            TabRow(selectedTabIndex = tab) {
                Tab(tab == 0, { selectTab(0) }, text = { Text("검색") })
                Tab(tab == 1, { selectTab(1) }, text = { Text("다운로드 (${downloads.size})") })
                Tab(tab == 2, { selectTab(2) }, text = { Text("내 음악") })
                Tab(tab == 3, { selectTab(3) }, text = { Text("재생목록") })
            }
            HorizontalPager(state = pager, modifier = Modifier.weight(1f).fillMaxWidth()) { page ->
                Column(Modifier.fillMaxSize()) {
                    when (page) {
                        0 -> SearchTab(viewModel)
                        1 -> DownloadsTab(downloads)
                        2 -> LibraryTab(viewModel)
                        else -> PlaylistTab(viewModel)
                    }
                }
            }
        }
    }
}

@Composable
private fun MenuButton(
    onGame: (MiniGame) -> Unit,
    onSettings: () -> Unit,
    onCheckUpdate: () -> Unit,
    onExit: () -> Unit,
) {
    var expanded by remember { mutableStateOf(false) }

    Box {
        FloatingActionButton(onClick = { expanded = true }) {
            Icon(Icons.Filled.Menu, contentDescription = "메뉴")
        }
        DropdownMenu(expanded, { expanded = false }) {
            DropdownMenuItem(
                text = { Text("처음 화면") },
                leadingIcon = { Icon(Icons.Filled.Home, contentDescription = null) },
                onClick = {
                    expanded = false
                    onGame(MiniGame.Home)
                },
            )
            HorizontalDivider()
            GAME_ENTRIES.forEach { entry ->
                DropdownMenuItem(
                    text = { Text(entry.label) },
                    leadingIcon = { Icon(entry.icon, contentDescription = null) },
                    onClick = {
                        expanded = false
                        onGame(entry.target)
                    },
                )
            }
            HorizontalDivider()
            DropdownMenuItem(
                text = { Text("설정") },
                leadingIcon = { Icon(Icons.Filled.Settings, contentDescription = null) },
                onClick = {
                    expanded = false
                    onSettings()
                },
            )
            DropdownMenuItem(
                text = { Text("업데이트 확인") },
                leadingIcon = { Icon(Icons.Filled.Refresh, contentDescription = null) },
                onClick = {
                    expanded = false
                    onCheckUpdate()
                },
            )
            DropdownMenuItem(
                text = { Text("앱 종료") },
                leadingIcon = { Icon(Icons.AutoMirrored.Filled.ExitToApp, contentDescription = null) },
                onClick = {
                    expanded = false
                    onExit()
                },
            )
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun SettingsDialog(
    viewModel: MainViewModel,
    onDismiss: () -> Unit,
    checkingUpdate: Boolean,
    onCheckUpdate: () -> Unit,
    onExit: () -> Unit,
) {
    val themeMode by viewModel.themeMode.collectAsStateWithLifecycle()
    val colorTheme by viewModel.colorTheme.collectAsStateWithLifecycle()
    val dark = isDarkTheme(themeMode)

    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text("설정") },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState())) {
                Text("테마", style = MaterialTheme.typography.titleSmall)
                ThemeMode.entries.forEach { mode ->
                    Row(
                        Modifier.fillMaxWidth().clickable { viewModel.setThemeMode(mode) }.padding(vertical = 12.dp),
                        verticalAlignment = Alignment.CenterVertically,
                    ) {
                        RadioButton(selected = mode == themeMode, onClick = null)
                        Text(mode.label, Modifier.padding(start = 12.dp))
                    }
                }
                if (!dark) {
                    Text(
                        "색상",
                        Modifier.padding(top = 12.dp, bottom = 8.dp),
                        style = MaterialTheme.typography.titleSmall,
                    )
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        ColorTheme.entries.forEach { color ->
                            ColorSwatch(color, color == colorTheme) { viewModel.setColorTheme(color) }
                        }
                    }
                }
                Text(
                    "앱 (지금 v${BuildConfig.VERSION_NAME})",
                    Modifier.padding(top = 12.dp, bottom = 4.dp),
                    style = MaterialTheme.typography.titleSmall,
                )
                FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedButton(onClick = onCheckUpdate, enabled = !checkingUpdate) {
                        Text(if (checkingUpdate) "확인 중..." else "업데이트 확인")
                    }
                    OutlinedButton(onClick = onExit) { Text("앱 종료") }
                }
                val loggedIn by viewModel.loggedIn.collectAsStateWithLifecycle()
                if (loggedIn) {
                    Text(
                        "YouTube (추천 영상용 로그인)",
                        Modifier.padding(top = 12.dp, bottom = 4.dp),
                        style = MaterialTheme.typography.titleSmall,
                    )
                    OutlinedButton(onClick = viewModel::logout) { Text("YouTube 로그아웃") }
                }
            }
        },
        confirmButton = { TextButton(onClick = onDismiss) { Text("닫기") } },
    )
}

@Composable
private fun ColorSwatch(color: ColorTheme, selected: Boolean, onClick: () -> Unit) {
    Box(
        Modifier
            .size(36.dp)
            .background(ComposeColor(color.primary), CircleShape)
            .clip(CircleShape)
            .clickable(onClick = onClick)
            .semantics { contentDescription = color.label },
        contentAlignment = Alignment.Center,
    ) {
        if (selected) Icon(Icons.Filled.Check, contentDescription = null, tint = ComposeColor.White)
    }
}

@Composable
private fun SearchTab(viewModel: MainViewModel) {
    var input by rememberSaveable { mutableStateOf("") }
    val results by viewModel.results.collectAsStateWithLifecycle()
    val searching by viewModel.searching.collectAsStateWithLifecycle()
    val error by viewModel.error.collectAsStateWithLifecycle()
    val quality by viewModel.quality.collectAsStateWithLifecycle()
    val context = LocalContext.current

    Column(Modifier.padding(horizontal = 16.dp).fillMaxSize()) {
        val loginRequested by viewModel.loginRequested.collectAsStateWithLifecycle()
        if (loginRequested) YoutubeLoginDialog(onDismiss = viewModel::dismissLogin, onLoggedIn = viewModel::onLoggedIn)
        // 검색 전 빈 화면 대신 로그인돼 있으면 내 추천 영상을 먼저 보여 준다(PC판과 같다).
        LaunchedEffect(Unit) {
            if (results.isEmpty() && YoutubeLogin.isLoggedIn()) viewModel.recommend()
        }
        Row(Modifier.fillMaxWidth().padding(top = 12.dp), verticalAlignment = Alignment.CenterVertically) {
            OutlinedTextField(
                value = input,
                onValueChange = { input = it },
                label = { Text("검색어 또는 주소") },
                singleLine = true,
                keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search),
                keyboardActions = KeyboardActions(onSearch = { viewModel.submit(input) }),
                trailingIcon = {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        // 입력한 검색어·주소를 한 번에 지운다. 비어 있을 때는 숨긴다.
                        if (input.isNotEmpty()) {
                            IconButton(onClick = { input = "" }) {
                                Icon(Icons.Filled.Close, contentDescription = "지우기")
                            }
                        }
                        IconButton(onClick = { viewModel.submit(input) }) {
                            Icon(Icons.Filled.Search, contentDescription = "검색")
                        }
                    }
                },
                modifier = Modifier.weight(1f),
            )
            // 로그인한 계정의 YouTube 홈 추천. 로그인돼 있지 않으면 로그인 창부터 띄운다.
            // 이전에 붙여넣은 주소가 남아 있으면 추천 결과와 헷갈리므로 지운다.
            OutlinedButton(
                onClick = {
                    input = ""
                    viewModel.recommend()
                },
                enabled = !searching,
                modifier = Modifier.padding(start = 8.dp, top = 8.dp),
            ) { Text("추천") }
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            MainViewModel.QUALITIES.forEach { option ->
                FilterChip(
                    selected = option == quality,
                    onClick = { viewModel.quality.value = option },
                    label = { Text(option) },
                )
            }
        }
        if (searching) LinearProgressIndicator(Modifier.fillMaxWidth())
        error?.let { Text(it, color = MaterialTheme.colorScheme.error, maxLines = 4) }
        LazyColumn(Modifier.weight(1f).fillMaxWidth(), contentPadding = ListPadding) {
            items(results, key = { it.url }) { result ->
                // 줄을 누르면 받기(끝나면 바로 재생)와 추가(지금 곡 다음에 재생) 중에 고른다.
                var menuOpen by remember { mutableStateOf(false) }
                Box {
                    Column(
                        Modifier.fillMaxWidth()
                            .clickable { menuOpen = true }
                            .padding(vertical = 8.dp),
                    ) {
                        Text(result.title, maxLines = 2, overflow = TextOverflow.Ellipsis)
                        Text(
                            listOf(result.channel, result.duration).filter(String::isNotEmpty).joinToString(" · "),
                            style = MaterialTheme.typography.bodySmall,
                            maxLines = 1,
                        )
                    }
                    DropdownMenu(menuOpen, { menuOpen = false }) {
                        listOf(false, true).forEach { playNext ->
                            DropdownMenuItem(
                                text = { Text(if (playNext) "추가 (지금 곡 다음에 재생)" else "받기 (끝나면 바로 재생)") },
                                onClick = {
                                    menuOpen = false
                                    viewModel.download(result.title, result.url, playNext)
                                },
                            )
                        }
                    }
                }
                HorizontalDivider()
            }
        }
        // 엄지로 누르기 쉽게 아래쪽에 둔다. 오른쪽은 메뉴 버튼 자리라 비워 둔다.
        // 받기: 끝나면 바로 재생 / 추가: 지금 재생 중인 곡 다음 순서에 넣는다.
        Row(
            Modifier.fillMaxWidth().padding(top = 8.dp, bottom = 12.dp, end = 72.dp),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            listOf(false, true).forEach { playNext ->
                Button(
                    onClick = {
                        val url = readClipboardText(context)?.let(MainViewModel::extractUrl)
                        if (url == null) {
                            Toast.makeText(context, "클립보드에 주소가 없습니다.", Toast.LENGTH_SHORT).show()
                        } else {
                            input = url
                            viewModel.download(url, url, playNext)
                            val message = if (playNext) "받기 시작: 끝나면 지금 곡 다음에 재생합니다." else "받기 시작: 끝나면 바로 재생합니다."
                            Toast.makeText(context, message, Toast.LENGTH_SHORT).show()
                        }
                    },
                    modifier = Modifier.weight(1f),
                ) { Text(if (playNext) "링크 추가" else "링크 받기", maxLines = 1) }
            }
        }
    }
}

private fun readClipboardText(context: Context): String? {
    val clipboard = context.getSystemService(ClipboardManager::class.java) ?: return null
    val clip = clipboard.primaryClip ?: return null
    if (clip.itemCount == 0) return null
    return clip.getItemAt(0).coerceToText(context)?.toString()?.trim()?.takeIf(String::isNotEmpty)
}

@Composable
private fun DownloadsTab(downloads: List<DownloadItem>) {
    Column(Modifier.padding(horizontal = 16.dp).fillMaxSize()) {
        TextButton(onClick = Downloads::clearFinished, modifier = Modifier.align(Alignment.End)) {
            Text("끝난 항목 지우기")
        }
        LazyColumn(Modifier.fillMaxSize(), contentPadding = ListPadding) {
            items(downloads.reversed(), key = { it.id }) { item ->
                Column(Modifier.fillMaxWidth().padding(vertical = 8.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Text(item.title, Modifier.weight(1f), maxLines = 2, overflow = TextOverflow.Ellipsis)
                        if (item.status == DownloadStatus.Queued || item.status == DownloadStatus.Running) {
                            IconButton(onClick = { Downloads.cancel(item.id) }) {
                                Icon(Icons.Filled.Close, contentDescription = "취소")
                            }
                        }
                    }
                    if (item.status == DownloadStatus.Running) {
                        LinearProgressIndicator(progress = { item.progress }, modifier = Modifier.fillMaxWidth())
                    }
                    Text(
                        item.message,
                        style = MaterialTheme.typography.bodySmall,
                        color = if (item.status == DownloadStatus.Failed) {
                            MaterialTheme.colorScheme.error
                        } else {
                            MaterialTheme.colorScheme.onSurface
                        },
                        maxLines = 4,
                    )
                }
                HorizontalDivider()
            }
        }
    }
}

private enum class LibrarySource(val label: String) {
    Downloaded("받은 음악"),
    Device("기기 음악"),
    Recordings("녹음"),
}

/** 이 앱이 받은 곡, 기기의 다른 음악, 녹음을 나눠 보여 준다. */
@OptIn(ExperimentalMaterial3Api::class, ExperimentalFoundationApi::class)
@Composable
private fun LibraryTab(viewModel: MainViewModel) {
    val downloaded by viewModel.tracks.collectAsStateWithLifecycle()
    val device by viewModel.deviceTracks.collectAsStateWithLifecycle()
    val scanning by viewModel.scanning.collectAsStateWithLifecycle()
    val playlists by viewModel.playlists.collectAsStateWithLifecycle()
    val context = LocalContext.current
    var source by rememberSaveable { mutableStateOf(LibrarySource.Downloaded) }
    var menuFor by remember { mutableStateOf<Long?>(null) }
    var adding by remember { mutableStateOf<Track?>(null) }
    val deleteFromDevice = rememberTrackDeleter(viewModel)
    val renameTrack = rememberTrackRenamer(viewModel)
    val deleteTracks = rememberTracksDeleter(viewModel)
    val haptic = LocalHapticFeedback.current
    // 곡을 길게 누르면 선택 모드가 된다. 하나라도 골라져 있는 동안이 선택 모드다.
    var selected by remember { mutableStateOf<Set<Long>>(emptySet()) }
    val selecting = selected.isNotEmpty()
    BackHandler(selecting) { selected = emptySet() }
    LaunchedEffect(source) { selected = emptySet() }
    LaunchedEffect(Unit) {
        viewModel.refreshTracks()
        viewModel.refreshDeviceTracks()
    }

    val music = remember(device) { device.filter { !it.isRecording } }
    // 녹음은 제목보다 언제 녹음했는지로 찾게 되므로 최신순으로 둔다.
    val recordings = remember(device) { device.filter { it.isRecording }.sortedByDescending { it.dateAdded } }
    val tracks = when (source) {
        LibrarySource.Downloaded -> downloaded
        LibrarySource.Device -> music
        LibrarySource.Recordings -> recordings
    }

    // 지워졌거나 목록에서 빠진 곡은 선택에서도 뺀다.
    LaunchedEffect(tracks) {
        val ids = tracks.mapTo(HashSet()) { it.id }
        if (!ids.containsAll(selected)) selected = selected intersect ids
    }

    Column(Modifier.fillMaxSize()) {
        if (source != LibrarySource.Downloaded) AudioPermissionBar(viewModel)
        if (selecting) {
            Row(Modifier.fillMaxWidth().padding(start = 4.dp), verticalAlignment = Alignment.CenterVertically) {
                IconButton(onClick = { selected = emptySet() }) {
                    Icon(Icons.Filled.Close, contentDescription = "선택 취소")
                }
                Text("${selected.size}개 선택", Modifier.weight(1f), style = MaterialTheme.typography.titleMedium)
                val all = selected.size == tracks.size
                TextButton(onClick = {
                    selected = if (all) emptySet() else tracks.mapTo(HashSet()) { it.id }
                }) { Text(if (all) "선택 해제" else "전체 선택") }
                IconButton(onClick = {
                    deleteTracks(tracks.filter { it.id in selected }, source == LibrarySource.Downloaded) {
                        selected = emptySet()
                    }
                }) {
                    Icon(Icons.Filled.Delete, contentDescription = "선택한 곡 삭제")
                }
            }
        } else Row(Modifier.fillMaxWidth().padding(start = 12.dp), verticalAlignment = Alignment.CenterVertically) {
            Row(
                Modifier.weight(1f).horizontalScroll(rememberScrollState()),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
            ) {
                LibrarySource.entries.forEach { item ->
                    val count = when (item) {
                        LibrarySource.Downloaded -> downloaded.size
                        LibrarySource.Device -> music.size
                        LibrarySource.Recordings -> recordings.size
                    }
                    FilterChip(
                        selected = source == item,
                        onClick = { source = item },
                        label = { Text("${item.label} $count") },
                    )
                }
            }
            if (scanning) {
                CircularProgressIndicator(Modifier.padding(12.dp).size(24.dp), strokeWidth = 2.dp)
            } else {
                IconButton(onClick = {
                    viewModel.scanDevice { found ->
                        val message = if (found > 0) "새 파일 ${found}개를 찾았습니다." else "새로 찾은 파일이 없습니다."
                        Toast.makeText(context, message, Toast.LENGTH_SHORT).show()
                    }
                }) {
                    Icon(Icons.Filled.Refresh, contentDescription = "기기 스캔")
                }
            }
        }

        if (tracks.isEmpty()) {
            Text(
                when (source) {
                    LibrarySource.Downloaded -> "받은 음악이 없습니다. 파일은 Music/YoutubeMp3에 저장됩니다."
                    LibrarySource.Device -> "기기에서 음악을 찾지 못했습니다. 오른쪽 위 새로고침으로 저장소를 다시 훑어보세요."
                    LibrarySource.Recordings -> "녹음 파일이 없습니다. 오른쪽 위 새로고침으로 저장소를 다시 훑어보세요."
                },
                Modifier.padding(16.dp),
            )
        }
        LazyColumn(Modifier.fillMaxSize(), contentPadding = ListPadding) {
            itemsIndexed(tracks, key = { _, track -> track.id }) { index, track ->
                // 누른 곡부터 목록 끝까지 이어서 튼다. 길게 누르면 선택 모드로 들어가고, 그 동안은 눌러서 고른다.
                val checked = track.id in selected
                Row(
                    Modifier.fillMaxWidth()
                        .combinedClickable(
                            onClick = {
                                if (selecting) {
                                    selected = if (checked) selected - track.id else selected + track.id
                                } else {
                                    Player.play(context, tracks, index)
                                }
                            },
                            onLongClick = {
                                haptic.performHapticFeedback(HapticFeedbackType.LongPress)
                                selected = selected + track.id
                            },
                        )
                        .padding(start = if (selecting) 4.dp else 16.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    if (selecting) {
                        Checkbox(checked, onCheckedChange = null, Modifier.padding(12.dp))
                    } else {
                        Icon(Icons.Filled.PlayArrow, contentDescription = null)
                    }
                    Column(Modifier.weight(1f).padding(horizontal = 8.dp, vertical = 4.dp)) {
                        Text(track.title, maxLines = 2, overflow = TextOverflow.Ellipsis)
                        if (source != LibrarySource.Downloaded) {
                            // 녹음이 엉뚱한 쪽에 있으면 폴더를 보고 찾을 수 있게 폴더도 보인다.
                            Text(
                                if (source == LibrarySource.Recordings) "${recordingInfo(track)} · ${track.folder}" else track.folder,
                                style = MaterialTheme.typography.bodySmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                            )
                        }
                    }
                    if (!selecting) Box {
                        IconButton(onClick = { menuFor = track.id }) {
                            Icon(Icons.Filled.MoreVert, contentDescription = "더 보기")
                        }
                        DropdownMenu(menuFor == track.id, { menuFor = null }) {
                            DropdownMenuItem(
                                text = { Text("재생목록에 추가") },
                                leadingIcon = { Icon(Icons.Filled.Add, contentDescription = null) },
                                onClick = {
                                    menuFor = null
                                    adding = track
                                },
                            )
                            DropdownMenuItem(
                                text = { Text("이름 바꾸기") },
                                leadingIcon = { Icon(Icons.Filled.Edit, contentDescription = null) },
                                onClick = {
                                    menuFor = null
                                    renameTrack(track)
                                },
                            )
                            DropdownMenuItem(
                                text = { Text("편집") },
                                leadingIcon = { Icon(AppIcons.Cut, contentDescription = null) },
                                onClick = {
                                    menuFor = null
                                    viewModel.openTrim(track)
                                },
                            )
                            if (source != LibrarySource.Downloaded && track.folder.isNotEmpty()) {
                                val toRecording = source == LibrarySource.Device
                                DropdownMenuItem(
                                    text = { Text(if (toRecording) "이 폴더는 녹음" else "이 폴더는 음악") },
                                    leadingIcon = { Icon(Icons.Filled.Refresh, contentDescription = null) },
                                    onClick = {
                                        menuFor = null
                                        viewModel.setFolderKind(track, toRecording)
                                        Toast.makeText(
                                            context,
                                            "${track.folder} 폴더를 ${if (toRecording) "녹음" else "음악"}으로 옮겼습니다.",
                                            Toast.LENGTH_SHORT,
                                        ).show()
                                    },
                                )
                            }
                            DropdownMenuItem(
                                text = { Text("삭제") },
                                leadingIcon = { Icon(Icons.Filled.Delete, contentDescription = null) },
                                onClick = {
                                    menuFor = null
                                    // 다른 앱이 만든 파일은 시스템에 허락을 받아야 지울 수 있다.
                                    if (source == LibrarySource.Downloaded) viewModel.delete(track) else deleteFromDevice(track)
                                },
                            )
                        }
                    }
                }
                HorizontalDivider()
            }
        }
    }

    adding?.let { track ->
        AddToPlaylistDialog(track, playlists, viewModel, onDone = { adding = null })
    }
}

private val RecordingDateFormat = java.text.SimpleDateFormat("yyyy.MM.dd HH:mm", java.util.Locale.KOREA)

/** 녹음 목록 아래 줄: 녹음한 때와 길이(예: 2026.11.06 14:20 · 3:12). */
private fun recordingInfo(track: Track): String {
    val date = RecordingDateFormat.format(java.util.Date(track.dateAdded * 1000))
    if (track.durationMs <= 0) return date
    val total = track.durationMs / 1000
    val length = if (total >= 3600) {
        "%d:%02d:%02d".format(total / 3600, total % 3600 / 60, total % 60)
    } else {
        "%d:%02d".format(total / 60, total % 60)
    }
    return "$date · $length"
}

/**
 * 재생 중인 곡과 그 뒤로 나올 곡들. 하단 재생바의 제목을 누르면 열린다. 왼쪽 손잡이를 끌면 순서가 바뀐다.
 * 곡을 길게 누르면 메뉴가 나와 재생목록에 넣을 수 있다(재생목록이 없으면 새로 만들어 넣는다).
 */
@OptIn(ExperimentalMaterial3Api::class, ExperimentalFoundationApi::class)
@Composable
private fun NowPlayingSheet(viewModel: MainViewModel, onDismiss: () -> Unit) {
    val state by Player.state.collectAsStateWithLifecycle()
    val playlists by viewModel.playlists.collectAsStateWithLifecycle()
    val haptic = LocalHapticFeedback.current
    // 메뉴는 목록 위치로 찾는다. 같은 곡이 두 번 들어 있어도 누른 줄에만 뜨게 한다.
    var menuIndex by remember { mutableStateOf<Int?>(null) }
    var adding by remember { mutableStateOf<Track?>(null) }
    val listState = rememberLazyListState(initialFirstVisibleItemIndex = state.queueIndex)
    val colors = MaterialTheme.colorScheme

    // 재생목록 화면과 같은 방식: 끄는 동안에는 화면 순서만 바꾸고, 손을 떼면 플레이어에 넘긴다.
    var order by remember { mutableStateOf(state.queue) }
    var draggedId by remember { mutableStateOf<Long?>(null) }
    var dragOffset by remember { mutableStateOf(0f) }
    LaunchedEffect(state.queue) { if (draggedId == null) order = state.queue }
    val currentId = state.track?.id
    // 같은 곡이 두 번 들어 있으면 키가 겹쳐 목록이 깨지므로, 그때는 끌기를 끈다.
    val canReorder = order.size > 1 && order.distinctBy { it.id }.size == order.size

    fun dragBy(delta: Float) {
        val id = draggedId ?: return
        val info = listState.layoutInfo
        val current = info.visibleItemsInfo.firstOrNull { it.key == id } ?: return
        dragOffset += delta
        // 목록 끝에 닿으면 그쪽으로 굴린다. 곡이 따라 움직이므로 그만큼 되돌려 손가락 밑에 둔다.
        val top = current.offset + dragOffset
        val bottom = top + current.size
        val edge = current.size / 2f
        val scroll = when {
            delta < 0 && top < info.viewportStartOffset + edge -> delta
            delta > 0 && bottom > info.viewportEndOffset - edge -> delta
            else -> 0f
        }
        if (scroll != 0f) dragOffset += listState.dispatchRawDelta(scroll)
        // 끄는 곡의 가운데가 다른 곡 위로 넘어가면 자리를 바꾼다.
        val center = current.offset + dragOffset + current.size / 2f
        val target = info.visibleItemsInfo.firstOrNull {
            it.key != id && center >= it.offset && center < it.offset + it.size
        } ?: return
        val from = order.indexOfFirst { it.id == id }
        val to = order.indexOfFirst { it.id == target.key }
        if (from < 0 || to < 0) return
        order = order.toMutableList().apply { add(to, removeAt(from)) }
        dragOffset += current.offset - target.offset
    }

    fun endDrag() {
        if (draggedId != null && order.map { it.id } != Player.state.value.queue.map { it.id }) {
            Player.reorderQueue(order)
        }
        draggedId = null
        dragOffset = 0f
    }

    // 끄는 제스처는 곡마다 한 번 만들어져 계속 살아 있으므로, 늘 최신 함수를 부르게 한다.
    val latestDragBy by rememberUpdatedState<(Float) -> Unit> { dragBy(it) }
    val latestEndDrag by rememberUpdatedState<() -> Unit> { endDrag() }

    ModalBottomSheet(onDismissRequest = onDismiss) {
        Row(
            Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 8.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Text("지금 재생 중", Modifier.weight(1f), style = MaterialTheme.typography.titleLarge)
            // 누를 때마다 전체 반복 → 재생 후 정지 → 한 곡 반복 → 셔플 순으로 바뀐다.
            val context = LocalContext.current
            TextButton(onClick = { Player.cycleRepeatMode(context) }) {
                Text(state.repeatMode.label)
            }
            if (state.queueSize > 0) {
                Text("${state.queueIndex + 1} / ${state.queueSize}", color = colors.onSurfaceVariant)
            }
        }
        if (order.isEmpty()) {
            Text("재생 중인 곡이 없습니다.", Modifier.padding(16.dp))
        }
        LazyColumn(state = listState, contentPadding = ListPadding) {
            itemsIndexed(order, key = { index, track -> if (canReorder) track.id else index }) { index, track ->
                val current = track.id == currentId
                val dragging = track.id == draggedId
                Row(
                    (
                        if (dragging) {
                            Modifier
                                .zIndex(1f)
                                .graphicsLayer { translationY = dragOffset }
                                .shadow(6.dp)
                        } else {
                            Modifier.animateItem()
                        }
                    )
                        .fillMaxWidth()
                        .background(if (current) colors.primaryContainer else colors.surfaceContainerLow)
                        .combinedClickable(
                            onClick = { if (!current) Player.playAt(index) },
                            onLongClick = {
                                haptic.performHapticFeedback(HapticFeedbackType.LongPress)
                                menuIndex = index
                            },
                        )
                        .padding(end = 16.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    if (canReorder) {
                        Icon(
                            Icons.Filled.Menu,
                            contentDescription = "끌어서 순서 바꾸기",
                            modifier = Modifier
                                .pointerInput(track.id) {
                                    detectDragGestures(
                                        onDragStart = {
                                            draggedId = track.id
                                            dragOffset = 0f
                                        },
                                        onDragEnd = { latestEndDrag() },
                                        onDragCancel = { latestEndDrag() },
                                        onDrag = { change, amount ->
                                            change.consume()
                                            latestDragBy(amount.y)
                                        },
                                    )
                                }
                                .padding(horizontal = 16.dp, vertical = 14.dp),
                            tint = colors.onSurfaceVariant,
                        )
                    } else {
                        Box(Modifier.width(16.dp))
                    }
                    Box(Modifier.width(32.dp)) {
                        if (current) {
                            Icon(
                                if (state.isPlaying) Icons.Filled.PlayArrow else AppIcons.Pause,
                                contentDescription = null,
                                tint = colors.primary,
                            )
                        } else {
                            Text("${index + 1}", color = colors.onSurfaceVariant)
                        }
                    }
                    Box(Modifier.weight(1f)) {
                        Text(
                            track.title,
                            Modifier.padding(vertical = 14.dp),
                            color = if (current) colors.onPrimaryContainer else colors.onSurface,
                            fontWeight = if (current) FontWeight.Bold else FontWeight.Normal,
                            maxLines = 2,
                            overflow = TextOverflow.Ellipsis,
                        )
                        DropdownMenu(menuIndex == index, { menuIndex = null }) {
                            DropdownMenuItem(
                                text = { Text("재생목록에 추가") },
                                leadingIcon = { Icon(Icons.Filled.Add, contentDescription = null) },
                                onClick = {
                                    menuIndex = null
                                    adding = track
                                },
                            )
                        }
                    }
                }
            }
        }
    }

    adding?.let { track ->
        AddToPlaylistDialog(track, playlists, viewModel, onDone = { adding = null })
    }
}

@Composable
private fun PlayerBar(onOpen: () -> Unit) {
    val state by Player.state.collectAsStateWithLifecycle()
    val track = state.track ?: return
    var dragPosition by remember { mutableStateOf<Float?>(null) }

    LaunchedEffect(state.isPlaying) {
        while (state.isPlaying) {
            Player.refresh()
            delay(500)
        }
    }

    Surface(tonalElevation = 3.dp) {
        Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 8.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                // 제목을 누르면 지금 재생 중 목록이 열린다.
                Row(
                    Modifier.weight(1f).clickable(onClick = onOpen).padding(vertical = 8.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Icon(Icons.Filled.KeyboardArrowUp, contentDescription = "지금 재생 중 목록")
                    Text(track.title, maxLines = 1, overflow = TextOverflow.Ellipsis)
                }
                if (state.queueSize > 1) {
                    IconButton(onClick = Player::previous) {
                        Icon(AppIcons.SkipPrevious, contentDescription = "이전")
                    }
                }
                SeekButton(forward = false)
                FilledIconButton(onClick = Player::togglePause) {
                    if (state.isPlaying) {
                        Icon(AppIcons.Pause, contentDescription = "일시정지")
                    } else {
                        Icon(Icons.Filled.PlayArrow, contentDescription = "재생")
                    }
                }
                SeekButton(forward = true)
                if (state.queueSize > 1) {
                    IconButton(onClick = Player::next) {
                        Icon(AppIcons.SkipNext, contentDescription = "다음")
                    }
                }
            }
            Slider(
                value = dragPosition ?: state.positionMs.toFloat(),
                onValueChange = { dragPosition = it },
                onValueChangeFinished = {
                    dragPosition?.let { Player.seekTo(it.toInt()) }
                    dragPosition = null
                },
                valueRange = 0f..state.durationMs.coerceAtLeast(1).toFloat(),
            )
        }
    }
}

/** 둥근 화살표 안에 10을 적은 10초 앞/뒤 버튼. 뒤로 갈 때는 화살표를 좌우로 뒤집는다. */
@Composable
private fun SeekButton(forward: Boolean) {
    IconButton(onClick = { Player.seekBy(if (forward) 10_000 else -10_000) }) {
        Box(contentAlignment = Alignment.Center) {
            Icon(
                Icons.Filled.Refresh,
                contentDescription = if (forward) "10초 앞으로" else "10초 뒤로",
                modifier = Modifier.size(28.dp).graphicsLayer { scaleX = if (forward) 1f else -1f },
            )
            Text("10", fontSize = 8.sp, fontWeight = FontWeight.Bold)
        }
    }
}

@Composable
private fun AppTitle() {
    Row(verticalAlignment = Alignment.Bottom) {
        Text("YoutubeMp3")
        Text(
            "v${BuildConfig.VERSION_NAME}",
            Modifier.padding(start = 8.dp, bottom = 2.dp),
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            style = MaterialTheme.typography.labelMedium,
        )
    }
}

/** 타일을 이만큼 누르고 있으면 들어 올려 옮길 수 있다. */
private const val HOME_HOLD_MILLIS = 3000L

/**
 * 앱을 고르는 첫 화면이다. 음악과 게임들을 바둑판처럼 늘어놓는다.
 * 안드로이드 홈 화면처럼 타일을 누르고 있으면 들어 올려 다른 자리로 끌어 옮길 수 있다.
 */
@Composable
private fun HomeScreen(
    modifier: Modifier,
    update: String?,
    updateProgress: Float?,
    onInstall: () -> Unit,
    onOpen: (MiniGame) -> Unit,
    entries: List<AppEntry>,
    onReorder: (List<AppEntry>) -> Unit,
    onExit: () -> Unit,
) {
    var order by remember { mutableStateOf(entries) }
    var pressed by remember { mutableStateOf<MiniGame?>(null) }
    var dragged by remember { mutableStateOf<MiniGame?>(null) }
    var dragOffset by remember { mutableStateOf(Offset.Zero) }
    val latestEntries by rememberUpdatedState(entries)
    val gridState = rememberLazyGridState()
    val haptic = LocalHapticFeedback.current
    LaunchedEffect(entries) { if (dragged == null) order = entries }

    // 끄는 타일의 가운데가 다른 타일 위에 오면 그 자리로 옮긴다.
    // 옮긴 만큼 타일의 원래 자리가 바뀌므로 끄는 거리에서 그만큼 빼서 손가락 아래에 그대로 둔다.
    fun dragBy(delta: Offset) {
        val key = dragged ?: return
        dragOffset += delta
        val items = gridState.layoutInfo.visibleItemsInfo
        val current = items.find { it.key == key.name } ?: return
        val center = Offset(
            current.offset.x + dragOffset.x + current.size.width / 2f,
            current.offset.y + dragOffset.y + current.size.height / 2f,
        )
        val target = items.find {
            it.key != key.name && it.key != "exit" &&
                center.x >= it.offset.x && center.x <= it.offset.x + it.size.width &&
                center.y >= it.offset.y && center.y <= it.offset.y + it.size.height
        } ?: return
        order = order.toMutableList().apply { add(target.index, removeAt(current.index)) }
        dragOffset += Offset(
            (current.offset.x - target.offset.x).toFloat(),
            (current.offset.y - target.offset.y).toFloat(),
        )
    }

    fun endDrag() {
        if (order != latestEntries) onReorder(order)
        dragged = null
        dragOffset = Offset.Zero
    }

    val latestDragBy by rememberUpdatedState<(Offset) -> Unit> { dragBy(it) }
    val latestEndDrag by rememberUpdatedState<() -> Unit> { endDrag() }
    val latestOnOpen by rememberUpdatedState(onOpen)

    Column(modifier.fillMaxSize()) {
        update?.let { version ->
            if (updateProgress == null) {
                TextButton(onClick = onInstall, modifier = Modifier.fillMaxWidth()) {
                    Text("새 버전 $version 설치")
                }
            } else {
                LinearProgressIndicator(progress = { updateProgress }, modifier = Modifier.fillMaxWidth())
            }
        }
        LazyVerticalGrid(
            columns = GridCells.Adaptive(104.dp),
            state = gridState,
            contentPadding = PaddingValues(16.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            items(order, key = { it.target.name }) { entry ->
                val isDragged = entry.target == dragged
                // 누르고 있는 동안 천천히 눌려 들어가다가, 들어 올리면 커진다.
                val scale by animateFloatAsState(
                    targetValue = when {
                        isDragged -> 1.1f
                        entry.target == pressed -> 0.92f
                        else -> 1f
                    },
                    animationSpec = if (entry.target == pressed && !isDragged) {
                        tween(HOME_HOLD_MILLIS.toInt())
                    } else {
                        spring()
                    },
                    label = "tileScale",
                )
                val itemModifier = if (isDragged) {
                    Modifier.zIndex(1f).graphicsLayer {
                        translationX = dragOffset.x
                        translationY = dragOffset.y
                    }
                } else {
                    Modifier.animateItem()
                }
                ElevatedCard(
                    modifier = itemModifier
                        .graphicsLayer {
                            scaleX = scale
                            scaleY = scale
                        }
                        .pointerInput(entry.target) {
                            awaitEachGesture {
                                val down = awaitFirstDown(requireUnconsumed = false)
                                pressed = entry.target
                                // true는 손을 뗌(누름), false는 움직이거나 목록이 스크롤됨, null은 오래 누름이다.
                                val released = withTimeoutOrNull(HOME_HOLD_MILLIS) {
                                    var result = false
                                    while (true) {
                                        val change = awaitPointerEvent().changes.firstOrNull { it.id == down.id }
                                        if (change == null || !change.pressed) {
                                            result = change != null && !change.isConsumed
                                            break
                                        }
                                        if (change.isConsumed ||
                                            (change.position - down.position).getDistance() > viewConfiguration.touchSlop
                                        ) {
                                            break
                                        }
                                    }
                                    result
                                }
                                pressed = null
                                when (released) {
                                    true -> latestOnOpen(entry.target)
                                    false -> Unit
                                    null -> {
                                        haptic.performHapticFeedback(HapticFeedbackType.LongPress)
                                        dragged = entry.target
                                        dragOffset = Offset.Zero
                                        drag(down.id) { change ->
                                            latestDragBy(change.positionChange())
                                            change.consume()
                                        }
                                        latestEndDrag()
                                    }
                                }
                            }
                        },
                    elevation = if (isDragged) CardDefaults.elevatedCardElevation(defaultElevation = 8.dp) else CardDefaults.elevatedCardElevation(),
                ) {
                    Column(
                        Modifier.fillMaxWidth().padding(vertical = 18.dp),
                        horizontalAlignment = Alignment.CenterHorizontally,
                        verticalArrangement = Arrangement.spacedBy(8.dp),
                    ) {
                        Icon(
                            entry.icon,
                            contentDescription = null,
                            Modifier.size(40.dp),
                            tint = MaterialTheme.colorScheme.primary,
                        )
                        Text(entry.label, style = MaterialTheme.typography.titleMedium)
                    }
                }
            }
            // 앱 종료는 옮길 수 없게 늘 맨 끝에 둔다.
            item(key = "exit") {
                ElevatedCard(onClick = onExit) {
                    Column(
                        Modifier.fillMaxWidth().padding(vertical = 18.dp),
                        horizontalAlignment = Alignment.CenterHorizontally,
                        verticalArrangement = Arrangement.spacedBy(8.dp),
                    ) {
                        Icon(
                            Icons.AutoMirrored.Filled.ExitToApp,
                            contentDescription = null,
                            Modifier.size(40.dp),
                            tint = MaterialTheme.colorScheme.error,
                        )
                        Text("종료", style = MaterialTheme.typography.titleMedium)
                    }
                }
            }
        }
    }
}
