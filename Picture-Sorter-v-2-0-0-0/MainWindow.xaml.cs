using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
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
using CommunityToolkit;
using CommunityToolkit.Mvvm.Input;
using DebugLogger;
using ImageMagick;
using Microsoft.VisualBasic.Logging;
using Microsoft.WindowsAPICodePack.Dialogs;
using OpenCvSharp;
using Prism;
using Prism.Commands;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
/*
TODO:
    Create option to get image type from magic number instead of extension.
    Create option to get date from file name.
    Add more icons to buttons.
    Create live log viewer.
    Create option to rename file if duplicate is found.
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
        private void Worker_DoWork(object sender, DoWorkEventArgs e)
        {
            try
            {
                log.WriteLine("===================================NEW SORT INITALIZED===================================");
                string copyPathTextBoxText="";
                string destinationPathTextBoxText = "";
                string metadataType = "";
                bool sortByVarainceOfLaplaciaChecked = false;
                bool dontCreateEmptiesChecked = false;

                this.Dispatcher.Invoke(() =>
                {
                    copyPathTextBoxText = CopyPathTextBox.Text;
                    destinationPathTextBoxText = DestinationPathTextBox.Text;
                    metadataType = metadataTypeDropdown.Text;
                    sortByVarainceOfLaplaciaChecked = sortByVarianceOfLaplacia.IsChecked == null?false:(bool)sortByVarianceOfLaplacia.IsChecked;
                    dontCreateEmptiesChecked = dontCreateEmptiesBool.IsChecked == null ? false : (bool)dontCreateEmptiesBool.IsChecked;
                });

                if (copyPathTextBoxText == "" || copyPathTextBoxText == null)
                {
                    log.WriteLine("Error : Copy path was empty. Ending.");
                    emptyCopyPath = true;
                    return;
                }
                if (destinationPathTextBoxText == "" || destinationPathTextBoxText == null)
                {
                    log.WriteLine("Error : Destination path was empty. Ending.");
                    emptyPastePath = true;
                    return;
                }
                if (metadataType == "")
                {
                    log.WriteLine("Error : Metadata type was not selected. Ending.");
                    emptyMetadataType = true;
                    return;
                }
                log.WriteLine("-----------------Sorting Files Into Seperate Years-----------------");
                //Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
                string[] filePaths = Directory.GetFiles(copyPathTextBoxText);
                List<List<string>> currentFilePaths = new List<List<string>>();
                List<int> foundYears = new List<int>();
                int currentYear;
                string[] absoluteCurrentFilePaths;
                double progress = 0;
                log.WriteLine("Finding all files from copy path...");
                for (int i = 0; i < filePaths.Length; i++)
                {
                    currentYear = metadataType == "Created" ? File.GetCreationTime(filePaths[i]).Year : metadataType == "Modified" ? File.GetLastWriteTime(filePaths[i]).Year : throw new Exception("Metadata type was empty!");
                    if (!foundYears.Contains(currentYear))
                    {
                        log.WriteLine($"Found item with different year: {currentYear} File name: {filePaths[i]}");
                        currentFilePaths.Add(new List<string> { filePaths[i] });
                        foundYears.Add(currentYear);
                    }
                    else
                    {
                        log.WriteLine($"Current year: {currentYear} File name: {filePaths[i]}");
                        currentFilePaths[foundYears.IndexOf(currentYear)].Add(filePaths[i]);
                    }
                }
                log.WriteLine("-----------------Starting Main Loop-----------------");
                for (int c = 0; c < currentFilePaths.Count; c++)
                {
                    currentYear = foundYears[c];
                    PathListByMonth[] pathListsByMonth = new PathListByMonth[12];
                    absoluteCurrentFilePaths = currentFilePaths[c].ToArray();
                    log.WriteLine($"-----------------Sorting Files of Year: {currentYear} Into Months-----------------");
                    for (int i = 0; i < pathListsByMonth.Length; i++)
                    {
                        log.WriteLine("Month: " + months[i].name);
                        pathListsByMonth[i].paths = new List<string>();
                        for (int k = 0; k < absoluteCurrentFilePaths.Length; k++)
                        {
                            //log.WriteLine(k);
                            if ((metadataType == "Created" ? File.GetCreationTime(absoluteCurrentFilePaths[k]).Month : metadataType == "Modified" ? File.GetLastWriteTime(absoluteCurrentFilePaths[k]).Month : throw new Exception("Metadata type was empty!")) == months[i].number)
                            {
                                log.WriteLine("File Path: " + absoluteCurrentFilePaths[k]);
                                log.WriteLine("File Name: " + System.IO.Path.GetFileName(absoluteCurrentFilePaths[k]));
                                pathListsByMonth[i].paths.Add(absoluteCurrentFilePaths[k]);
                            }
                        }
                        log.WriteLine("Computed Entries: " + pathListsByMonth[i].paths.Count);
                    }
                    log.WriteLine($"-----------------Begining Copy Phase-----------------");
                    log.WriteLine($"Sorting By Variance of the Laplacia: {sortByVarainceOfLaplaciaChecked}");
                    if (sortByVarainceOfLaplaciaChecked)
                    {
                        log.WriteLine($"Variance Threshold: {trueVarianceValue}");
                    }
                    int totalFilesThisYear = 0;
                    for (int i = 0; i < pathListsByMonth.Length; i++)
                    {
                        totalFilesThisYear += pathListsByMonth[i].paths.Count;
                    }

                    log.WriteLine($"Total files this cycle: {totalFilesThisYear.ToString()}");

                    for (int i = 0; i < months.Length; i++)
                    {
                        //log.WriteLine(pathListsByMonth[i].paths.Count.ToString());
                        if (dontCreateEmptiesChecked && pathListsByMonth[i].paths.Count == 0)
                        {
                            continue;
                        }
                        if (sortByVarainceOfLaplaciaChecked)
                        {
                            Directory.CreateDirectory(destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name + "/Clear/");
                            Directory.CreateDirectory(destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name + "/Blurry/");
                        }
                        else
                        {
                            Directory.CreateDirectory(destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name);
                        }

                        for (int k = 0; k < pathListsByMonth[i].paths.Count; k++)
                        {
                            log.WriteLine("_________FILE_________");
                            currentFileBeingCopied = System.IO.Path.GetFileName(pathListsByMonth[i].paths[k]);
                            currentFileBeingCopiedPath = copyPathTextBoxText + "\\";
                            currentWorkingDirectory = destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name + "\\";
                            string from = copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k]);
                            log.WriteLine($"Copying From: {from}");
                            log.WriteLine(File.Exists(from) ? "The specified file exists." : "The specified file doesn't exist!");
                            bool isImage = imageExtensions.Any(s => s.Equals(System.IO.Path.GetExtension(from), StringComparison.OrdinalIgnoreCase));
                            bool isUnsupportedImage = unsuportedImageExtensions.Any(s => s.Equals(System.IO.Path.GetExtension(from), StringComparison.OrdinalIgnoreCase));
                            bool isBlurry = false;
                            if (sortByVarainceOfLaplaciaChecked)
                            {
                                if (isImage)
                                {
                                    try
                                    {
                                        log.WriteLine("File is Cv2 supported");
                                        Mat img = Cv2.ImRead(from, ImreadModes.Color);
                                        double variance = Variance(img);
                                        log.WriteLine("Variance of Laplacian: " + variance.ToString());
                                        if (variance < trueVarianceValue)
                                            isBlurry = true;
                                        else
                                            isBlurry = false;
                                    } catch (Exception exception)
                                    {
                                        isImage = false;
                                        log.WriteLine("Failed to process image! Setting \"isImage\" and \"isUnsupportedImage\" to false.");
                                        log.WriteLine("Error: ");
                                        log.WriteLine(exception.ToString());
                                    }
                                }
                                else if (isUnsupportedImage)
                                {
                                    try 
                                    {
                                        log.WriteLine("File is Cv2 Unsupported. Converting to byte array...");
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
                                        log.WriteLine("Converted Succesfuly");
                                        Mat img = Cv2.ImDecode(finalized, ImreadModes.Color);
                                        //Cv2.ImShow(currentFileBeingCopied, img);
                                        //System.Windows.MessageBox.Show("Continue?");
                                        double variance = Variance(img);
                                        log.WriteLine("Variance of Laplacian: " + variance.ToString());
                                        if (variance < trueVarianceValue)
                                            isBlurry = true;
                                        else
                                            isBlurry = false;
                                        }
                                    catch (Exception exception)
                                    {
                                        isImage = false;
                                        log.WriteLine("Failed to process image! Setting \"isImage\" and \"isUnsupportedImage\" to false.");
                                        log.WriteLine("Error: ");
                                        log.WriteLine(exception.ToString());
                                    }
                                } else
                                {
                                    log.WriteLine("File is not an image");
                                }
                            }
                            else
                            {
                                isBlurry = false;
                            }
                            string to = destinationPathTextBoxText + "\\" + currentYear.ToString() + "\\" + months[i].name + "\\" + (sortByVarainceOfLaplaciaChecked ? (isImage | isUnsupportedImage ? (isBlurry ? "Blurry/" : "Clear/") : "") : "") + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k]);
                            if (!File.Exists(to))
                            {
                                log.WriteLine($"Copying To: {to}");
                                log.WriteLine($"Copy Size: {new System.IO.FileInfo(from).Length}");
                                File.Copy(from, to);
                                log.WriteLine($"Copy Finished. Setting Metadata.");
                                File.SetLastWriteTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k])));
                                File.SetCreationTime(to, File.GetLastWriteTime(copyPathTextBoxText + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k])));
                                log.WriteLine($"Metadata Set");
                            }
                            else
                            {
                                log.WriteLine("Conflicting File Found: " + destinationPathTextBoxText + "\\" + months[i].name + "\\" + System.IO.Path.GetFileName(pathListsByMonth[i].paths[k]));
                                foundConflictingDestinationPath = true;
                            }
                            progress += ((double)100.0 / filePaths.Length);
                            log.WriteLine("True Progress: " + progress.ToString());
                            log.WriteLine("Rounded Progress: " + ((int)Math.Ceiling(progress) <= 100 ? (int)Math.Ceiling(progress) : 100));
                            worker.ReportProgress((int)Math.Ceiling(progress) <= 100 ? (int)Math.Ceiling(progress) : 100);
                            log.WriteLine("_________FILE_END_________");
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
                log.WriteLine(error.ToString());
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
            log.WriteLine("===================================SORT END===================================");
            log.WriteLine($"Elapsed Time: {mainStopwatch.Elapsed}");
            if (foundConflictingDestinationPath)
            {
                log.WriteLine("Status: Conflicting File(s) Found");
                //statusMainLabel.Text = "Conflicting File(s) Found";
                System.Windows.Forms.MessageBox.Show("Found file(s) that already exist or are named the same.\nMake sure all files have been copied. If not then delete the copied file(s). Rename the main files. Then, try again.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (errored)
            {
                log.WriteLine("Status: Failed");
                //statusMainLabel.Text = "Failed";
                string path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + "/PictureSorter/" + $"logs/{DateTime.Now.ToString("yyyyMMddHHmmss")}.log";
                log.WriteToDisk(path);
                System.Windows.Forms.MessageBox.Show($"A fatal error has occured! A log file has been created at: {path}\nStack trace:\n{exception.ToString()}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else if (emptyCopyPath)
            {
                log.WriteLine("Status: Empty Copy Path");
                //statusMainLabel.Text = "Empty Copy Path";
                System.Windows.Forms.MessageBox.Show("Please enter a copy path.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else if (emptyPastePath)
            {
                //statusMainLabel.Text = "Empty Destination Path";
                log.WriteLine("Status: Empty Destination Path");
                System.Windows.Forms.MessageBox.Show("Please enter a destination path.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                //statusMainLabel.Text = "Success";
                log.WriteLine("Status: Success");
                System.Windows.Forms.MessageBox.Show("The process has finished successfuly!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            if ((bool)createLogFileBool.IsChecked && !errored)
            {
                //statusMainLabel.Text = "Writing Log File To Disk...";
                string path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + "/PictureSorter/" + $"logs/{DateTime.Now.ToString("yyyyMMddHHmmss")}.log";
                log.WriteToDisk(path);
            }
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
    }
}