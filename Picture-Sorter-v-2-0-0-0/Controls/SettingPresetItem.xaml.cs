using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Picture_Sorter_v_2_0_0_0.MainWindow;

namespace Picture_Sorter_v_2_0_0_0.Controls
{
    /// <summary>
    /// Interaction logic for SettingPresetItem.xaml
    /// </summary>
    public partial class SettingPresetItem : System.Windows.Controls.UserControl
    {
        public MainWindow.SettingsPreset presetData = new MainWindow.SettingsPreset();

        public SettingPresetItem()
        {
            InitializeComponent();
        }
        private void Destroy(object sender, RoutedEventArgs e)
        {
            ((System.Windows.Controls.Panel)this.Parent).Children.Remove(this);
        }
        private unsafe void NameChanged(object sender, TextChangedEventArgs e)
        {
            byte[] NameData = Encoding.UTF8.GetBytes(NameTextBox.Text);
            for (int i = 0; i < 512; i++)
            {
                presetData.Name[i] = (NameData.Length - 1 < i ? (byte)0x00 : NameData[i]);
            }
        }

        private unsafe void LoadThisPreset(object sender, RoutedEventArgs e)
        {
            try
            {
                MainWindow mainWindow = (MainWindow)System.Windows.Application.Current.MainWindow;

                //byte[] UnsortedData = new byte[1024];
                //fixed (byte* p = presetData.UnsortedFilesPath)
                //{
                //    for (int i = 0; i < 1024; i++)
                //    {
                //        UnsortedData[i] = p[i];
                //    }
                //}

                //byte[] SortedData = new byte[1024];
                //fixed (byte* p = presetData.DestinationPath)
                //{
                //    for (int i = 0; i < 1024; i++)
                //    {
                //        SortedData[i] = p[i];
                //    }
                //}

                mainWindow.CopyPathTextBox.Text = Encoding.UTF8.GetString(((Span<byte>)presetData.UnsortedFilesPath).ToArray()).TrimEnd('\0');
                mainWindow.DestinationPathTextBox.Text = Encoding.UTF8.GetString(((Span<byte>)presetData.DestinationPath).ToArray()).TrimEnd('\0');

                mainWindow.dontCreateEmptiesBool.IsChecked = presetData.DontCreateEmpties == 1 ? true : false;
                mainWindow.renameIfDuplicateFound.IsChecked = presetData.RenameFileIfDuplicate == 1 ? true : false;
                mainWindow.metadataTypeDropdown.Text = presetData.sortType.ToString();

                mainWindow.createLogFileBool.IsChecked = presetData.CreateLogFile == 1 ? true : false;
                mainWindow.liveLoggingBool.IsChecked = presetData.CreateLogViewer == 1 ? true : false;

                mainWindow.recieveImageMetadata.IsChecked = presetData.UseImageMetadata == 1 ? true : false;
                mainWindow.sortByVarianceOfLaplacia.IsChecked = presetData.SortBlurryImages == 1 ? true : false;
                mainWindow.varianceThresoldSlider.Value = presetData.VarianceThreshold;
                mainWindow.varianceThresholdMin.Text = presetData.VarianceMin.ToString();
                mainWindow.varianceThresholdMax.Text = presetData.VarianceMax.ToString();
                System.Windows.Forms.MessageBox.Show($"Loaded preset successfuly!", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show($"Failed loading preset.\n\n{ex}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public unsafe void RefreshName()
        {
            //byte[] Data = new byte[1024];
            //fixed (byte* p = presetData.Name)
            //{
            //    for (int i = 0; i < 1024; i++)
            //    {
            //        Data[i] = p[i];
            //    }
            //}
            NameTextBox.Text = Encoding.UTF8.GetString(((Span<byte>)presetData.Name).ToArray()).TrimEnd('\0');
        }
#pragma warning disable CS8629
        private void SaveSettingsHere(object sender, RoutedEventArgs e)
        {
            try
            {
                MainWindow mainWindow = (MainWindow)System.Windows.Application.Current.MainWindow;
                SettingsPreset presetData = new SettingsPreset();
                byte[] UnsortedPathData = Encoding.UTF8.GetBytes(mainWindow.CopyPathTextBox.Text);
                for (int i = 0; i < 1024; i++)
                {
                    presetData.UnsortedFilesPath[i] = (UnsortedPathData.Length - 1 < i ? (byte)0x00 : UnsortedPathData[i]);
                }

                byte[] SortedPathData = Encoding.UTF8.GetBytes(mainWindow.DestinationPathTextBox.Text);
                for (int i = 0; i < 1024; i++)
                {
                    presetData.DestinationPath[i] = (SortedPathData.Length - 1 < i ? (byte)0x00 : SortedPathData[i]);
                }

                presetData.DontCreateEmpties = (bool)mainWindow.dontCreateEmptiesBool.IsChecked ? (byte)1 : (byte)0;
                presetData.RenameFileIfDuplicate = (bool)mainWindow.renameIfDuplicateFound.IsChecked ? (byte)1 : (byte)0;

                if (Enum.TryParse(mainWindow.metadataTypeDropdown.Text, true, out MetadataSortType sortType))
                    presetData.sortType = sortType;
                else
                {
                    System.Windows.Forms.MessageBox.Show("Failed enumerating setting \"metadata type\". Check that it's not empty.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                presetData.CreateLogFile = (bool)mainWindow.createLogFileBool.IsChecked ? (byte)1 : (byte)0;
                presetData.CreateLogViewer = (bool)mainWindow.liveLoggingBool.IsChecked ? (byte)1 : (byte)0;

                presetData.UseImageMetadata = (bool)mainWindow.recieveImageMetadata.IsChecked ? (byte)1 : (byte)0;
                presetData.SortBlurryImages = (bool)mainWindow.sortByVarianceOfLaplacia.IsChecked ? (byte)1 : (byte)0;
                presetData.VarianceThreshold = mainWindow.varianceThresoldSlider.Value;

                if (double.TryParse(mainWindow.varianceThresholdMin.Text, out double min))
                    presetData.VarianceMin = min;
                else
                {
                    System.Windows.Forms.MessageBox.Show("Failed enumerating setting \"Minimum Variance\".", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (double.TryParse(mainWindow.varianceThresholdMax.Text, out double max))
                    presetData.VarianceMax = max;
                else
                {
                    System.Windows.Forms.MessageBox.Show("Failed enumerating setting \"Maximum Variance\".", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                this.presetData = presetData;
                System.Windows.Forms.MessageBox.Show("Successfuly saved settings to preset.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show($"Failed saving preset.\n\n{ex}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
