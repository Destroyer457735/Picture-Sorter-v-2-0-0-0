using System.Configuration;
using System.Data;
using System.Windows;

namespace Picture_Sorter_v_2_0_0_0
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var mainWindow = new MainWindow();
            mainWindow.Loaded += (s, args) =>
            {
                var main = App.Current.MainWindow as MainWindow;
                //ProgressBar pb = new ProgressBar();
                //pb.Show();
            };
            mainWindow.Show();
        }
    }
}
