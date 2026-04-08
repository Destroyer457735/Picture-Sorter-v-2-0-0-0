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
    /// Interaction logic for ProgressBar.xaml
    /// </summary>
    public partial class ProgressBar : Window
    {
        public static bool isClosable = false;
        public ProgressBar()
        {
            InitializeComponent();
        }
        private void WindowCloseHandler(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!isClosable)
            {
                e.Cancel = true;
            }
        }
    }
}
