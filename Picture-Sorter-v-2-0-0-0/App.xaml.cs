using System.Configuration;
using System.Data;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using BinaryCreator;
using ImageMagick;
using Picture_Sorter_v_2_0_0_0.Controls;

namespace Picture_Sorter_v_2_0_0_0
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        #if RELEASE
        public static string userDataFolder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + @"\PictureSorter";
        #else
        public static string userDataFolder = System.AppDomain.CurrentDomain.BaseDirectory + @"\PictureSorterData";
        #endif
        public static string presetFileLocation = userDataFolder + @"\presets.psdb";

        public static LiveLogger liveLogger = new LiveLogger();
        public static readonly byte[] presetBinaryHeaderBytes = new byte[8] { (byte)'p',(byte)'s',(byte)'p', 0x00, 0x00, 0x00, 0x00, 0x00 };
        public static readonly Binary.BinHeader presetBinaryHeader = new Binary.BinHeader(presetBinaryHeaderBytes);
        public static readonly Binary.BinVersion presetReaderVersion = new Binary.BinVersion(1,0,0,0);
        public static readonly byte[] presetsSection = new byte[8] {(byte)'.',(byte)'d',(byte)'a',(byte)'t',(byte)'a',0x00,0x00,0x00};
        public static readonly Binary.Endian presetReaderEndianness = Binary.littleEndian;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var mainWindow = new MainWindow();
            mainWindow.Loaded += (s, args) =>
            {
                var main = App.Current.MainWindow as MainWindow;
                //ProgressBar pb = new ProgressBar();
                //pb.Show();

                //LiveLogger ll = new LiveLogger();
                //ll.ClearConsole();
                //ll.Show();
                //ll.WriteLine("[Information] Test success");
                //ll.WriteLine("[Warning] Test success", System.Windows.Media.Brushes.Yellow);
                //ll.WriteLine("[Error] Test success", System.Windows.Media.Brushes.Red);
                //ll.WriteLine("[Other] Test success", System.Windows.Media.Brushes.Fuchsia);
                //ll.WriteLine("[Link] Test success", System.Windows.Media.Brushes.DeepSkyBlue);
                //ll.WriteLine("Testing error...");
                //for(int i = 0; i < 10; i++)
                //{
                //    try
                //    {
                //        throw new UnauthorizedAccessException("A UnauthorizedAccessException Has Occured!");
                //    }
                //    catch (Exception ex)
                //    {
                //        ll.WriteLine(ex.ToString(), System.Windows.Media.Brushes.Red);
                //    }

                //}

                if (!Path.Exists(userDataFolder))
                {
                    Directory.CreateDirectory(userDataFolder);
                    return;
                }
                else if (!File.Exists(userDataFolder + @"\presets.psdb"))
                {
                    File.Create(userDataFolder + @"\presets.psdb");
                    return;
                }
                try
                {
                    LoadPresetDataFromFile(presetFileLocation);
                } catch (Exception ex)
                {
                    MessageBox.Show($"Error loading presets.\n\n{ex}");
                }
            };
            mainWindow.Show();
#if RELEASE
            mainWindow.Debug_TabItem.Visibility = Visibility.Collapsed;
#else
            mainWindow.Debug_TabItem.Visibility = Visibility.Visible;
#endif
        }
        public unsafe void LoadPresetDataFromFile(string path)
        {
            byte[] dataRaw = File.ReadAllBytes(path);
            Binary.BinDataSet dataSet = new Binary.BinDataSet();
            dataSet.ReadFromByteArray(dataRaw, presetReaderVersion, presetBinaryHeader, presetReaderEndianness);
            byte[] dataFinalized = dataSet.GetDataInSection(presetsSection);

            Span<MainWindow.SettingsPreset> presetStructData = MemoryMarshal.Cast<byte, MainWindow.SettingsPreset>(dataFinalized);
            MainWindow window = Window.GetWindow(App.Current.MainWindow) as MainWindow ?? throw new NullReferenceException();
            foreach (MainWindow.SettingsPreset presetdata in presetStructData)
            {
                SettingPresetItem preset = new SettingPresetItem();
                preset.presetData = presetdata;
                preset.RefreshName();
                preset.Margin = new Thickness(5, 0, 0, 0);

                window.StackPanel_Presets.Children.Add(preset);
            }
        }
    }
}
