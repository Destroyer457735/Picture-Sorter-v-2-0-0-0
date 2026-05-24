using System;
using System.Configuration;
using System.Data;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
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
        public static string varianceCacheFileLocation = userDataFolder + @"\stvcache.stvc";
        public static ShaToVarianceCacheEntry[] stvCache = new ShaToVarianceCacheEntry[0];

        public static LiveLogger liveLogger = new LiveLogger();
        public static readonly byte[] presetBinaryHeaderBytes = new byte[8] { (byte)'p',(byte)'s',(byte)'p', 0x00, 0x00, 0x00, 0x00, 0x00 };
        public static readonly byte[] stvCacheHeaderBytes = new byte[8] { (byte)'s', (byte)'t', (byte)'v', (byte)'c', 0x00, 0x00, 0x00, 0x00 };
        public static readonly Binary.BinHeader presetBinaryHeader = new Binary.BinHeader(presetBinaryHeaderBytes);
        public static readonly Binary.BinHeader stvCacheHeader = new Binary.BinHeader(stvCacheHeaderBytes);
        public static readonly Binary.BinVersion stvCacheVersion = new Binary.BinVersion(1, 0, 0, 0);
        public static readonly Binary.BinVersion presetReaderVersion_1_0_0_0 = new Binary.BinVersion(1,0,0,0);
        public static readonly Binary.BinVersion presetReaderVersion = new Binary.BinVersion(1,1,0,0);
        public static readonly byte[] presetsSection = new byte[8] {(byte)'.',(byte)'d',(byte)'a',(byte)'t',(byte)'a',0x00,0x00,0x00};
        public static readonly byte[] cacheDataSection = new byte[8] { (byte)'.', (byte)'c', (byte)'a', (byte)'c', (byte)'h', (byte)'e', 0x00, 0x00 };
        public static readonly Binary.Endian presetReaderEndianness = Binary.littleEndian;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public unsafe struct ShaToVarianceCacheEntry
        {
            public Byte32 hash;
            public double variance;
        }

        [InlineArray(32)]
        public struct Byte32
        {
            public byte data;
        }

        public static void SaveCache()
        {
            Binary.BinDataSet dataSet = new Binary.BinDataSet();
            dataSet.header = stvCacheHeader;
            byte[] data = MemoryMarshal.AsBytes(stvCache.AsSpan()).ToArray();
            dataSet.versionCustom = stvCacheVersion;
            dataSet.AddSection(cacheDataSection, data, false);
            dataSet.RefreshRVAs();
            dataSet.RefreshSizes();
            dataSet.WriteToDisk(varianceCacheFileLocation, presetReaderEndianness);
        }

        public static void LoadCacheFromDisk()
        {
            try
            {
                Binary.BinDataSet dataSet = new Binary.BinDataSet();
                byte[] file = File.ReadAllBytes(varianceCacheFileLocation);
                dataSet.ReadFromByteArray(file, stvCacheVersion, stvCacheHeader, presetReaderEndianness);
                byte[] data = dataSet.GetDataInSection(cacheDataSection);
                Span<ShaToVarianceCacheEntry> cacheEntries = MemoryMarshal.Cast<byte, ShaToVarianceCacheEntry>(data);
                stvCache = cacheEntries.ToArray();
            } catch (System.IO.FileNotFoundException)
            {
                File.Create(varianceCacheFileLocation).Dispose();
            }
        }

        public static void ClearCache()
        {
            File.Delete(varianceCacheFileLocation);
        }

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
                try
                {
                    LoadCacheFromDisk();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error loading SVC cache.\n\n{ex}");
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
            Binary.BinVersion version = Binary.ExtractCustomVersionFromBytes(dataRaw, App.presetReaderEndianness);
            if (!VersionEquals(version, presetReaderVersion))
            {
                MessageBoxResult mbr = MessageBox.Show("Warning: Presets are from later version.\nWould you like to load them?", "Warning", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (mbr == MessageBoxResult.Yes)
                {
                    if(VersionEquals(version, presetReaderVersion_1_0_0_0))
                    {
                        LoadPresetDataFromFile_READERVERSION_1_0_0_0(dataRaw);
                    }
                }
            }
            else
            {
                LoadPresetDataFromFile_READERVERSION_1_1_0_0(dataRaw);
            }
        }
        public bool VersionEquals(Binary.BinVersion a, Binary.BinVersion b)
        {
            return (a.versionMaj == b.versionMaj && a.versionMajAdd == b.versionMajAdd && a.versionMinAdd == b.versionMinAdd && a.versionPatch == b.versionPatch);
        }
        public unsafe void LoadPresetDataFromFile_READERVERSION_1_0_0_0(byte[] dataRaw)
        {
            Binary.BinDataSet dataSet = new Binary.BinDataSet();
            dataSet.ReadFromByteArray(dataRaw, presetReaderVersion_1_0_0_0, presetBinaryHeader, presetReaderEndianness);
            byte[] dataFinalized = dataSet.GetDataInSection(presetsSection);

            Span<MainWindow.SettingsPreset_1_0_0_0> presetStructData = MemoryMarshal.Cast<byte, MainWindow.SettingsPreset_1_0_0_0>(dataFinalized);
            MainWindow window = Window.GetWindow(App.Current.MainWindow) as MainWindow ?? throw new NullReferenceException();
            foreach (MainWindow.SettingsPreset_1_0_0_0 presetdata in presetStructData)
            {
                SettingPresetItem preset = new SettingPresetItem();
                MainWindow.SettingsPreset newPresetData = new MainWindow.SettingsPreset();
                newPresetData.ReadFromLegacyVersion(presetdata);
                preset.presetData = newPresetData;
                preset.RefreshName();
                preset.Margin = new Thickness(5, 0, 0, 0);

                window.StackPanel_Presets.Children.Add(preset);
            }
        }
        public unsafe void LoadPresetDataFromFile_READERVERSION_1_1_0_0(byte[] dataRaw)
        {
            Binary.BinDataSet dataSet = new Binary.BinDataSet();
            dataSet.ReadFromByteArray(dataRaw, presetReaderVersion, presetBinaryHeader, presetReaderEndianness);
            byte[] dataFinalized = dataSet.GetDataInSection(presetsSection);

            int incrementer = 0;
            int presetStructCount = Binary.ReadIntFromByteArray(dataFinalized, App.presetReaderEndianness, ref incrementer, incrementer);
            MainWindow.SettingsPreset loadedPreset;
            MainWindow window = Window.GetWindow(App.Current.MainWindow) as MainWindow ?? throw new NullReferenceException();
            for (int i = 0; i < presetStructCount; i++)
            {
                SettingPresetItem preset = new SettingPresetItem();
                loadedPreset = new MainWindow.SettingsPreset();

                loadedPreset.Name = Binary.SmartConvertBytesToByteArray(dataFinalized, App.presetReaderEndianness, ref incrementer, incrementer);
                loadedPreset.UnsortedFilesPath = Binary.SmartConvertBytesToByteArray(dataFinalized, App.presetReaderEndianness, ref incrementer, incrementer);
                loadedPreset.DestinationPath = Binary.SmartConvertBytesToByteArray(dataFinalized, App.presetReaderEndianness, ref incrementer, incrementer);
                loadedPreset.sortType = (MainWindow.MetadataSortType)dataFinalized[incrementer]; incrementer++;
                bool[] bools = Binary.ConvertByteArrayToBoolArray([dataFinalized[incrementer]]); incrementer++;
                loadedPreset.DontCreateEmpties = bools[0];
                loadedPreset.RenameFileIfDuplicate = bools[1];
                loadedPreset.CreateLogFile = bools[2];
                loadedPreset.CreateLogViewer = bools[3];
                loadedPreset.UseImageMetadata = bools[4];
                loadedPreset.SortBlurryImages = bools[5];
                loadedPreset.VarianceThreshold = Binary.ReadDoubleFromByteArray(dataFinalized, App.presetReaderEndianness, ref incrementer, incrementer);
                loadedPreset.VarianceMin = Binary.ReadDoubleFromByteArray(dataFinalized, App.presetReaderEndianness, ref incrementer, incrementer);
                loadedPreset.VarianceMax = Binary.ReadDoubleFromByteArray(dataFinalized, App.presetReaderEndianness, ref incrementer, incrementer);

                loadedPreset.MaxThreads = Binary.ReadIntFromByteArray(dataFinalized, App.presetReaderEndianness, ref incrementer, incrementer);

                preset.presetData = loadedPreset;
                preset.RefreshName();
                preset.Margin = new Thickness(5, 0, 0, 0);

                window.StackPanel_Presets.Children.Add(preset);
            }

            //Span<MainWindow.SettingsPreset> presetStructData = MemoryMarshal.Cast<byte, MainWindow.SettingsPreset>(dataFinalized);
            //MainWindow window = Window.GetWindow(App.Current.MainWindow) as MainWindow ?? throw new NullReferenceException();
            //foreach (MainWindow.SettingsPreset presetdata in presetStructData)
            //{
            //    SettingPresetItem preset = new SettingPresetItem();
            //    preset.presetData = presetdata;
            //    preset.RefreshName();
            //    preset.Margin = new Thickness(5, 0, 0, 0);

            //    window.StackPanel_Presets.Children.Add(preset);
            //}
        }
    }
}
