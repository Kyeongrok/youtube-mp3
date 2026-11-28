using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace YoutubeMp3.Forms.UI.Views;

public partial class AccountButton : UserControl
{
    public AccountButton()
    {
        InitializeComponent();
    }

    // 'YouTube 로그인됨'을 왼쪽 클릭하면 로그아웃 메뉴를 그 아래에 연다.
    private void OnAccountClick(object sender, RoutedEventArgs e)
    {
        if (AccountMenuButton.ContextMenu is not { } menu)
            return;

        // ContextMenu는 시각 트리 밖이라 DataContext가 상속되지 않는다. 창의 것을 직접 넘긴다.
        menu.DataContext = DataContext;
        menu.PlacementTarget = AccountMenuButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
