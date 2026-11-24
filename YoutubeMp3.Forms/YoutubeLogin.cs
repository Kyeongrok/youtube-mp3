using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace YoutubeMp3.Forms;

/// <summary>
/// 앱 안의 내장 브라우저(WebView2)로 YouTube에 한 번 로그인해 두고, 필요할 때마다 그 로그인 상태에서
/// 쿠키를 꺼내 yt-dlp용 cookies.txt로 만든다.
/// 브라우저에서 내보낸 cookies.txt는 브라우저가 계속 쓰는 동안 YouTube가 쿠키를 갈아 끼워 금방 무효가 되므로,
/// 앱 전용 브라우저 프로필을 두고 쓰기 직전에 YouTube를 한 번 열어 쿠키를 새로 고친 뒤 꺼낸다.
/// </summary>
public static class YoutubeLogin
{
    private static readonly string BaseDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YoutubeMp3");

    /// <summary>로그인 정보를 담는 앱 전용 브라우저 프로필 폴더.</summary>
    private static readonly string UserDataFolder = Path.Combine(BaseDirectory, "webview");

    /// <summary>yt-dlp에 넘길 쿠키 파일. 쓸 때마다 다시 만든다.</summary>
    public static readonly string CookieFilePath = Path.Combine(BaseDirectory, "youtube-login-cookies.txt");

    private const string YoutubeUrl = "https://www.youtube.com/";

    private const string LoginUrl =
        "https://accounts.google.com/ServiceLogin?service=youtube&continue=https%3A%2F%2Fwww.youtube.com%2F";

    // 같은 프로필 폴더는 한 환경을 같이 써야 하므로 한 번만 만든다.
    private static Task<CoreWebView2Environment>? _environment;

    private static Task<CoreWebView2Environment> GetEnvironmentAsync() =>
        _environment ??= CoreWebView2Environment.CreateAsync(null, UserDataFolder);

    // YouTube가 로그인한 사용자에게만 심는 쿠키.
    private static bool IsLoggedIn(IEnumerable<CoreWebView2Cookie> cookies) =>
        cookies.Any(c => c.Name is "LOGIN_INFO" or "SAPISID" or "__Secure-3PAPISID");

