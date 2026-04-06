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
using MahApps.Metro.Controls;
using MahApps.Metro.Controls.Dialogs;
using DataView.ViewModel;
using System.ComponentModel;

namespace DataView.Views
{
    /// <summary>
    /// ControlWindow.xaml 的交互逻辑
    /// </summary>
    public partial class ControlWindow : MetroWindow
    {
        private MainViewModel mvm;

        public ControlWindow()
        {
            InitializeComponent();
            mvm = MainViewModel.GetInstance();
            this.DataContext = mvm;
            mvm.PropertyChanged += Mvm_PropertyChanged;
        }

        private void Mvm_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "CurrentSelectPack")
            {
                ControlListView.Items.Refresh();
            }
        }

        private void MetroWindow_Closed(object sender, EventArgs e)
        {
            mvm.PropertyChanged -= Mvm_PropertyChanged;
            MainWindow.cw = null;
        }
    }
}
