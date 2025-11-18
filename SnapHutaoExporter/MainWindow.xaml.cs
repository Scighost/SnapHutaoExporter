using Dapper;
using System.Diagnostics;
using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SnapHutaoExporter;

/// <summary>
/// MainWindow.xaml 的交互逻辑
/// </summary>
public partial class MainWindow : FluentWindow
{


    public static MainWindow Current { get; set; }


    public MainWindow()
    {
        Current = this;
        InitializeComponent();
        ApplicationThemeManager.Apply(this);
        SqlMapper.AddTypeHandler(new DateTimeOffsetHandler());
    }


    private void Button_Export_Click(object sender, RoutedEventArgs e)
    {
        Grid_MainContent.Visibility = Visibility.Collapsed;
        Frame_Navigation.Visibility = Visibility.Visible;
        Frame_Navigation.Navigate(new ExportPage());
    }


    private void Button_Migrate_Click(object sender, RoutedEventArgs e)
    {
        Grid_MainContent.Visibility = Visibility.Collapsed;
        Frame_Navigation.Visibility = Visibility.Visible;
        Frame_Navigation.Navigate(new MigratePage());
    }


    private void Hyperlink_Issue_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://github.com/Scighost/SnapHutaoExporter/issues",
                UseShellExecute = true,
            });
        }
        catch { }
    }


    private void Hyperlink_Starward_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://github.com/Scighost/Starward",
                UseShellExecute = true,
            });
        }
        catch { }
    }



    public void GoBack()
    {
        Grid_MainContent.Visibility = Visibility.Visible;
        Frame_Navigation.Visibility = Visibility.Collapsed;
    }


}
