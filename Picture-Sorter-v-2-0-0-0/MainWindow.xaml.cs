using System;
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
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
using static Microsoft.WindowsAPICodePack.Shell.PropertySystem.SystemProperties.System;

#pragma warning disable CS8629
#pragma warning disable CS8625
#pragma warning disable CS8618
/*
TODO:
    Add caching for sha256 and varinace threshold.
*/
namespace Picture_Sorter_v_2_0_0_0
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : System.Windows.Window
    {
        public MainWindow()
        {
            InitializeComponent();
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
        public unsafe struct SettingsPreset_1_0_0_0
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

            //public ushort MaxThreads;
        }

        public unsafe struct SettingsPreset
        {
            public byte[] Name;
            public byte[] UnsortedFilesPath;
            public byte[] DestinationPath;
            public MetadataSortType sortType;

            public bool DontCreateEmpties;
            public bool RenameFileIfDuplicate;

            public bool CreateLogFile;
            public bool CreateLogViewer;

            public bool UseImageMetadata;
            public bool SortBlurryImages;
            public double VarianceThreshold;
            public double VarianceMin;
            public double VarianceMax;

            public int MaxThreads;

            public byte[] ToByteArray(Binary.Endian endianness)
            {
                return Binary.SmartConvertByteArrayToBytes(Name, endianness)
                    .Concat(Binary.SmartConvertByteArrayToBytes(UnsortedFilesPath, endianness))
                    .Concat(Binary.SmartConvertByteArrayToBytes(DestinationPath,endianness))
                    .Concat([(byte)sortType])
                    .Concat(Binary.ConvertBoolArrayToByteArray(new bool[6] { DontCreateEmpties, RenameFileIfDuplicate, CreateLogFile, CreateLogViewer, UseImageMetadata, SortBlurryImages }))
                    .Concat(Binary.ConvertValueToBytes(VarianceThreshold, endianness))
                    .Concat(Binary.ConvertValueToBytes(VarianceMin, endianness))
                    .Concat(Binary.ConvertValueToBytes(VarianceMax, endianness))
                    .Concat(Binary.ConvertValueToBytes(MaxThreads, endianness)).ToArray();
            }

            public void ReadFromLegacyVersion(SettingsPreset_1_0_0_0 preset)
            {
                this.Name = new byte[512];
                for(int i = 0; i<512; i++)
                    this.Name[i] = preset.Name[i];

                this.UnsortedFilesPath = new byte[1024];
                for (int i = 0; i < 1024; i++)
                    this.UnsortedFilesPath[i] = preset.UnsortedFilesPath[i];

                this.DestinationPath = new byte[1024];
                for (int i = 0; i < 1024; i++)
                    this.DestinationPath[i] = preset.DestinationPath[i];

                this.sortType = preset.sortType;

                this.DontCreateEmpties = preset.DontCreateEmpties == 1 ? true : false;
                this.RenameFileIfDuplicate = preset.RenameFileIfDuplicate == 1 ? true : false;

                this.CreateLogFile = preset.CreateLogFile == 1 ? true : false;
                this.CreateLogViewer = preset.CreateLogViewer == 1 ? true : false;

                this.UseImageMetadata = preset.UseImageMetadata == 1 ? true : false;
                this.VarianceThreshold = preset.VarianceThreshold;
                this.VarianceMin = preset.VarianceMin;
                this.VarianceMax = preset.VarianceMax;
            }
        }

        private void NumberValidationTextBox(object sender, TextCompositionEventArgs e)
        {
            Regex regex = new Regex("[^0-9.]+");
            e.Handled = regex.IsMatch(e.Text);
        }
        private void IntValidationTextBox(object sender, TextCompositionEventArgs e)
        {
            Regex regex = new Regex("[^0-9]+");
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
        public int sharedProgress;
        public bool progressCalculating = false;
        public bool workerBusy = false;
        public List<BrushedLog> logBuffer = new List<BrushedLog>();
        public int threadCount = 10;
        public int workingThreadAmount = 0;
        public bool stvcachingEnabled = true;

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

        public struct ThreadProgress
        {
            public int threadID;
            public string workingPathCopy;
            public string workingPathPaste;
            public string workingFileCopy;
            public string workingFilePaste;
            public string status;
            public bool isEmpty;

            public override string ToString()
            {
                if (isEmpty)
                    return "Empty Thread";
                return $"Thread: {threadID.ToString()}\nStatus: {status}\nCopying Path: \"{workingPathCopy}\"\nCopying File: \"{workingFileCopy}\"\nDestinaition Path: \"{workingPathPaste}\"\nDestination File Name: \"{workingFilePaste}\"\n========================";
            }
        }

        public ThreadProgress[] workingThreads;
        public bool[] availableWorkingThreads;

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
            if ((bool)liveLoggingBool.IsChecked)
            {
                this.Dispatcher.BeginInvoke(new Action(() =>
                {
                    App.liveLogger.WriteLine(s, b);
                }));
            }
            log.WriteLine(s);
        }

        public struct BrushedLog
        {
            public Brush brush;
            public string content;
        }

        public void WriteLineBulk(BrushedLog[] bulkData)
        {
            if ((bool)liveLoggingBool.IsChecked)
            {
                List<Run> runList = new List<Run>();
                foreach (BrushedLog bl in bulkData)
                {
                    runList.Add(new Run() { Text = "\n" + bl.content, Foreground = bl.brush == null ? Brushes.White : bl.brush });
                }
                App.liveLogger.MainText.Inlines.AddRange(runList);
            }
            foreach (BrushedLog bl in bulkData)
            {
                log.WriteLine(bl.content);
            }
        }

        public void WriteLineGeneralToLogger(string s, ref DebugLogger.Log.LogFile logger, Brush b = null)
        {
            App.liveLogger.WriteLine(s, b);
            logger.WriteLine(s);
        }
        private async void Worker_DoWork()
        {
            workingThreads = new ThreadProgress[threadCount];
            for(int i = 0; i<threadCount; i++)
            {
                workingThreads[i].isEmpty = true;
            }
            availableWorkingThreads = Enumerable.Repeat(true,threadCount).ToArray();
            workerBusy = true;
            progressCalculating = true;
            sharedProgress = 0;
            string copyPathTextBoxText = "";
            string destinationPathTextBoxText = "";
            string metadataType = "";
            bool sortByVarainceOfLaplaciaChecked = false;
            bool dontCreateEmptiesChecked = false;
            bool liveLoggingBoolChecked = false;
            bool renameDuplicates = false;
            bool useImageMetadata = false;
            IProgress<int> progressPrecentage = new Progress<int>();
            int UI_Updates = 0;
            long lastUpdate = 0L;
            List<App.ShaToVarianceCacheEntry> newStvCacheEntries = new List<App.ShaToVarianceCacheEntry>();

            //this.Dispatcher.Invoke(() =>
            //{
                copyPathTextBoxText = CopyPathTextBox.Text;
                destinationPathTextBoxText = DestinationPathTextBox.Text;
                metadataType = metadataTypeDropdown.Text;
                sortByVarainceOfLaplaciaChecked = sortByVarianceOfLaplacia.IsChecked == null ? false : (bool)sortByVarianceOfLaplacia.IsChecked;
                dontCreateEmptiesChecked = dontCreateEmptiesBool.IsChecked == null ? false : (bool)dontCreateEmptiesBool.IsChecked;
                liveLoggingBoolChecked = liveLoggingBool.IsChecked == null ? false : (bool)liveLoggingBool.IsChecked;
                renameDuplicates = renameIfDuplicateFound.IsChecked == null ? false : (bool)renameIfDuplicateFound.IsChecked;
                useImageMetadata = recieveImageMetadata.IsChecked == null ? false : (bool)recieveImageMetadata.IsChecked;
                progressPrecentage = new Progress<int>(value =>
                {
                    long now = Environment.TickCount;
                    Debug.WriteLine("THREAD : " + Thread.CurrentThread.ManagedThreadId);
                    if (now - lastUpdate > 50)
                    {
                        lastUpdate = now;
                        UI_Updates++;
                        processingForm.Progress.IsIndeterminate = false;
                        processingForm.Progress.Value = value;
                        processingForm.Title = $"Progress: {value.ToString()}%";
                        processingForm.Label.Text = $"Progress precentage: {value.ToString()}%\nCopying file: {currentFileBeingCopied}\nCurrent copying directory: {currentFileBeingCopiedPath}\nCurrent working directory: {currentWorkingDirectory}";
                    }
                });
            //});
            try
            {
                logBuffer.Add(new BrushedLog() { content = "===================================NEW SORT INITALIZED===================================" });
                if (copyPathTextBoxText == "" || copyPathTextBoxText == null)
                {
                    logBuffer.Add(new BrushedLog() { content = "Error : Copy path was empty. Ending." });
                    emptyCopyPath = true;
                    Worker_RunWorkerCompleted();
                    return;
                }
                if (destinationPathTextBoxText == "" || destinationPathTextBoxText == null)
                {
                    logBuffer.Add(new BrushedLog() { content = "Error : Destination path was empty. Ending." });
                    emptyPastePath = true;
                    Worker_RunWorkerCompleted();
                    return;
                }
                if (metadataType == "")
                {
                    logBuffer.Add(new BrushedLog() { content = "Error : Metadata type was not selected. Ending." });
                    emptyMetadataType = true;
                    Worker_RunWorkerCompleted();
                    return;
                }
                logBuffer.Add(new BrushedLog() { content = "-----------------Sorting Files Into Seperate Years-----------------" });
                Cv2.SetNumThreads(1);
                //Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
                string[] filePaths = System.IO.Directory.GetFiles(copyPathTextBoxText);
                List<List<string>> currentFilePaths = new List<List<string>>();
                List<int> foundYears = new List<int>();
                int currentYear;
                string[] absoluteCurrentFilePaths;
                double progress = 0;

                logBuffer.Add(new BrushedLog() { content = "Finding all files from copy path..." });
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
                            //logBuffer.Add(new BrushedLog() { content = $"Recovered Metadata Successfuly" });
                        }
                        else
                        {
                            date = metadataType == "Created" ? File.GetCreationTime(filePaths[i]) : metadataType == "Modified" ? File.GetLastWriteTime(filePaths[i]) : throw new Exception("Metadata type was empty!");
                            //logBuffer.Add(new BrushedLog() { content = $"Couldn't Parse Metadata" });
                        }
                    }
                    catch (ImageProcessingException)
                    {
                        //logBuffer.Add(new BrushedLog() { content = $"Couldn't get metadata from file as a image. Assuming it is not an image.", brush = Brushes.Yellow });
                        date = metadataType == "Created" ? File.GetCreationTime(filePaths[i]) : metadataType == "Modified" ? File.GetLastWriteTime(filePaths[i]) : throw new Exception("Metadata type was empty!");
                    }
                    currentYear = date.Year;
                    if (!foundYears.Contains(currentYear))
                    {
                        //logBuffer.Add(new BrushedLog() { content = $"Found item with different year: {currentYear} File name: {filePaths[i]}" });
                        currentFilePaths.Add(new List<string> { filePaths[i] });
                        foundYears.Add(currentYear);
                    }
                    else
                    {
                        //logBuffer.Add(new BrushedLog() { content = $"Current year: {currentYear} File name: {filePaths[i]}" });
                        currentFilePaths[foundYears.IndexOf(currentYear)].Add(filePaths[i]);
                    }
                }
                logBuffer.Add(new BrushedLog() { content = "-----------------Starting Main Loop-----------------" });

                for (int c = 0; c < currentFilePaths.Count; c++)
                {
                    currentYear = foundYears[c];
                    PathListByMonth[] pathListsByMonth = new PathListByMonth[12];
                    absoluteCurrentFilePaths = currentFilePaths[c].ToArray();
                    List<int> processedIndexes = new List<int>();
                    logBuffer.Add(new BrushedLog() { content = $"-----------------Sorting Files of Year: {currentYear} Into Months-----------------" });

                    for (int i = 0; i < pathListsByMonth.Length; i++)
                    {
                        pathListsByMonth[i].paths = new List<string>();
                        pathListsByMonth[i].month = new Month(months[i].name, i);
                    }

                    for (int i = 0; i < absoluteCurrentFilePaths.Length; i++)
                    {
                        logBuffer.Add(new BrushedLog() { content = "Calculating Month of File: " + absoluteCurrentFilePaths[i] });
                        DateTime imageMetadataRead;
                        DateTime date;
                        if (useImageMetadata)
                        {
                            try
                            {

                                var directories = ImageMetadataReader.ReadMetadata(absoluteCurrentFilePaths[i]);
                                var subIfdDirectory = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
                                var dateTime = subIfdDirectory?.GetDescription(ExifDirectoryBase.TagDateTimeOriginal);

                                if (DateTime.TryParseExact(dateTime, "yyyy:MM:dd HH:mm:ss",
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    System.Globalization.DateTimeStyles.None, out imageMetadataRead) && dateTime != String.Empty)
                                {
                                    date = imageMetadataRead;
                                    logBuffer.Add(new BrushedLog() { content = $"Recovered Metadata Successfuly" });
                                }
                                else
                                {
                                    date = metadataType == "Created" ? File.GetCreationTime(absoluteCurrentFilePaths[i]) : metadataType == "Modified" ? File.GetLastWriteTime(absoluteCurrentFilePaths[i]) : throw new Exception("Metadata type was empty!");
                                    logBuffer.Add(new BrushedLog() { content = $"Couldn't Parse Metadata" });
                                }
                            }
                            catch (ImageProcessingException)
                            {
                                //WriteLineGeneral($"Couldn't get metadata from file as a image. Assuming it is not an image.", Brushes.Yellow);
                                date = metadataType == "Created" ? File.GetCreationTime(absoluteCurrentFilePaths[i]) : metadataType == "Modified" ? File.GetLastWriteTime(absoluteCurrentFilePaths[i]) : throw new Exception("Metadata type was empty!");
                            }
                        }
                        else
                        {
                            date = metadataType == "Created" ? File.GetCreationTime(absoluteCurrentFilePaths[i]) : metadataType == "Modified" ? File.GetLastWriteTime(absoluteCurrentFilePaths[i]) : throw new Exception("Metadata type was empty!");
                        }

                        if (pathListsByMonth[date.Month - 1].paths == null)
                        {
                            pathListsByMonth[date.Month - 1].paths = new List<string>();
                        }
                        pathListsByMonth[date.Month - 1].paths.Add(absoluteCurrentFilePaths[i]);
                    }

                    logBuffer.Add(new BrushedLog() { content = $"-----------------Begining Copy Phase-----------------" });
                    logBuffer.Add(new BrushedLog() { content = $"Sorting By Variance of the Laplacia: {sortByVarainceOfLaplaciaChecked}" });
                    if (sortByVarainceOfLaplaciaChecked)
                    {
                        logBuffer.Add(new BrushedLog() { content = $"Variance Threshold: {trueVarianceValue}" });
                    }
                    int totalFilesThisYear = 0;
                    for (int i = 0; i < pathListsByMonth.Length; i++)
                    {
                        if (pathListsByMonth[i].paths == null)
                        {
                            continue;
                        }
                        totalFilesThisYear += pathListsByMonth[i].paths.Count;
                    }

                    logBuffer.Add(new BrushedLog() { content = $"Total files this cycle: {totalFilesThisYear.ToString()}" });

                    for (int i = 0; i < months.Length; i++)
                    {
                        logBuffer.Add(new BrushedLog() { content = pathListsByMonth[i].paths.Count.ToString() });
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

                        var semaphore = new SemaphoreSlim(threadCount);
                        List<System.Threading.Tasks.Task> tasks = new List<System.Threading.Tasks.Task>();

                        for (int d = 0; d < pathListsByMonth[i].paths.Count; d++)
                        {
                            int k = d;
                            int icapture = i;


                            tasks.Add(System.Threading.Tasks.Task.Run(async () =>
                            {
                                int semaphoreCount;
                                await semaphore.WaitAsync();
                                ThreadProgress threadProgress = new ThreadProgress();
                                int threadProgressIndex = 0;
                                threadProgressIndex = Array.FindIndex(availableWorkingThreads, val => val);
                                availableWorkingThreads[threadProgressIndex] = false;
                                workingThreads[threadProgressIndex] = threadProgress;

                                
                                try
                                {
                                    workingThreads[threadProgressIndex].threadID = Environment.CurrentManagedThreadId;
                                    workingThreads[threadProgressIndex].workingPathCopy = "undefined";
                                    workingThreads[threadProgressIndex].workingPathPaste = "undefined";
                                    workingThreads[threadProgressIndex].workingFileCopy = "undefined";
                                    workingThreads[threadProgressIndex].workingFilePaste = "undefined";
                                    workingThreads[threadProgressIndex].status = "Calculating..";
                                    workingThreads[threadProgressIndex].isEmpty = false;
                                    workingThreadAmount++;

                                    List<BrushedLog> brushedLogs = new List<BrushedLog>();
                                    brushedLogs.Add(new BrushedLog { content = "_________FILE_________" });
                                    sharedProgress = (int)Math.Ceiling(progress) <= 100 ? (int)Math.Ceiling(progress) : 100;
                                    currentFileBeingCopied = System.IO.Path.GetFileName(pathListsByMonth[icapture].paths[k]);
                                    currentFileBeingCopiedPath = copyPathTextBoxText + "\\";
                                    currentWorkingDirectory = destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[icapture].name + "\\";
                                    string from = copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[icapture].paths[k]);
                                    brushedLogs.Add(new BrushedLog { content = $"Copying From: {from}" });
                                    brushedLogs.Add(new BrushedLog { content = File.Exists(from) ? "The specified file exists." : "The specified file doesn't exist!" });
                                    bool isImage = imageExtensions.Any(s => s.Equals(System.IO.Path.GetExtension(from), StringComparison.OrdinalIgnoreCase));
                                    bool isUnsupportedImage = unsuportedImageExtensions.Any(s => s.Equals(System.IO.Path.GetExtension(from), StringComparison.OrdinalIgnoreCase));
                                    bool isBlurry = false;

                                    workingThreads[threadProgressIndex].workingPathCopy = System.IO.Path.GetDirectoryName(from) ?? throw new NullReferenceException();
                                    workingThreads[threadProgressIndex].workingPathCopy = System.IO.Path.GetFileName(from);

                                    if (sortByVarainceOfLaplaciaChecked)
                                    {
                                        workingThreads[threadProgressIndex].status = "Determining Blurriness...";
                                        Stopwatch stopwatch = Stopwatch.StartNew();
                                        bool stvMatch = false;
                                        if((isImage || isUnsupportedImage)&&stvcachingEnabled)
                                        {
                                            using var stream = File.OpenRead(from);
                                            byte[] sha256 = SHA256.HashData(stream);
                                            stvMatch = App.stvCache.Any(v => ((Span<byte>)v.hash).ToArray().SequenceEqual(sha256));
                                            if (stvMatch)
                                            {
                                                int index = Array.FindIndex(App.stvCache, v => ((Span<byte>)v.hash).ToArray().SequenceEqual(sha256));
                                                double variance = App.stvCache[index].variance;
                                                if (variance < trueVarianceValue)
                                                    isBlurry = true;
                                                else
                                                    isBlurry = false;
                                            }
                                        }
                                        if (!stvMatch)
                                        {
                                            if (isImage)
                                            {
                                                try
                                                {
                                                    brushedLogs.Add(new BrushedLog { content = "File is Cv2 supported" });
                                                    Mat img = Cv2.ImRead(from, ImreadModes.ReducedGrayscale2);
                                                    double variance = Variance(img);
                                                    brushedLogs.Add(new BrushedLog { content = "Variance of Laplacian: " + variance.ToString() });
                                                    if (variance < trueVarianceValue)
                                                        isBlurry = true;
                                                    else
                                                        isBlurry = false;
                                                    if (stvcachingEnabled)
                                                    {
                                                        using var stream = File.OpenRead(from);
                                                        byte[] sha256 = SHA256.HashData(stream);
                                                        App.Byte32 sha256inline = new App.Byte32();
                                                        sha256.AsSpan().CopyTo(sha256inline);

                                                        newStvCacheEntries.Add(new App.ShaToVarianceCacheEntry { hash = sha256inline, variance = variance });
                                                    }
                                                }
                                                catch (Exception exception)
                                                {
                                                    isImage = false;
                                                    brushedLogs.Add(new BrushedLog { content = "Failed to process image! Setting \"isImage\" and \"isUnsupportedImage\" to false.", brush = Brushes.Red });
                                                    brushedLogs.Add(new BrushedLog { content = "Error: ", brush = Brushes.Red });
                                                    brushedLogs.Add(new BrushedLog { content = exception.ToString(), brush = Brushes.Red });
                                                }
                                            }
                                            else if (isUnsupportedImage)
                                            {
                                                byte[] finalized;
                                                try
                                                {
                                                    brushedLogs.Add(new BrushedLog { content = "File is Cv2 Unsupported. Converting to byte array..." });
                                                    Stream image = File.OpenRead(from);
                                                    uint width;
                                                    uint height;
                                                    using (MagickImage imagePNG = new MagickImage(image))
                                                    {
                                                        imagePNG.Format = MagickFormat.Bgra;
                                                        imagePNG.Quality = 20;
                                                        width = imagePNG.Width;
                                                        height = imagePNG.Height;
                                                        finalized = ArrayPool<byte>.Shared.Rent((int)(imagePNG.Width * imagePNG.Height * imagePNG.ChannelCount));
                                                        finalized = imagePNG.ToByteArray(); // Note: Optimize this
                                                        if (finalized == null)
                                                            throw new NullReferenceException();
                                                    }
                                                    brushedLogs.Add(new BrushedLog { content = "Converted Succesfuly" });
                                                    Mat img = Mat.FromPixelData((int)height, (int)width, MatType.CV_8UC3, finalized);
                                                    //Cv2.ImShow(currentFileBeingCopied, img);
                                                    //System.Windows.MessageBox.Show("Continue?");
                                                    double variance = Variance(img);
                                                    brushedLogs.Add(new BrushedLog { content = "Variance of Laplacian: " + variance.ToString() });
                                                    if (variance < trueVarianceValue)
                                                        isBlurry = true;
                                                    else
                                                        isBlurry = false;
                                                    if (stvcachingEnabled)
                                                    {
                                                        using var stream = File.OpenRead(from);
                                                        byte[] sha256 = SHA256.HashData(stream);
                                                        App.Byte32 sha256inline = new App.Byte32();
                                                        sha256.AsSpan().CopyTo(sha256inline);

                                                        newStvCacheEntries.Add(new App.ShaToVarianceCacheEntry { hash = sha256inline, variance = variance });
                                                    }
                                                }
                                                catch (Exception exception)
                                                {
                                                    isImage = false;
                                                    brushedLogs.Add(new BrushedLog { content = "Failed to process image! Setting \"isImage\" and \"isUnsupportedImage\" to false.", brush = Brushes.Red });
                                                    brushedLogs.Add(new BrushedLog { content = "Error: ", brush = Brushes.Red });
                                                    brushedLogs.Add(new BrushedLog { content = exception.ToString(), brush = Brushes.Red });
                                                }
                                            }
                                            else
                                            {
                                                brushedLogs.Add(new BrushedLog { content = "File is not an image", brush = Brushes.Aqua });
                                            }
                                        }
                                        stopwatch.Stop();
                                        brushedLogs.Add(new BrushedLog { content = $"Calculation time: {stopwatch.Elapsed} " });
                                    }
                                    else
                                    {
                                        isBlurry = false;
                                    }
                                    string to = destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[icapture].name + "\\" + (sortByVarainceOfLaplaciaChecked ? (isImage | isUnsupportedImage ? (isBlurry ? "Blurry\\" : "Clear\\") : "") : "") + System.IO.Path.GetFileName(pathListsByMonth[icapture].paths[k]);
                                    
                                    workingThreads[threadProgressIndex].status = "Copying File...";

                                    Stopwatch copyStopwatch = Stopwatch.StartNew();
                                    if (!File.Exists(to))
                                    {
                                        brushedLogs.Add(new BrushedLog { content = $"Copying To: {to}" });
                                        brushedLogs.Add(new BrushedLog { content = $"Copy Size: {new System.IO.FileInfo(from).Length}" });
                                        File.Copy(from, to);
                                        brushedLogs.Add(new BrushedLog { content = $"Copy Finished. Setting Metadata." });
                                        File.SetLastWriteTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[icapture].paths[k])));
                                        File.SetCreationTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[icapture].paths[k])));
                                        brushedLogs.Add(new BrushedLog { content = $"Metadata Set" });
                                    }
                                    else
                                    {
                                        if (renameDuplicates)
                                        {
                                            string toRootPath = System.IO.Path.GetDirectoryName(to) ?? throw new NullReferenceException();

                                            int count = 0;
                                            while (File.Exists(toRootPath + "\\" + System.IO.Path.GetFileNameWithoutExtension(pathListsByMonth[icapture].paths[k]) + $"({count})" + System.IO.Path.GetExtension(pathListsByMonth[icapture].paths[k])))
                                            {
                                                count++;
                                            }
                                            to = toRootPath + "\\" + System.IO.Path.GetFileNameWithoutExtension(pathListsByMonth[icapture].paths[k]) + $"({count})" + System.IO.Path.GetExtension(pathListsByMonth[icapture].paths[k]);
                                            workingThreads[threadProgressIndex].workingPathPaste = System.IO.Path.GetDirectoryName(to) ?? throw new NullReferenceException();
                                            workingThreads[threadProgressIndex].workingFilePaste = System.IO.Path.GetFileName(to);

                                            brushedLogs.Add(new BrushedLog { content = $"Copying To: {to}" });
                                            brushedLogs.Add(new BrushedLog { content = $"Copy Size: {new System.IO.FileInfo(from).Length}" });
                                            File.Copy(from, to);
                                            brushedLogs.Add(new BrushedLog { content = $"Copy Finished. Setting Metadata." });
                                            File.SetLastWriteTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[icapture].paths[k])));
                                            File.SetCreationTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[icapture].paths[k])));
                                            brushedLogs.Add(new BrushedLog { content = $"Metadata Set" });
                                        }
                                        else
                                        {
                                            //WriteLineGeneral("Conflicting File Found: " + destinationPathTextBoxText + "\\" + months[icapture].name + "\\" + System.IO.Path.GetFileName(pathListsByMonth[icapture].paths[k]), Brushes.Yellow);
                                            foundConflictingDestinationPath = true;
                                        }
                                    }

                                    copyStopwatch.Stop();
                                    brushedLogs.Add(new BrushedLog { content = $"Copy time: {copyStopwatch.Elapsed}" });

                                    progress += ((double)100.0 / filePaths.Length);
                                    brushedLogs.Add(new BrushedLog { content = "True Progress: " + progress.ToString() });
                                    brushedLogs.Add(new BrushedLog { content = "Rounded Progress: " + ((int)Math.Ceiling(progress) <= 100 ? (int)Math.Ceiling(progress) : 100) });

                                    sharedProgress = (int)Math.Ceiling(progress) <= 100 ? (int)Math.Ceiling(progress) : 100;
                                    //UpdateProgress(sharedProgress);
                                    brushedLogs.Add(new BrushedLog { content = "_________FILE_END_________" });
                                    logBuffer.AddRange(brushedLogs);
                                }
                                catch (Exception ex)
                                {
                                    Debug.WriteLine(ex);
                                    exception = ex;
                                    errored = true;
                                    //WriteLineGeneral(ex.ToString(), Brushes.Red);
                                    Worker_RunWorkerCompleted();
                                    return;
                                }
                                finally
                                {
                                    workingThreads[threadProgressIndex].isEmpty = true;
                                    availableWorkingThreads[threadProgressIndex] = true;
                                    workingThreadAmount--;
                                    semaphoreCount = semaphore.Release();
                                }
                            }));
                        };
                        await System.Threading.Tasks.Task.WhenAll(tasks);
                        tasks.Clear();
                        semaphore.Dispose();
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                        GC.Collect();
                    }
                }
                //System.Windows.Forms.MessageBox.Show(UI_Updates.ToString());
                //UpdateProgress(100);
                App.stvCache = App.stvCache.Concat(newStvCacheEntries).ToArray();
                Worker_RunWorkerCompleted();
            }
            catch (Exception error)
            {
                //Mouse.OverrideCursor = null;
                exception = error;
                errored = true;
                WriteLineGeneral(error.ToString(), Brushes.Red);
                Worker_RunWorkerCompleted();
            }
        }
        private void UpdateProgress(int progress)
        {
            Dispatcher.BeginInvoke(() =>
            {
                processingForm.Progress.IsIndeterminate = false;
                processingForm.Progress.Value = progress;
                processingForm.Title = $"Progress: {progress.ToString()}%";
                processingForm.Label.Text = $"Progress precentage: {progress.ToString()}%\nCopying file: {currentFileBeingCopied}\nCurrent copying directory: {currentFileBeingCopiedPath}\nCurrent working directory: {currentWorkingDirectory}";
            });
        }
        private void Worker_RunWorkerCompleted()
        {
            workerBusy = false;
            ProgressBar.isClosable = true;
            processingForm.Close();
            ProgressBar.isClosable = false;
            mainStopwatch.Stop();
            //Mouse.OverrideCursor = null;
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();

            Process.GetCurrentProcess().MinWorkingSet = Process.GetCurrentProcess().MinWorkingSet;

            App.SaveCache();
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
            else if (emptyMetadataType)
            {
                WriteLineGeneral("Status: Empty Metadata Type", Brushes.Magenta);
                System.Windows.Forms.MessageBox.Show("Please enter a value in metadata source.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            loggerUpdater.Stop();
            progressUpdater.Stop();
            App.liveLogger.Hide();
            //statusMainLabel.Text = "Ready";
        }
        private void Progress_Close(object sender, FormClosingEventArgs e)
        {
            e.Cancel = false;
        }
        private DispatcherTimer progressUpdater = new DispatcherTimer()
        {
            Interval = TimeSpan.FromMilliseconds(25),
        };
        private DispatcherTimer loggerUpdater = new DispatcherTimer()
        {
            Interval = TimeSpan.FromMilliseconds(75),
        };
        private void Sort_Click(object sender, RoutedEventArgs e)
        {
            log.writeToDebug = false;
            PerformanceCounter cpuCounter;
            PerformanceCounter ramCounter;
            PerformanceCounter diskCounter;

            cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            ramCounter = new PerformanceCounter("Memory", "Available MBytes");
            diskCounter = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total");
            progressUpdater.Tick += (e1,e2) =>
            {
                processingForm.Progress.IsIndeterminate = false;
                processingForm.Progress.Value = sharedProgress;
                processingForm.Title = $"Progress: {sharedProgress.ToString()}%";
                processingForm.Label.Text = $"Progress precentage: {sharedProgress.ToString()}%\n" +
                $"Working Threads: {workingThreadAmount}\n" +
                $"CPU Usage: {cpuCounter.NextValue()}%\n" +
                $"Memory Usage: {ramCounter.NextValue()} MB\n" +
                $"Disk Usage: {diskCounter.NextValue()}%";
                processingForm.ThreadInfo.Text = $"========================\n" + $"{string.Join("\n", workingThreads.Select(s => s.ToString()))}";
            };

            loggerUpdater.Tick += UpdateLiveLogger;


            loggerUpdater.Start();

            progressUpdater.Start();

            if (!workerBusy)
            {
                //statusMainLabel.Text = "Running...";
                log.ClearLog();
                App.liveLogger.ClearConsole();
                if ((bool)liveLoggingBool.IsChecked)
                {
                    App.liveLogger.Show();
                }
                logBuffer = new List<BrushedLog>();
                mainStopwatch = Stopwatch.StartNew();
                trueVarianceValue = varianceThresoldSlider.Value;
                errored = false;
                foundConflictingDestinationPath = false;
                emptyCopyPath = false;
                emptyPastePath = false;
                emptyMetadataType = false;
                processingForm = new ProgressBar();
                processingForm.Progress.IsIndeterminate = true;
                ScaleTransform transform = new ScaleTransform();
                transform.ScaleX = ScaleX;
                transform.ScaleY = ScaleY;
                processingForm.MainGrid.LayoutTransform = transform;
                processingForm.Progress.Value = 0;
                processingForm.Show();
                processingForm.Title = "Copying files: 0%";
                Worker_DoWork();
            }
        }
        private void UpdateLiveLogger(object? sender, EventArgs e)
        {
            WriteLineBulk(logBuffer.ToArray());
            logBuffer.Clear();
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

                presetData.UnsortedFilesPath = Encoding.UTF8.GetBytes(CopyPathTextBox.Text);

                presetData.DestinationPath = Encoding.UTF8.GetBytes(DestinationPathTextBox.Text);

                presetData.DontCreateEmpties = (bool)dontCreateEmptiesBool.IsChecked;
                presetData.RenameFileIfDuplicate = (bool)renameIfDuplicateFound.IsChecked;

                if (Enum.TryParse(metadataTypeDropdown.Text, true, out MetadataSortType sortType))
                    presetData.sortType = sortType;
                else
                {
                    System.Windows.Forms.MessageBox.Show("Failed enumerating setting \"metadata type\". Check that it's not empty.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                presetData.CreateLogFile = (bool)createLogFileBool.IsChecked;
                presetData.CreateLogViewer = (bool)liveLoggingBool.IsChecked;

                presetData.UseImageMetadata = (bool)recieveImageMetadata.IsChecked;
                presetData.SortBlurryImages = (bool)sortByVarianceOfLaplacia.IsChecked;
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

                presetData.MaxThreads = threadCount;

                preset.presetData = presetData;
                preset.RefreshData();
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

        private void SavePresetsFromMemoryToDisk_READERVERSION_1_0_0_0(object sender, RoutedEventArgs e)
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

                WriteLineGeneralToLogger("Converting to bytes...", ref logger);
                List<byte> bytes = new List<byte>();
                bytes.AddRange(Binary.ConvertValueToBytes(allPresets.Count,App.presetReaderEndianness));
                foreach(SettingsPreset preset in allPresets)
                {
                    bytes.AddRange(preset.ToByteArray(App.presetReaderEndianness));
                }

                WriteLineGeneralToLogger("Adding data to dataset...", ref logger);
                data.AddSection(App.presetsSection, bytes.ToArray(), true);
                data.RefreshRVAs();
                data.RefreshSizes();
                data.WriteToDisk(App.presetFileLocation, App.presetReaderEndianness);

                WriteLineGeneralToLogger("Finished with code 0 (0x0)", ref logger);
                System.Windows.Forms.MessageBox.Show("Saved presets to disk successfuly!", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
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

        private void maximumThreads_TextChanged(object sender, TextChangedEventArgs e)
        {
            System.Windows.Controls.TextBox tb = (System.Windows.Controls.TextBox)sender;
            if (int.TryParse(tb.Text, out int result))
                threadCount = result;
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

        private void ClosingHandler(object sender, CancelEventArgs e)
        {
            if (workerBusy)
            {
                if (System.Windows.Forms.MessageBox.Show("Are you sure you want to close the application while it's running?", "Question", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
                    == System.Windows.Forms.DialogResult.No)
                {
                    e.Cancel = true;
                }
            }
        }

        private void HideShowAdvancedSettings(object sender, RoutedEventArgs e)
        {
            if(Debug_TabItem.Visibility == Visibility.Visible)
            {
                Debug_TabItem.Visibility = Visibility.Collapsed;
            } else
            {
                Debug_TabItem.Visibility = Visibility.Visible;
            }

        }

        private void ClearCache_Click(object sender, RoutedEventArgs e)
        {
            App.ClearCache();
        }
    }
}