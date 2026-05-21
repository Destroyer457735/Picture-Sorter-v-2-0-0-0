using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Picture_Sorter_v_2_0_0_0
{
    /// <summary>
    /// Interaction logic for LiveLogger.xaml
    /// </summary>


    public partial class LiveLogger : Window
    {
        #region LabelProperty
        public string Text
        {
            get { return (string)String.Join(String.Empty, MainText.Inlines.Select(line => line.ContentStart.GetTextInRun(LogicalDirection.Forward))); }
            set { SetValue(TextProperty, value); }
        }

        // Using a DependencyProperty as the backing store for Label.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register("Text", typeof(string), typeof(LiveLogger), new PropertyMetadata(String.Empty));
        #endregion

        public LiveLogger()
        {
            InitializeComponent();
        }
        public void WriteLine(string text, Brush? brush = null)
        {
            if(brush == null)
            {
                brush = Brushes.White;
            }
            var run = new Run(Text == String.Empty ? text : "\n" + text) { Foreground = brush };
            MainText.Inlines.Add(run);
        }
        public void ClearConsole()
        {
            MainText.Inlines.Clear();
        }

        private bool AutoScroll = true;

        private void MainScrollViewer_ScrollChanged(Object sender, ScrollChangedEventArgs e)
        {
            // User scroll event : set or unset auto-scroll mode
            if (e.ExtentHeightChange == 0)
            {   // Content unchanged : user scroll event
                if (MainScrollViewer.VerticalOffset == MainScrollViewer.ScrollableHeight)
                {   // Scroll bar is in bottom
                    // Set auto-scroll mode
                    AutoScroll = true;
                }
                else
                {   // Scroll bar isn't in bottom
                    // Unset auto-scroll mode
                    AutoScroll = false;
                }
            }

            // Content scroll event : auto-scroll eventually
            if (AutoScroll && e.ExtentHeightChange != 0)
            {   // Content changed and auto-scroll mode set
                // Autoscroll
                MainScrollViewer.ScrollToVerticalOffset(MainScrollViewer.ExtentHeight);
            }
        }
        private void WindowCloseHandler(object sender, System.ComponentModel.CancelEventArgs e)
        {
            Hide();
            e.Cancel = true;
        }
    }
}
