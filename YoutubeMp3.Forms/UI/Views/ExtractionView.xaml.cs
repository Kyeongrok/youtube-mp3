using System.Windows.Controls;
using YoutubeMp3.Forms.ViewModels;

namespace YoutubeMp3.Forms.UI.Views;

// 클립보드 감지("붙여넣고 추출" 버튼 표시)는 플레이어 화면에서도 쓰므로 MainWindow가 창 단위로 맡는다.
public partial class ExtractionView : UserControl
{
    // 맨 아래에서 이만큼 남았을 때 미리 다음 결과를 불러온다(카드 한 줄 정도).
    private const double LoadMoreThreshold = 250;

    public ExtractionView()
    {
        InitializeComponent();
    }

    // 검색 결과를 아래로 스크롤해 끝에 가까워지면 "더 보기"를 자동으로 실행한다.
    private void OnResultsScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        // 사용자가 아래로 내렸을 때만 본다. 새 검색으로 목록이 비거나 채워질 때는 무시한다.
        if (e.VerticalChange <= 0 || e.ExtentHeight <= e.ViewportHeight)
            return;
        if (e.VerticalOffset + e.ViewportHeight < e.ExtentHeight - LoadMoreThreshold)
            return;

        if (DataContext is MainWindowViewModel viewModel && viewModel.LoadMoreResultsCommand.CanExecute(null))
            viewModel.LoadMoreResultsCommand.Execute(null);
    }
}
