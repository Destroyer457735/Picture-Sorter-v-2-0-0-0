using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using BinaryCreator;
using CommunityToolkit;
using CommunityToolkit.Mvvm.Input;
using DebugLogger;
using ImageMagick;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using Microsoft.VisualBasic.Logging;
using Microsoft.WindowsAPICodePack.Dialogs;
using OpenCvSharp;
using Picture_Sorter_v_2_0_0_0.Controls;
using Prism;
using Prism.Commands;
using static System.Net.Mime.MediaTypeNames;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
/*
TODO:
    Create option to get image type from magic number instead of extension.
    Create option to get date from file name.
    Add more icons to buttons.
    Create live log viewer.
    //Create option to rename file if duplicate is found.
    //Create button to get variance of laplacian from image directly.
*/
namespace Picture_Sorter_v_2_0_0_0
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : System.Windows.Window
    {
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        public MainWindow()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        {
            InitializeComponent();

#pragma warning disable CS8622 // Nullability of reference types in type of parameter doesn't match the target delegate (possibly because of nullability attributes).
            worker.DoWork += Worker_DoWork;
            worker.ProgressChanged += Worker_ProgressChanged;
            worker.WorkerReportsProgress = true;
            worker.RunWorkerCompleted += Worker_RunWorkerCompleted;
#pragma warning restore CS8622 // Nullability of reference types in type of parameter doesn't match the target delegate (possibly because of nullability attributes).
        }
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);

            System.Windows.Application.Current.Shutdown();
        }

        public enum MetadataSortType : byte { Created, Modified }

        [InlineArray(512)]
        public struct Byte512
        {
            public byte data;
        }

        [InlineArray(1024)]
        public struct Byte1024
        {
            public byte data;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public unsafe struct SettingsPreset
        {
            public Byte512 Name;
            public Byte1024 UnsortedFilesPath;
            public Byte1024 DestinationPath;
            public MetadataSortType sortType;

            public byte DontCreateEmpties;
            public byte RenameFileIfDuplicate;
            
            public byte CreateLogFile;
            public byte CreateLogViewer;

            public byte UseImageMetadata;
            public byte SortBlurryImages;
            public double VarianceThreshold;
            public double VarianceMin;
            public double VarianceMax;


        }

        private void NumberValidationTextBox(object sender, TextCompositionEventArgs e)
        {
            Regex regex = new Regex("[^0-9.]+");
            e.Handled = regex.IsMatch(e.Text);
        }

        public ICommand SetWindowScaleCommand => new RelayCommand<double>(SetWindowScaleCommandHandler);

        private void SetWindowScaleCommandHandler(double parameter)
        {
            ScaleTransform transform = new ScaleTransform();
            ScaleX = (float)parameter;
            ScaleY = (float)parameter;
            transform.ScaleX = ScaleX;
            transform.ScaleY = ScaleY;
            foreach (System.Windows.Window window in System.Windows.Application.Current.Windows)
            {
                if(window.Content is FrameworkElement rootElement)
                {
                    object o = window.FindName("MainGrid");
                    Grid g = (Grid)o;
                    g.LayoutTransform = transform;
                }
            }
        }

        public static float ScaleX = 1;
        public static float ScaleY = 1;

        private void VarianceThreshold_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            varianceThresholdLabel.Content = $"Variance Thresold: {varianceThresoldSlider.Value}";
        }


        private BackgroundWorker worker = new BackgroundWorker();
        ProgressBar processingForm;
        bool foundConflictingDestinationPath = false;
        bool errored = false;
        Exception exception;
        bool emptyCopyPath = false;
        bool emptyPastePath = false;
        bool emptyMetadataType = false;
        string currentFileBeingCopied;
        string currentFileBeingCopiedPath;
        string currentWorkingDirectory;
        public DebugLogger.Log.LogFile log;
        public double trueVarianceValue;
        Stopwatch mainStopwatch;
        public struct Month
        {
            public string name;
            public int number;
            public Month(string _name, int _number)
            {
                name = _name;
                number = _number;
            }
        }
        public struct PathListByMonth
        {
            public List<string> paths;
            public Month month;
            public PathListByMonth(List<string> _paths, Month _month)
            {
                paths = _paths;
                month = _month;
            }
        }

        public struct PathListByYear
        {
            public List<string> paths;
            public int year;
            public PathListByYear(List<string> _paths, int _year)
            {
                paths = _paths;
                year = _year;
            }
        }

        public Month[] months = new Month[]
        {
            new Month("January",1), new Month("Febuary",2), new Month("March",3),
            new Month("April",4),new Month("May",5),new Month("June",6),
            new Month("July",7),new Month("August",8),new Month("September",9),new Month("October",10),
            new Month("November",11),new Month("December",12)
        };

        public static string[] imageExtensions = new string[]
        {
            ".bmp",".dib",".gif",".jpeg",".jpg",".jpe","jp2",".png",".webp",
            ".avif","pbm",".pgm",".ppm",".pxm",".pnm",".pfm",".sr",".ras",
            ".tiff",".tif","exr",".hdr","pic"
        };
        public static string[] unsuportedImageExtensions = new string[]
        {
            ".heic"
        };
        static double Variance(Mat image)
        {
            using (var laplacian = new Mat())
            {
                int kernel_size = 3;
                int scale = 1;
                int delta = 0;
                int ddepth = image.Type().Depth;
                Cv2.Laplacian(image, laplacian, ddepth, kernel_size, scale, delta);
                Cv2.MeanStdDev(laplacian, out var mean, out var stddev);
                return stddev.Val0 * stddev.Val0;
            }
        }
        private void PickCopyPath_Click(object sender, RoutedEventArgs e)
        {
            CommonOpenFileDialog folderBrowserDialog1 = new CommonOpenFileDialog();
            folderBrowserDialog1.Title = "Select a folder";
            folderBrowserDialog1.IsFolderPicker = true;

            if (folderBrowserDialog1.ShowDialog() == CommonFileDialogResult.Ok)
            {
                string selectedPath = folderBrowserDialog1.FileName;
                CopyPathTextBox.Text = selectedPath;
            }
        }
        private void PickDestinationPath_Click(object sender, RoutedEventArgs e)
        {
            CommonOpenFileDialog folderBrowserDialog1 = new CommonOpenFileDialog();
            folderBrowserDialog1.Title = "Select a folder";
            folderBrowserDialog1.IsFolderPicker = true;

            if (folderBrowserDialog1.ShowDialog() == CommonFileDialogResult.Ok)
            {
                string selectedPath = folderBrowserDialog1.FileName;
                DestinationPathTextBox.Text = selectedPath;
            }
        }

        public void WriteLineGeneral(string s, Brush b = null)
        {
            this.Dispatcher.Invoke(() =>
            {
                if ((bool)liveLoggingBool.IsChecked)
                {
                    App.liveLogger.WriteLine(s, b);
                }
                log.WriteLine(s);
            });
        }

        public void WriteLineGeneralToLogger(string s, ref DebugLogger.Log.LogFile logger, Brush b = null)
        {
            App.liveLogger.WriteLine(s, b);
            logger.WriteLine(s);
        }

        private void Worker_DoWork(object sender, DoWorkEventArgs e)
        {
            string copyPathTextBoxText = "";
            string destinationPathTextBoxText = "";
            string metadataType = "";
            bool sortByVarainceOfLaplaciaChecked = false;
            bool dontCreateEmptiesChecked = false;
            bool liveLoggingBoolChecked = false;
            bool renameDuplicates = false;
            bool useImageMetadata = false;

            this.Dispatcher.Invoke(() =>
            {
                copyPathTextBoxText = CopyPathTextBox.Text;
                destinationPathTextBoxText = DestinationPathTextBox.Text;
                metadataType = metadataTypeDropdown.Text;
                sortByVarainceOfLaplaciaChecked = sortByVarianceOfLaplacia.IsChecked == null ? false : (bool)sortByVarianceOfLaplacia.IsChecked;
                dontCreateEmptiesChecked = dontCreateEmptiesBool.IsChecked == null ? false : (bool)dontCreateEmptiesBool.IsChecked;
                liveLoggingBoolChecked = liveLoggingBool.IsChecked == null ? false : (bool)liveLoggingBool.IsChecked;
                renameDuplicates = renameIfDuplicateFound.IsChecked == null ? false : (bool)renameIfDuplicateFound.IsChecked;
                useImageMetadata = recieveImageMetadata.IsChecked == null ? false : (bool)recieveImageMetadata.IsChecked;
            });
            try
            {
                WriteLineGeneral("===================================NEW SORT INITALIZED===================================");
                if (copyPathTextBoxText == "" || copyPathTextBoxText == null)
                {
                    WriteLineGeneral("Error : Copy path was empty. Ending.");
                    emptyCopyPath = true;
                    return;
                }
                if (destinationPathTextBoxText == "" || destinationPathTextBoxText == null)
                {
                    WriteLineGeneral("Error : Destination path was empty. Ending.");
                    emptyPastePath = true;
                    return;
                }
                if (metadataType == "")
                {
                    WriteLineGeneral("Error : Metadata type was not selected. Ending.");
                    emptyMetadataType = true;
                    return;
                }
                WriteLineGeneral("-----------------Sorting Files Into Seperate Years-----------------");
                //Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
                string[] filePaths = System.IO.Directory.GetFiles(copyPathTextBoxText);
                List<List<string>> currentFilePaths = new List<List<string>>();
                List<int> foundYears = new List<int>();
                int currentYear;
                string[] absoluteCurrentFilePaths;
                double progress = 0;

                WriteLineGeneral("Finding all files from copy path...");
                for (int i = 0; i < filePaths.Length; i++)
                {

                    DateTime imageMetadataRead;
                    DateTime date;
                    try
                    {

                        var directories = ImageMetadataReader.ReadMetadata(filePaths[i]);
                        var subIfdDirectory = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
                        var dateTime = subIfdDirectory?.GetDescription(ExifDirectoryBase.TagDateTimeOriginal);

                        if (DateTime.TryParseExact(dateTime, "yyyy:MM:dd HH:mm:ss",
                            System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.None, out imageMetadataRead) && dateTime != String.Empty)
                        {
                            date = imageMetadataRead;
                            WriteLineGeneral($"Recovered Metadata Successfuly");
                        }
                        else
                        {
                            date = metadataType == "Created" ? File.GetCreationTime(filePaths[i]) : metadataType == "Modified" ? File.GetLastWriteTime(filePaths[i]) : throw new Exception("Metadata type was empty!");
                            WriteLineGeneral($"Couldn't Parse Metadata");
                        }
                    } catch (ImageProcessingException)
                    {
                        WriteLineGeneral($"Couldn't get metadata from file as a image. Assuming it is not an image.", Brushes.Yellow);
                        date = metadataType == "Created" ? File.GetCreationTime(filePaths[i]) : metadataType == "Modified" ? File.GetLastWriteTime(filePaths[i]) : throw new Exception("Metadata type was empty!");
                    }
                    currentYear = date.Year;
                    if (!foundYears.Contains(currentYear))
                    {
                        WriteLineGeneral($"Found item with different year: {currentYear} File name: {filePaths[i]}");
                        currentFilePaths.Add(new List<string> { filePaths[i] });
                        foundYears.Add(currentYear);
                    }
                    else
                    {
                        WriteLineGeneral($"Current year: {currentYear} File name: {filePaths[i]}");
                        currentFilePaths[foundYears.IndexOf(currentYear)].Add(filePaths[i]);
                    }
                }
                WriteLineGeneral("-----------------Starting Main Loop-----------------");
                for (int c = 0; c < currentFilePaths.Count; c++)
                {
                    currentYear = foundYears[c];
                    PathListByMonth[] pathListsByMonth = new PathListByMonth[12];
                    absoluteCurrentFilePaths = currentFilePaths[c].ToArray();
                    WriteLineGeneral($"-----------------Sorting Files of Year: {currentYear} Into Months-----------------");
                    for (int i = 0; i < pathListsByMonth.Length; i++)
                    {
                        WriteLineGeneral("Month: " + months[i].name);
                        pathListsByMonth[i].paths = new List<string>();
                        for (int k = 0; k < absoluteCurrentFilePaths.Length; k++)
                        {
                            DateTime imageMetadataRead;
                            DateTime date;
                            try
                            {

                                var directories = ImageMetadataReader.ReadMetadata(absoluteCurrentFilePaths[k]);
                                var subIfdDirectory = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
                                var dateTime = subIfdDirectory?.GetDescription(ExifDirectoryBase.TagDateTimeOriginal);

                                if (DateTime.TryParseExact(dateTime, "yyyy:MM:dd HH:mm:ss",
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    System.Globalization.DateTimeStyles.None, out imageMetadataRead) && dateTime != String.Empty)
                                {
                                    date = imageMetadataRead;
                                    WriteLineGeneral($"Recovered Metadata Successfuly");
                                }
                                else
                                {
                                    date = metadataType == "Created" ? File.GetCreationTime(filePaths[i]) : metadataType == "Modified" ? File.GetLastWriteTime(filePaths[i]) : throw new Exception("Metadata type was empty!");
                                    WriteLineGeneral($"Couldn't Parse Metadata");
                                }
                            }
                            catch (ImageProcessingException)
                            {
                                WriteLineGeneral($"Couldn't get metadata from file as a image. Assuming it is not an image.", Brushes.Yellow);
                                date = metadataType == "Created" ? File.GetCreationTime(filePaths[i]) : metadataType == "Modified" ? File.GetLastWriteTime(filePaths[i]) : throw new Exception("Metadata type was empty!");
                            }

                            if (date.Month == months[i].number)
                            {
                                WriteLineGeneral("File Path: " + absoluteCurrentFilePaths[k]);
                                WriteLineGeneral("File Name: " + System.IO.Path.GetFileName(absoluteCurrentFilePaths[k]));
                                pathListsByMonth[i].paths.Add(absoluteCurrentFilePaths[k]);
                            }
                        }
                        WriteLineGeneral("Computed Entries: " + pathListsByMonth[i].paths.Count);
                    }
                    WriteLineGeneral($"-----------------Begining Copy Phase-----------------");
                    WriteLineGeneral($"Sorting By Variance of the Laplacia: {sortByVarainceOfLaplaciaChecked}");
                    if (sortByVarainceOfLaplaciaChecked)
                    {
                        WriteLineGeneral($"Variance Threshold: {trueVarianceValue}");
                    }
                    int totalFilesThisYear = 0;
                    for (int i = 0; i < pathListsByMonth.Length; i++)
                    {
                        totalFilesThisYear += pathListsByMonth[i].paths.Count;
                    }

                    WriteLineGeneral($"Total files this cycle: {totalFilesThisYear.ToString()}");

                    for (int i = 0; i < months.Length; i++)
                    {
                        //WriteLineGeneral(pathListsByMonth[i].paths.Count.ToString());
                        if (dontCreateEmptiesChecked && pathListsByMonth[i].paths.Count == 0)
                        {
                            continue;
                        }
                        if (sortByVarainceOfLaplaciaChecked)
                        {
                            System.IO.Directory.CreateDirectory(destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name + "/Clear/");
                            System.IO.Directory.CreateDirectory(destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name + "/Blurry/");
                        }
                        else
                        {
                            System.IO.Directory.CreateDirectory(destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name);
                        }

                        for (int k = 0; k < pathListsByMonth[i].paths.Count; k++)
                        {
                            WriteLineGeneral("_________FILE_________");
                            currentFileBeingCopied = System.IO.Path.GetFileName(pathListsByMonth[i].paths[k]);
                            currentFileBeingCopiedPath = copyPathTextBoxText + "\\";
                            currentWorkingDirectory = destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name + "\\";
                            string from = copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k]);
                            WriteLineGeneral($"Copying From: {from}");
                            WriteLineGeneral(File.Exists(from) ? "The specified file exists." : "The specified file doesn't exist!");
                            bool isImage = imageExtensions.Any(s => s.Equals(System.IO.Path.GetExtension(from), StringComparison.OrdinalIgnoreCase));
                            bool isUnsupportedImage = unsuportedImageExtensions.Any(s => s.Equals(System.IO.Path.GetExtension(from), StringComparison.OrdinalIgnoreCase));
                            bool isBlurry = false;
                            if (sortByVarainceOfLaplaciaChecked)
                            {
                                if (isImage)
                                {
                                    try
                                    {
                                        WriteLineGeneral("File is Cv2 supported");
                                        Mat img = Cv2.ImRead(from, ImreadModes.Color);
                                        double variance = Variance(img);
                                        WriteLineGeneral("Variance of Laplacian: " + variance.ToString());
                                        if (variance < trueVarianceValue)
                                            isBlurry = true;
                                        else
                                            isBlurry = false;
                                    } catch (Exception exception)
                                    {
                                        isImage = false;
                                        WriteLineGeneral("Failed to process image! Setting \"isImage\" and \"isUnsupportedImage\" to false.", Brushes.Red);
                                        WriteLineGeneral("Error: ", Brushes.Red);
                                        WriteLineGeneral(exception.ToString(), Brushes.Red);
                                    }
                                }
                                else if (isUnsupportedImage)
                                {
                                    try 
                                    {
                                        WriteLineGeneral("File is Cv2 Unsupported. Converting to byte array...");
                                        byte[] image = File.ReadAllBytes(from);
                                        byte[] finalized;
                                        using (MagickImage imagePNG = new MagickImage(image))
                                        {
                                            imagePNG.Format = MagickFormat.Jpeg;
                                            var width = imagePNG.Width;
                                            var height = imagePNG.Height;
                                            finalized = imagePNG.ToByteArray(); // Note: Optimize this
                                            if (finalized == null)
                                                throw new NullReferenceException();
                                        }
                                        WriteLineGeneral("Converted Succesfuly");
                                        Mat img = Cv2.ImDecode(finalized, ImreadModes.Color);
                                        //Cv2.ImShow(currentFileBeingCopied, img);
                                        //System.Windows.MessageBox.Show("Continue?");
                                        double variance = Variance(img);
                                        WriteLineGeneral("Variance of Laplacian: " + variance.ToString());
                                        if (variance < trueVarianceValue)
                                            isBlurry = true;
                                        else
                                            isBlurry = false;
                                        }
                                    catch (Exception exception)
                                    {
                                        isImage = false;
                                        WriteLineGeneral("Failed to process image! Setting \"isImage\" and \"isUnsupportedImage\" to false.");
                                        WriteLineGeneral("Error: ");
                                        WriteLineGeneral(exception.ToString());
                                    }
                                } else
                                {
                                    WriteLineGeneral("File is not an image", Brushes.Aqua);
                                }
                            }
                            else
                            {
                                isBlurry = false;
                            }
                            string to = destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name + "\\" + (sortByVarainceOfLaplaciaChecked ? (isImage | isUnsupportedImage ? (isBlurry ? "Blurry\\" : "Clear\\") : "") : "") + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k]);
                            if (!File.Exists(to))
                            {
                                WriteLineGeneral($"Copying To: {to}");
                                WriteLineGeneral($"Copy Size: {new System.IO.FileInfo(from).Length}");
                                File.Copy(from, to);
                                WriteLineGeneral($"Copy Finished. Setting Metadata.");
                                File.SetLastWriteTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k])));
                                File.SetCreationTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k])));
                                WriteLineGeneral($"Metadata Set");
                            }
                            else
                            {
                                if(renameDuplicates)
                                {
                                    string toRootPath = System.IO.Path.GetDirectoryName(to);

                                    int count = 0;
                                    while(File.Exists(toRootPath + "\\" + System.IO.Path.GetFileNameWithoutExtension(pathListsByMonth[i].paths[k]) + $"({count})" + System.IO.Path.GetExtension(pathListsByMonth[i].paths[k])))
                                    {
                                        count++;
                                    }
                                    to = toRootPath + "\\" + System.IO.Path.GetFileNameWithoutExtension(pathListsByMonth[i].paths[k]) + $"({count})" + System.IO.Path.GetExtension(pathListsByMonth[i].paths[k]);

                                    WriteLineGeneral($"Copying To: {to}");
                                    WriteLineGeneral($"Copy Size: {new System.IO.FileInfo(from).Length}");
                                    File.Copy(from, to);
                                    WriteLineGeneral($"Copy Finished. Setting Metadata.");
                                    File.SetLastWriteTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k])));
                                    File.SetCreationTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k])));
                                    WriteLineGeneral($"Metadata Set");
                                } else
                                {
                                    WriteLineGeneral("Conflicting File Found: " + destinationPathTextBoxText + "\\" + months[i].name + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k]), Brushes.Yellow);
                                    foundConflictingDestinationPath = true;
                                }
                            }
                            progress += ((double)100.0 / filePaths.Length);
                            WriteLineGeneral("True Progress: " + progress.ToString());
                            WriteLineGeneral("Rounded Progress: " + ((int)Math.Ceiling(progress) <= 100 ? (int)Math.Ceiling(progress) : 100));
                            worker.ReportProgress((int)Math.Ceiling(progress) <= 100 ? (int)Math.Ceiling(progress) : 100);
                            WriteLineGeneral("_________FILE_END_________");
                        }
                    }
                }
                worker.ReportProgress(100);
            }
            catch (Exception error)
            {
                //Mouse.OverrideCursor = null;
                exception = error;
                errored = true;
                WriteLineGeneral(error.ToString(), Brushes.Red);
            }
        }
        private void Worker_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            processingForm.Progress.IsIndeterminate = false;
            processingForm.Progress.Value = e.ProgressPercentage;
            processingForm.Title = $"Progress: {e.ProgressPercentage.ToString()}%";
            processingForm.Label.Text = $"Progress precentage: {e.ProgressPercentage.ToString()}%\nCopying file: {currentFileBeingCopied}\nCurrent copying directory: {currentFileBeingCopiedPath}\nCurrent working directory: {currentWorkingDirectory}";
        }
        private void Worker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            ProgressBar.isClosable = true;
            processingForm.Close();
            ProgressBar.isClosable = false;
            mainStopwatch.Stop();
            //Mouse.OverrideCursor = null;
            WriteLineGeneral("===================================SORT END===================================");
            WriteLineGeneral($"Elapsed Time: {mainStopwatch.Elapsed}");
            if (foundConflictingDestinationPath)
            {
                WriteLineGeneral("Status: Conflicting File(s) Found", Brushes.Yellow);
                //statusMainLabel.Text = "Conflicting File(s) Found";
                System.Windows.Forms.MessageBox.Show("Found file(s) that already exist or are named the same.\nMake sure all files have been copied. If not then delete the copied file(s). Rename the main files. Then, try again.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (errored)
            {
                WriteLineGeneral("Status: Failed", Brushes.Red);
                //statusMainLabel.Text = "Failed";
                string path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + "/PictureSorter/" + $"logs/{DateTime.Now.ToString("yyyyMMddHHmmss")}.log";
                log.WriteToDisk(path);
                System.Windows.Forms.MessageBox.Show($"A fatal error has occured! A log file has been created at: {path}\nStack trace:\n{exception.ToString()}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else if (emptyCopyPath)
            {
                WriteLineGeneral("Status: Empty Copy Path", Brushes.Magenta);
                //statusMainLabel.Text = "Empty Copy Path";
                System.Windows.Forms.MessageBox.Show("Please enter a copy path.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else if (emptyPastePath)
            {
                //statusMainLabel.Text = "Empty Destination Path";
                WriteLineGeneral("Status: Empty Destination Path", Brushes.Magenta);
                System.Windows.Forms.MessageBox.Show("Please enter a destination path.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                //statusMainLabel.Text = "Success";
                WriteLineGeneral("Status: Success", Brushes.Green);
                System.Windows.Forms.MessageBox.Show("The process has finished successfuly!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            if ((bool)createLogFileBool.IsChecked && !errored)
            {
                //statusMainLabel.Text = "Writing Log File To Disk...";
                string path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + "/PictureSorter/" + $"logs/{DateTime.Now.ToString("yyyyMMddHHmmss")}.log";
                log.WriteToDisk(path);
            }
            App.liveLogger.Hide();
            //statusMainLabel.Text = "Ready";
        }
        private void Progress_Close(object sender, FormClosingEventArgs e)
        {
            e.Cancel = false;
        }
        private void Sort_Click(object sender, RoutedEventArgs e)
        {
            log.writeToDebug = true;
            if (!worker.IsBusy)
            {
                //statusMainLabel.Text = "Running...";
                log.ClearLog();
                App.liveLogger.ClearConsole();
                if ((bool)liveLoggingBool.IsChecked)
                {
                    App.liveLogger.Show();
                }
                mainStopwatch = Stopwatch.StartNew();
                trueVarianceValue = varianceThresoldSlider.Value;
                errored = false;
                foundConflictingDestinationPath = false;
                emptyCopyPath = false;
                emptyPastePath = false;
                processingForm = new ProgressBar();
                processingForm.Progress.IsIndeterminate = true;
                ScaleTransform transform = new ScaleTransform();
                transform.ScaleX = ScaleX;
                transform.ScaleY = ScaleY;
                processingForm.MainGrid.LayoutTransform = transform;
                processingForm.Progress.Value = 0;
                processingForm.Show();
                processingForm.Title = "Copying files: 0%";
                worker.RunWorkerAsync();
            }
        }
        private void toolStripStatusLabel1_Click(object sender, EventArgs e)
        {

        }
        private unsafe void AddSettingsAsPreset(object sender, RoutedEventArgs e)
        {
            try
            {
                SettingPresetItem preset = new SettingPresetItem();
                SettingsPreset presetData = new SettingsPreset();
                byte[] UnsortedPathData = Encoding.UTF8.GetBytes(CopyPathTextBox.Text);
                for (int i = 0; i<1024; i++)
                {
                    presetData.UnsortedFilesPath[i] = (UnsortedPathData.Length - 1 < i ? (byte)0x00 : UnsortedPathData[i]);
                }

                byte[] SortedPathData = Encoding.UTF8.GetBytes(DestinationPathTextBox.Text);
                for (int i = 0; i < 1024; i++)
                {
                    presetData.DestinationPath[i] = (SortedPathData.Length - 1 < i ? (byte)0x00 : SortedPathData[i]);
                }

                presetData.DontCreateEmpties = (bool)dontCreateEmptiesBool.IsChecked ? (byte)1 : (byte)0;
                presetData.RenameFileIfDuplicate = (bool)renameIfDuplicateFound.IsChecked ? (byte)1 : (byte)0;

                if (Enum.TryParse(metadataTypeDropdown.Text, true, out MetadataSortType sortType))
                    presetData.sortType = sortType;
                else
                {
                    System.Windows.Forms.MessageBox.Show("Failed enumerating setting \"metadata type\". Check that it's not empty.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                presetData.CreateLogFile = (bool)createLogFileBool.IsChecked ? (byte)1 : (byte)0;
                presetData.CreateLogViewer = (bool)liveLoggingBool.IsChecked ? (byte)1 : (byte)0;

                presetData.UseImageMetadata = (bool)recieveImageMetadata.IsChecked ? (byte)1 : (byte)0;
                presetData.SortBlurryImages = (bool)sortByVarianceOfLaplacia.IsChecked ? (byte)1 : (byte)0;
                presetData.VarianceThreshold = varianceThresoldSlider.Value;

                if (double.TryParse(varianceThresholdMin.Text, out double min))
                    presetData.VarianceMin = min;
                else
                {
                    System.Windows.Forms.MessageBox.Show("Failed enumerating setting \"Minimum Variance\".", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (double.TryParse(varianceThresholdMax.Text, out double max))
                    presetData.VarianceMax = max;
                else
                {
                    System.Windows.Forms.MessageBox.Show("Failed enumerating setting \"Maximum Variance\".", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                preset.presetData = presetData;
                preset.Margin = new Thickness(5, 0, 0, 0);

                StackPanel_Presets.Children.Add(preset);
                Dispatcher.BeginInvoke(DispatcherPriority.Input,
                    new Action(delegate () {
                        preset.NameTextBox.Focus();         // Set Logical Focus
                        Keyboard.Focus(preset.NameTextBox);
                        preset.NameTextBox.SelectAll();// Set Keyboard Focus
                    }));
            } catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show($"Failed saving preset.\n\n{ex}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SavePresetsFromMemoryToDisk(object sender, RoutedEventArgs e)
        {
            DebugLogger.Log.LogFile logger = new DebugLogger.Log.LogFile();
            App.liveLogger.ClearConsole();
            WriteLineGeneralToLogger("Saving presets to disk...", ref logger);
            try
            {
                Binary.BinDataSet data = new Binary.BinDataSet();
                data.header = App.presetBinaryHeader;
                data.versionCustom = App.presetReaderVersion;

                List<SettingsPreset> allPresets = new List<SettingsPreset>();


                WriteLineGeneralToLogger("Loading all preset data to memory...", ref logger);
                foreach (SettingPresetItem presetItem in StackPanel_Presets.Children)
                {
                    allPresets.Add(presetItem.presetData);
                }

                WriteLineGeneralToLogger("Marshaling data to byte array...", ref logger);
                Span<byte> marshalledPresets = MemoryMarshal.AsBytes(allPresets.ToArray().AsSpan());

                WriteLineGeneralToLogger("Adding data to dataset...", ref logger);
                data.AddSection(App.presetsSection, marshalledPresets.ToArray(), true);
                data.RefreshRVAs();
                data.RefreshSizes();
                data.WriteToDisk(App.presetFileLocation, App.presetReaderEndianness);

                WriteLineGeneralToLogger("Finished with code 0 (0x0)", ref logger);
                System.Windows.Forms.MessageBox.Show("Saved presets to disk successfuly!", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (Exception ex)
            {
                WriteLineGeneralToLogger($"[ERROR] {ex}", ref logger, Brushes.Red);
            }
        }

        private void ShowLiveLogger_Click(object sender, RoutedEventArgs e)
        {
            App.liveLogger.Show();
        }

        private void HideLiveLogger_Click(object sender, RoutedEventArgs e)
        {
            App.liveLogger.Hide();
        }
        private void ClearLiveLogger_Click(object sender, RoutedEventArgs e)
        {
            App.liveLogger.ClearConsole();
        }

        private void VarianceThresholdMin_TextComposition(object sender, TextCompositionEventArgs e)
        {
            NumberValidationTextBox(sender, e);
        }

        private void VarianceThresholdMin_TextChanged(object sender, TextChangedEventArgs e)
        {
            System.Windows.Controls.TextBox tb = (System.Windows.Controls.TextBox)sender;
            if (double.TryParse(tb.Text, out double result))
                varianceThresoldSlider.Minimum = result;
        }

        private void varianceThresholdMax_TextChanged(object sender, TextChangedEventArgs e)
        {
            System.Windows.Controls.TextBox tb = (System.Windows.Controls.TextBox)sender;
            if (double.TryParse(tb.Text, out double result))
                varianceThresoldSlider.Maximum = result;
        }

        private void SelectImageVariance_Click(object sender, RoutedEventArgs e)
        {
            string from = string.Empty;
            CommonOpenFileDialog folderBrowserDialog1 = new CommonOpenFileDialog();
            folderBrowserDialog1.Title = "Select a folder";
            folderBrowserDialog1.IsFolderPicker = false;

            if (folderBrowserDialog1.ShowDialog() == CommonFileDialogResult.Ok)
            {
                string selectedPath = folderBrowserDialog1.FileName;
                from = selectedPath;
            } else
            {
                return;
            }

            bool isImage = imageExtensions.Any(s => s.Equals(System.IO.Path.GetExtension(from), StringComparison.OrdinalIgnoreCase));
            bool isUnsupportedImage = unsuportedImageExtensions.Any(s => s.Equals(System.IO.Path.GetExtension(from), StringComparison.OrdinalIgnoreCase));



            if (isImage)
            {
                try
                {
                    WriteLineGeneral("File is Cv2 supported");
                    Mat img = Cv2.ImRead(from, ImreadModes.Color);
                    double variance = Variance(img);
                    WriteLineGeneral("Variance of Laplacian: " + variance.ToString());
                    if (varianceThresoldSlider.Maximum < variance)
                    {
                        varianceThresholdMax.Text = variance.ToString();
                        varianceThresoldSlider.Maximum = variance;
                    }
                    if (varianceThresoldSlider.Minimum > variance)
                    {
                        varianceThresholdMin.Text = variance.ToString();
                        varianceThresoldSlider.Minimum = variance;
                    }

                    varianceThresoldSlider.Value = variance;
                }
                catch (Exception exception)
                {
                    isImage = false;
                    WriteLineGeneral("Failed to process image!", Brushes.Red);
                    WriteLineGeneral("Error: ", Brushes.Red);
                    WriteLineGeneral(exception.ToString(), Brushes.Red);
                }
            }
            else if (isUnsupportedImage)
            {
                try
                {
                    WriteLineGeneral("File is Cv2 Unsupported. Converting to byte array...");
                    byte[] image = File.ReadAllBytes(from);
                    byte[] finalized;
                    using (MagickImage imagePNG = new MagickImage(image))
                    {
                        imagePNG.Format = MagickFormat.Jpeg;
                        var width = imagePNG.Width;
                        var height = imagePNG.Height;
                        finalized = imagePNG.ToByteArray(); // Note: Optimize this
                        if (finalized == null)
                            throw new NullReferenceException();
                    }
                    WriteLineGeneral("Converted Succesfuly");
                    Mat img = Cv2.ImDecode(finalized, ImreadModes.Color);
                    double variance = Variance(img);
                    WriteLineGeneral("Variance of Laplacian: " + variance.ToString());
                    if (varianceThresoldSlider.Maximum < variance)
                    {
                        varianceThresholdMax.Text = variance.ToString();
                        varianceThresoldSlider.Maximum = variance;
                    }
                    if (varianceThresoldSlider.Minimum > variance)
                    {
                        varianceThresholdMin.Text = variance.ToString();
                        varianceThresoldSlider.Minimum = variance;
                    }

                    varianceThresoldSlider.Value = variance;
                }
                catch (Exception exception)
                {
                    isImage = false;
                    WriteLineGeneral("Failed to process image!", Brushes.Red);
                    WriteLineGeneral("Error: ", Brushes.Red);
                    WriteLineGeneral(exception.ToString(), Brushes.Red);
                }
            }
            else
            {
                WriteLineGeneral("File is not an image", Brushes.Red);
                System.Windows.Forms.MessageBox.Show("File is not an image. Please select a valid image.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}