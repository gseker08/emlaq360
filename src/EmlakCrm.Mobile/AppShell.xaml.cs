namespace EmlakCrm.Mobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute(Routes.CustomerDetail, typeof(Views.CustomerDetailPage));
        Routing.RegisterRoute(Routes.PropertyDetail, typeof(Views.PropertyDetailPage));
    }
}