    /// <summary>
    /// 로그인 창을 띄운다. 로그인을 마쳐 YouTube로 돌아오면 저절로 닫히고 true를 돌려준다.
    /// 이미 로그인돼 있어도 창은 열리므로, 다른 계정으로 바꾸고 싶을 때도 쓸 수 있다.
    /// </summary>
    public static async Task<bool> ShowLoginWindowAsync(Window? owner)
    {
        var webView = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x1E, 0x1E, 0x1E) };
        var window = new Window
        {
            Title = "YouTube 로그인 - 로그인하면 창이 자동으로 닫힙니다",
            Width = 520,
            Height = 720,
            Owner = owner,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E)),
            Content = webView,
        };

        var loggedIn = false;
        window.Loaded += async (_, _) =>
        {
            try
            {
                await webView.EnsureCoreWebView2Async(await GetEnvironmentAsync());

                webView.CoreWebView2.NavigationCompleted += async (_, _) =>
                {
                    // 로그인 과정(accounts.google.com)을 지나 YouTube로 돌아왔을 때만 확인한다.
                    if (!webView.CoreWebView2.Source.StartsWith(YoutubeUrl, StringComparison.OrdinalIgnoreCase))
                        return;

                    var cookies = await webView.CoreWebView2.CookieManager.GetCookiesAsync(YoutubeUrl);
                    if (IsLoggedIn(cookies))
                    {
                        loggedIn = true;
                        window.Close();
                    }
                };

                webView.CoreWebView2.Navigate(LoginUrl);
            }
            catch (Exception ex)
            {
                MessageBox.Show(window,
                    $"내장 브라우저(WebView2)를 열 수 없습니다.\n{ex.Message}\n\nMicrosoft Edge WebView2 런타임이 설치돼 있는지 확인하세요.",
                    "YouTube 로그인", MessageBoxButton.OK, MessageBoxImage.Warning);
                window.Close();
            }
        };

        window.ShowDialog();
        webView.Dispose();
        return loggedIn;
    }

    /// <summary>
    /// 앱에 로그인돼 있으면 YouTube를 한 번 열어 쿠키를 새로 고친 뒤 cookies.txt로 저장하고 그 경로를 돌려준다.
    /// 로그인돼 있지 않거나 실패하면 null. 화면에 보이지 않는 브라우저를 잠깐 띄우므로 UI 스레드에서 불러야 한다.
    /// </summary>
    public static async Task<string?> ExportCookiesAsync(Window owner)
    {
        if (!Directory.Exists(UserDataFolder))
            return null; // 한 번도 로그인한 적이 없다.

        CoreWebView2Controller? controller = null;
        try
        {
            var environment = await GetEnvironmentAsync();
            var hwnd = new WindowInteropHelper(owner).EnsureHandle();
            controller = await environment.CreateCoreWebView2ControllerAsync(hwnd);
            controller.IsVisible = false;

            var core = controller.CoreWebView2;
            if (!IsLoggedIn(await core.CookieManager.GetCookiesAsync(YoutubeUrl)))
                return null;

            // YouTube 페이지를 한 번 열면 만료가 가까운 로그인 쿠키를 YouTube가 새것으로 바꿔 준다.
            // 오래 걸리면 지금 있는 쿠키로 그냥 진행한다.
            var navigated = new TaskCompletionSource();
            core.NavigationCompleted += (_, _) => navigated.TrySetResult();
            core.Navigate(YoutubeUrl);
            await Task.WhenAny(navigated.Task, Task.Delay(TimeSpan.FromSeconds(15)));

            var cookies = await core.CookieManager.GetCookiesAsync(YoutubeUrl);
            if (!IsLoggedIn(cookies))
                return null;

            Directory.CreateDirectory(BaseDirectory);
            await File.WriteAllTextAsync(CookieFilePath, ToNetscapeFormat(cookies));
            return CookieFilePath;
        }
        catch
        {
            return null;
        }
        finally
        {
            controller?.Close();
        }
    }

    /// <summary>앱에 저장된 로그인 정보를 지운다. 브라우저 프로필은 다음 로그인 때 다시 만들어진다.</summary>
    public static async Task LogoutAsync(Window owner)
    {
        CoreWebView2Controller? controller = null;
        try
        {
            if (Directory.Exists(UserDataFolder))
            {
                var hwnd = new WindowInteropHelper(owner).EnsureHandle();
                controller = await (await GetEnvironmentAsync()).CreateCoreWebView2ControllerAsync(hwnd);
                controller.CoreWebView2.CookieManager.DeleteAllCookies();
            }
        }
        catch
        {
            // 지우지 못해도 아래에서 내보낸 파일은 정리한다.
        }
        finally
        {
            controller?.Close();
        }

        try { File.Delete(CookieFilePath); } catch { }
    }

    // yt-dlp가 읽는 Netscape cookies.txt 형식. HttpOnly 쿠키는 도메인 앞에 #HttpOnly_를 붙인다.
    private static string ToNetscapeFormat(IEnumerable<CoreWebView2Cookie> cookies)
    {
        var sb = new StringBuilder("# Netscape HTTP Cookie File\n");
        foreach (var c in cookies)
        {
            var domain = c.IsHttpOnly ? "#HttpOnly_" + c.Domain : c.Domain;
            var includeSubdomains = c.Domain.StartsWith('.') ? "TRUE" : "FALSE";
            var expires = c.IsSession ? 0 : new DateTimeOffset(c.Expires).ToUnixTimeSeconds();
            sb.Append(domain).Append('\t')
              .Append(includeSubdomains).Append('\t')
              .Append(c.Path).Append('\t')
              .Append(c.IsSecure ? "TRUE" : "FALSE").Append('\t')
              .Append(expires).Append('\t')
              .Append(c.Name).Append('\t')
              .Append(c.Value).Append('\n');
        }

        return sb.ToString();
    }
}
