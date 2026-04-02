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
using System.Windows.Navigation;
using System.Windows.Shapes;
using MahApps.Metro.Controls;
using MahApps.Metro.Controls.Dialogs;
using DataView.ViewModel;
using DataView.Views;
using System.IO.Ports;
using DataView.DataModel;
using DataView.Common;
using System.Collections.Specialized;

namespace DataView
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : MetroWindow
    {
        private MainViewModel mvm = MainViewModel.GetInstance();
        /// <summary>
        /// 通信记录窗体
        /// </summary>
        public static FrameRecordDialog frd;
        public static ControlWindow cw;
        /// <summary>
        /// 通信记录窗体
        /// </summary>
        public static RealTimeRecordDialog Rtd;

        public MainWindow()
        {
            InitializeComponent();
            DataContext = mvm;
            if (Height > System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Height || Width > System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Width)
            {
                WindowState = WindowState.Maximized;
                this.MaxWidth = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Width;
                this.MaxHeight = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Height;
            }
            mvm._dialogCoordinator = DialogCoordinator.Instance;
            var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;

            this.Title += string.Format("V{0}.{1}.{2}.{3}", version.Major, version.Minor, version.Build, version.Revision);
        }

        private void MetroWindow_Loaded(object sender, RoutedEventArgs e)
        {
            ComboBox_DropDownOpened(this, null);
            addressComboBox.SelectedIndex = mvm.GetFirstPackIndex() - 1;
            // 保持主窗口 DataContext 为 MainViewModel，不切换
            RealtimeRecordGrid.ItemsSource = mvm.RecordFrameList;
            mvm.RecordFrameList.CollectionChanged += RecordFrameList_CollectionChanged;
        }

        private void ComboBox_DropDownOpened(object sender, EventArgs e)
        {
            string[] ports = SerialPort.GetPortNames();
            if (ports.Length > 0)
            {
                if (ports.Contains(mvm.PortName))
                {
                    portCombox.SelectedItem = mvm.PortName;
                }
                else
                {
                    portCombox.SelectedIndex = 0;
                }
                portCombox.ItemsSource = ports;
            }
            else
            {
                mvm.CommPortSelected = false;
            }

        }

        private void BtnPortSetting_Click(object sender, RoutedEventArgs e)
        {
            mvm.OperatePort(false);
            SerialPortWindow spw = new SerialPortWindow(mvm.MainSerialPort)
            {
                Owner = this
            };
            spw.ShowDialog();
            mvm.PortName = mvm.MainSerialPort.PortName;
            mvm.IsStartPort = mvm.MainSerialPort.IsOpen;
        }

        private void MetroWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            mvm.OperatePort(false);
        }

        private void MetroWindow_Closed(object sender, EventArgs e)
        {
            mvm.RecordFrameList.CollectionChanged -= RecordFrameList_CollectionChanged;
            Application.Current.Shutdown();
        }

        private void AddressComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // 不再改 MainGrid.DataContext，保持主窗口 DataContext 为 MainViewModel
            // 这样所有绑定都基于同一个上下文，避免混乱
        }

        private void RecordFrameList_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add && RealtimeRecordGrid.Items.Count > 0)
            {
                RealtimeRecordGrid.ScrollIntoView(RealtimeRecordGrid.Items[RealtimeRecordGrid.Items.Count - 1]);
            }
        }

        private void addressComboBox_DropDownClosed(object sender, EventArgs e)
        {
            if (mvm.CurrentSelectPack == null)
            {
                //没有勾选则自动勾选pack01
                mvm.PackDataModelList[0].IsParallel = true;
            }
            var item = (PackDataModel)addressComboBox.SelectedItem;
            //如果更改并机勾选,则重新根据情况选择显示的Pack
            if (item == null || !(bool)item.IsParallel)
            {
                addressComboBox.SelectedIndex = mvm.GetNextOnlinePackIndex(0) - 1;
            }
        }

        #region 打开报文窗体命令
        /// <summary>
        /// 停止连接命令
        /// </summary>
        public ICommand OpenFrameDialogCommand => new DelegateCommand(_ =>
        {
            if (frd != null)
            {
                frd.WindowState = WindowState.Normal;
                frd.Activate();
            }
            else
            {
                frd = new FrameRecordDialog() { Owner = this };
                frd.Show();
            }

        }, _ =>
        {
            return true;
        });
        #endregion

        #region 打开实时记录窗体命令
        /// <summary>
        /// 停止连接命令
        /// </summary>
        public ICommand OpenRealTimeDialogCommand => new DelegateCommand(_ =>
        {
            if (Rtd != null)
            {
                Rtd.WindowState = WindowState.Normal;
                Rtd.Activate();
            }
            else
            {
                Rtd = new RealTimeRecordDialog() { Owner = this };
                Rtd.Show();
            }

        }, _ =>
        {
            return true;
        });
        #endregion

        private void btnControl_Click(object sender, RoutedEventArgs e)
        {
            if (cw != null)
            {
                cw.WindowState = WindowState.Normal;
                cw.Activate();
            }
            else
            {
                cw = new ControlWindow() { Owner = this };
                cw.Show();
            }
        }
    }
}
