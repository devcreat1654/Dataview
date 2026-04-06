using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DataView.Common;
using DataView.DataModel;
using System.Windows.Input;
using System.Collections.ObjectModel;
using System.IO.Ports;
using MahApps.Metro.Controls.Dialogs;
using System.Threading;
using System.ComponentModel;
using System.Windows.Threading;
using System.IO;
using System.Data;
using System.Windows;
using DataView.DataBLL;

namespace DataView.ViewModel
{
    class MainViewModel : ViewModelBase
    {
        // <summary>
        /// 获取APP唯一MainViewModel实例
        /// </summary>
        private static MainViewModel mainViewModel;
        private static readonly object locker = new object();

        public static MainViewModel GetInstance()
        {
            if (mainViewModel == null)
            {
                lock (locker)
                {
                    if (mainViewModel == null)
                    {
                        mainViewModel = new MainViewModel();
                    }
                    return mainViewModel;
                }
            }
            return mainViewModel;
        }

        public MainViewModel()
        {
            backgroundWorker = new BackgroundWorker();
            backgroundWorker.DoWork += BackgroundWorker_DoWork;
            backgroundWorker.RunWorkerCompleted += BackgroundWorker_RunWorkerCompleted;
            backgroundWorker.WorkerSupportsCancellation = true;

            freshDelayTimer = new DispatcherTimer();
            freshDelayTimer.Tick += new EventHandler(freshDelayTimer_Tick);

            TotalPackNum = Properties.Settings.Default.TotalPackNum;
            //将上次并机情况赋值
            uint _flag = Properties.Settings.Default.PacksFlag;
            _flag = _flag == 0 ? 1 : _flag;
            for (int i = 0; i < PackDataModelList.Count; i++)
            {
                PackDataModelList[i].IsParallel = (0 != (_flag & (1 << i)));
            }
            var log = string.Empty;

            log = MdbDataLoad.ProtocolFileLoadMain(AppDomain.CurrentDomain.BaseDirectory + "ProtocolDefine.mdb", PackDataModelList);

            if (!string.IsNullOrEmpty(log))
            {
                ProtocolLoaded = false;
                MessageBox.Show("加载失败!" + log, "提示", MessageBoxButton.OK, MessageBoxImage.Error);
                Application.Current.Shutdown();
            }
            else
            {
                ProtocolLoaded = true;
            }
            CurCommPackIndex = GetFirstPackIndex();
            //初始超时时间
            MainSerialPort.ReadTimeout = Properties.Settings.Default.CommOverTime;
        }

        #region 基本操作
        /// <summary>
        /// 定义一个后台运行Worker
        /// </summary>
        public BackgroundWorker backgroundWorker = new BackgroundWorker();

        /// <summary>
        /// 定义一个串行端口资源
        /// </summary>
        public SerialPort MainSerialPort = new SerialPort();

        /// <summary>
        /// Dialog容器
        /// </summary>
        public IDialogCoordinator _dialogCoordinator;

        /// <summary>
        /// 定义一个刷新遥测遥信信息的定时器
        /// </summary>
        public DispatcherTimer freshDelayTimer;

        private bool isStartPort = false;
        /// <summary>
        /// 是否开启串口
        /// </summary>
        public bool IsStartPort
        {
            get { return isStartPort; }
            set
            {
                SetProperty(ref isStartPort, value, "IsStartPort");
            }
        }

        private string portName = Properties.Settings.Default.PortName;
        /// <summary>
        /// 串口名称
        /// </summary>
        public string PortName
        {
            get { return portName; }
            set
            {
                CommPortSelected = true;
                SetProperty(ref portName, value, "PortName");
            }
        }

        private bool isStartCycleRead = false;
        /// <summary>
        /// 是否开始循环读取
        /// </summary>
        public bool IsStartCycleRead
        {
            get { return isStartCycleRead; }
            set
            {
                SetProperty(ref isStartCycleRead, value, "IsStartCycleRead");
            }
        }

        private bool protocolLoaded = false;
        /// <summary>
        /// 加载协议成功标识,true代表加载成功,false代表加载失败
        /// </summary>
        public bool ProtocolLoaded
        {
            get { return protocolLoaded; }
            set
            {
                protocolLoaded = value;
                OnPropertyChanged(new PropertyChangedEventArgs("ProtocolLoaded"));
            }
        }

        private bool isRefreshControlData = true;
        /// <summary>
        /// 是否同步更新控制数据
        /// </summary>
        public bool IsRefreshControlData
        {
            get { return isRefreshControlData; }
            set
            {
                isRefreshControlData = value;
                OnPropertyChanged(new PropertyChangedEventArgs("IsRefreshControlData"));
            }
        }

        private bool isAiringControl = false;
        /// <summary>
        /// 是否广播控制数据
        /// </summary>
        public bool IsAiringControl
        {
            get { return isAiringControl; }
            set
            {
                isAiringControl = value;
                OnPropertyChanged(new PropertyChangedEventArgs("IsAiringControl"));
            }
        }

        private bool digitReocrding;
        /// <summary>
        /// 实时数据记录启动标识
        /// </summary>
        public bool DigitReocrding
        {
            get { return digitReocrding; }
            set
            {
                digitReocrding = value;
                OnPropertyChanged(new PropertyChangedEventArgs("DigitReocrding"));
            }
        }

        private bool commPortSelected = false;
        /// <summary>
        /// 端口可用标识,true代表有可用端口,false代表无可用端口
        /// </summary>
        public bool CommPortSelected
        {
            get { return commPortSelected; }
            set
            {
                commPortSelected = value;
                OnPropertyChanged(new PropertyChangedEventArgs("CommPortSelected"));
            }
        }

        /// <summary>
        /// 滚动列表动作
        /// </summary>
        public Action<string> ScrollAction = null;

        /// <summary>
        /// 通信状况记录链表
        /// </summary>
        public ObservableCollection<CommunicationRecord> RecordFrameList = new ObservableCollection<CommunicationRecord>();
        /// <summary>
        /// 当前遥测遥信通信的Pack号
        /// </summary>
        public Byte CurCommPackIndex = 0x01;
        /// <summary>
        /// 消息体队列
        /// </summary>
        private Queue<RTUDataFrame> commReqQueue = new Queue<RTUDataFrame>();

        private bool logFrameEnable = true;
        /// <summary>
        /// 通讯记录打开标识,true代表开启,false代表关闭
        /// </summary>
        public bool LogFrameEnable
        {
            get { return logFrameEnable; }
            set
            {
                SetProperty(ref logFrameEnable, value, "LogFrameEnable");
            }
        }

        private string digitRecordSyncFileName = string.Empty;
        /// <summary>
        /// 实时记录的文件保存名
        /// </summary>
        public string DigitRecordSyncFileName
        {
            get { return digitRecordSyncFileName; }
            set
            {
                digitRecordSyncFileName = value;
                OnPropertyChanged(new PropertyChangedEventArgs("DigitRecordSyncFileName"));
            }
        }

        private string awakenTimeData = string.Empty;
        /// <summary>
        /// 唤醒周期
        /// </summary>
        public string AwakenTimeData
        {
            get { return awakenTimeData; }
            set
            {
                awakenTimeData = value;
                OnPropertyChanged(new PropertyChangedEventArgs("AwakenTimeData"));
            }
        }

        /// <summary>
        /// 开启串口设备命令
        /// </summary>
        /// <summary>
        /// 手动下发：从站地址
        /// </summary>
        public string ManualSlaveAddress { get; set; } = "1";

        /// <summary>
        /// 手动下发：功能码（06/10）
        /// </summary>
        public string ManualFunctionCode { get; set; } = "06";

        /// <summary>
        /// 手动下发：起始地址
        /// </summary>
        public string ManualStartAddress { get; set; } = "0";

        /// <summary>
        /// 手动下发：值（06=单值，10=逗号分隔多值）
        /// </summary>
        public string ManualWriteValues { get; set; } = "0";

        public ICommand ManualWriteCommand => new DelegateCommand(obj =>
        {
            try
            {
                if (!byte.TryParse(ManualSlaveAddress, out var slave))
                {
                    MessageBox.Show("从站地址格式错误", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (!ushort.TryParse(ManualStartAddress, out var address))
                {
                    MessageBox.Show("起始地址格式错误", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var code = (ManualFunctionCode ?? string.Empty).Trim().ToUpper();
                if (code == "06")
                {
                    if (!ushort.TryParse((ManualWriteValues ?? string.Empty).Trim(), out var value))
                    {
                        MessageBox.Show("06 功能码只支持单个十进制数值", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    var frame = new RTUDataFrame(slave, RTUCommandClass.WriteSingleRegister, address, value);
                    frame.Comment = $"手动下发 单寄存器 Addr={address}, Value={value}(通道#{slave})";
                    FramesEnterQueue(frame);
                }
                else if (code == "10")
                {
                    var parts = (ManualWriteValues ?? string.Empty)
                        .Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(_ => _.Trim()).Where(_ => _.Length > 0).ToList();
                    if (parts.Count == 0)
                    {
                        MessageBox.Show("10 功能码请输入一个或多个数值（逗号分隔）", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    var paraArray = new List<SendParaInfo>();
                    foreach (var part in parts)
                    {
                        if (!ushort.TryParse(part, out var v))
                        {
                            MessageBox.Show($"数值格式错误: {part}", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                        paraArray.Add(new SendParaInfo { Value = v, ByteNum = 2 });
                    }

                    var frame = new RTUDataFrame(slave, RTUCommandClass.WriteCommand, address, (ushort)paraArray.Count, paraArray.ToArray());
                    frame.Comment = $"手动下发 多寄存器 Addr={address}, Count={paraArray.Count}(通道#{slave})";
                    FramesEnterQueue(frame);
                }
                else
                {
                    MessageBox.Show("当前仅支持功能码 06 / 10", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        });

        public ICommand ManualHexWriteCommand => new DelegateCommand(obj =>
        {
            try
            {
                if (!TryBuildFrameFromHex(ManualHexFrame, out var frame, out var err))
                {
                    MessageBox.Show(err, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                frame.Comment = "手动下发 HEX原始帧";
                FramesEnterQueue(frame);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        });

        /// <summary>
        /// HEX原始帧（示例：01 06 00 00 01 F4）
        /// </summary>
        public string ManualHexFrame { get; set; } = "01 06 00 00 00 01";

        private bool TryBuildFrameFromHex(string hexText, out RTUDataFrame frame, out string err)
        {
            frame = null;
            err = string.Empty;

            var txt = (hexText ?? string.Empty).Trim();
            if (txt.Length == 0)
            {
                err = "请输入HEX帧";
                return false;
            }

            var parts = txt.Split(new[] { ' ', ',', '，', '-' }, StringSplitOptions.RemoveEmptyEntries);
            var bytes = new List<byte>();
            foreach (var p in parts)
            {
                try
                {
                    bytes.Add(Convert.ToByte(p, 16));
                }
                catch
                {
                    err = $"HEX格式错误: {p}";
                    return false;
                }
            }

            if (bytes.Count < 6)
            {
                err = "HEX帧长度不足，至少应包含地址、功能码、地址/数量字段";
                return false;
            }

            var slave = bytes[0];
            var cmd = bytes[1];
            var start = (ushort)((bytes[2] << 8) + bytes[3]);

            if (cmd == RTUCommandClass.WriteSingleRegister)
            {
                var value = (ushort)((bytes[4] << 8) + bytes[5]);
                frame = new RTUDataFrame(slave, cmd, start, value);
                return true;
            }

            if (cmd == RTUCommandClass.WriteCommand)
            {
                if (bytes.Count < 7)
                {
                    err = "10帧长度不足";
                    return false;
                }
                var qty = (ushort)((bytes[4] << 8) + bytes[5]);
                var byteCount = bytes[6];
                if (bytes.Count < 7 + byteCount)
                {
                    err = "10帧数据段长度不足";
                    return false;
                }
                if (byteCount % 2 != 0)
                {
                    err = "10帧字节数必须为偶数";
                    return false;
                }

                var paraArray = new List<SendParaInfo>();
                for (int i = 0; i < byteCount; i += 2)
                {
                    var v = (ushort)((bytes[7 + i] << 8) + bytes[7 + i + 1]);
                    paraArray.Add(new SendParaInfo { Value = v, ByteNum = 2 });
                }
                if (qty != paraArray.Count)
                {
                    err = "10帧数量字段与数据个数不一致";
                    return false;
                }

                frame = new RTUDataFrame(slave, cmd, start, qty, paraArray.ToArray());
                return true;
            }

            if (cmd == RTUCommandClass.ReadHoldingCommand || cmd == RTUCommandClass.ReadCommand || cmd == RTUCommandClass.ReadCoilStatus)
            {
                var ask = (ushort)((bytes[4] << 8) + bytes[5]);
                frame = new RTUDataFrame(slave, cmd, start, ask);
                return true;
            }

            err = "当前HEX模式仅支持 01/03/04/06/10";
            return false;
        }

        public ICommand OperatePortCommand => new DelegateCommand(obj => OperatePort((bool)obj));
        public bool OperatePort(bool actionSign)
        {
            if (actionSign)
            {
                if (MainSerialPort.IsOpen)
                {
                    return true;
                }
                //打开
                try
                {
                    MainSerialPort.PortName = PortName;
                    MainSerialPort.Open();

                    return true;
                }
                catch (Exception ex)
                {
                    Log4Helper.Error(GetType(), "打开串口异常!", ex);
                    return false;
                }
                finally
                {
                    IsStartPort = MainSerialPort.IsOpen;
                    if (!IsStartPort)
                    {
                        _dialogCoordinator.ShowMessageAsync(this, "打开串口失败", "请检查连接!");
                    }
                }
            }
            else
            {
                //关闭
                MainSerialPort.Close();
                IsStartPort = MainSerialPort.IsOpen;
                return true;
            }
        }


        public ICommand ControlCommand => new DelegateCommand(key =>
        {
            try
            {
                var ctrl = currentSelectPack.ControlList.Find(_ => _.VarSqlKey == key.ToString());
                if (ctrl != null)
                {
                    RTUDataFrame newFrame;
                    SendParaInfo para;
                    var packIndex = IsAiringControl ? (byte)0x00 : CurCommPackIndex;
                    var adrStr = IsAiringControl ? "(广播)" : string.Format("(Pack#{0})", packIndex);
                    switch (ctrl.VarUnit)
                    {
                        case "OnOff":
                            para = new SendParaInfo { Value = ctrl.VarDataValue > 0x00 ? 0x0000 : 0x55AA, ByteNum = 2 };
                            newFrame = new RTUDataFrame(packIndex, RTUCommandClass.WriteCommand, ctrl.RTUAddress, 0x01, para);
                            newFrame.Comment = string.Format("设置{0} 值为{1}{2}", ctrl.VarName, ctrl.VarDataValue, adrStr);
                            FramesEnterQueue(newFrame);
                            break;
                        case "Digital":
                            para = new SendParaInfo { Value = Convert.ToInt16(ctrl.VarDataValue), ByteNum = 2 };
                            newFrame = new RTUDataFrame(packIndex, RTUCommandClass.WriteCommand, ctrl.RTUAddress, 0x01, para);
                            newFrame.Comment = string.Format("设置{0} 值为{1}{2}", ctrl.VarName, ctrl.VarDataValue, adrStr);
                            FramesEnterQueue(newFrame);
                            break;
                        case "DateTime":
                            var dateTime = Convert.ToDateTime(ctrl.VarDataValueStr);
                            var paraArray = new List<SendParaInfo> { };
                            paraArray.Add(new SendParaInfo { ByteNum = 2, Value = dateTime.Year < 2000 ? 21 : dateTime.Year - 2000 });
                            paraArray.Add(new SendParaInfo { ByteNum = 2, Value = dateTime.Month });
                            paraArray.Add(new SendParaInfo { ByteNum = 2, Value = dateTime.Day });
                            paraArray.Add(new SendParaInfo { ByteNum = 2, Value = dateTime.Hour });
                            paraArray.Add(new SendParaInfo { ByteNum = 2, Value = dateTime.Minute });
                            if (ctrl.VarByteNum >= 12)
                            {
                                paraArray.Add(new SendParaInfo { ByteNum = 2, Value = dateTime.Second });
                            }
                            newFrame = new RTUDataFrame(packIndex, RTUCommandClass.WriteCommand, ctrl.RTUAddress, (ushort)paraArray.Count, paraArray.ToArray());
                            newFrame.Comment = string.Format("设置{0} 值为{1}{2}", ctrl.VarName, ctrl.VarDataValueStr, adrStr);
                            FramesEnterQueue(newFrame);
                            break;
                        default:
                            para = new SendParaInfo { Value = 0x55AA, ByteNum = 2 };
                            newFrame = new RTUDataFrame(packIndex, RTUCommandClass.WriteCommand, ctrl.RTUAddress, 0x01, para);
                            newFrame.Comment = string.Format("下发{0}命令{1}", ctrl.VarName, adrStr);
                            FramesEnterQueue(newFrame);
                            break;
                    }
                }

            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        });

        #endregion

        #region Pack 初始化      

        private ObservableCollection<PackDataModel> packItemsList;

        public ObservableCollection<PackDataModel> PackDataModelList
        {
            get
            {
                if (packItemsList == null)
                {
                    packItemsList = new ObservableCollection<PackDataModel>();
                    packItemsList.CollectionChanged += (sender, e) =>
                    {
                        if (e.OldItems != null)
                        {
                            foreach (PackDataModel pi in e.OldItems)
                            {
                                pi.PropertyChanged -= ItemPropertyChanged;
                            }
                        }

                        if (e.NewItems != null)
                        {
                            foreach (PackDataModel pi in e.NewItems)
                            {
                                pi.PropertyChanged += ItemPropertyChanged;
                            }
                        }
                    };
                }

                return packItemsList;
            }
            set
            {
                SetProperty(ref packItemsList, value, "PackDataModelList");
            }
        }

        private void ItemPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "IsParallel")
            {
                PackDataModel pi = sender as PackDataModel;

                if (pi != null)
                {
                    SetPacksFlag();
                }
            }
        }

        public void SetPacksFlag()
        {
            uint flags = 0;
            for (int i = 0; i < PackDataModelList.Count; i++)
            {
                if (PackDataModelList[i].IsParallel)
                {
                    flags |= Convert.ToUInt32(1 << i);
                }
            }
            if (flags == 0)
            {
                PackDataModelList[0].IsParallel = true;
                Properties.Settings.Default.PacksFlag = 1;
            }
            else
            {
                Properties.Settings.Default.PacksFlag = flags;
            }
            TotalSelectCnt = PackDataModel.GetOnlineCnt(Properties.Settings.Default.PacksFlag);
            Properties.Settings.Default.Save();
        }

        private int totalPackNum = 1;
        /// <summary>
        /// 支持的总Pack数量
        /// </summary>
        public int TotalPackNum
        {
            get { return totalPackNum; }
            set
            {
                if (totalPackNum != value)
                {
                    if (PackDataModelList.Count > value)
                    {
                        for (int i = PackDataModelList.Count - 1; i >= value; i--)
                        {
                            PackDataModelList.RemoveAt(i);
                        }
                        SetPacksFlag();
                    }
                    else
                    {
                        for (int i = PackDataModelList.Count + 1; i <= value; i++)
                        {
                            PackDataModelList.Add(new PackDataModel("通道 #" + i.ToString().PadLeft(2, '0'), i));
                        }
                    }
                }
                Properties.Settings.Default.TotalPackNum = value;
                Properties.Settings.Default.Save();
                SetProperty(ref totalPackNum, value, "TotalPackNum");
            }
        }

        private int totalSelectCnt = 0x01;
        /// <summary>
        /// 当前勾选的Pack数量
        /// </summary>
        public int TotalSelectCnt
        {
            get { return totalSelectCnt; }
            set
            {
                SetProperty(ref totalSelectCnt, value, "TotalSelectCnt");
            }
        }

        /// <summary>
        /// 获取第一个Pack索引
        /// </summary>
        public byte GetFirstPackIndex()
        {
            byte index = 0;
            uint _flag = Properties.Settings.Default.PacksFlag;
            _flag = _flag == 0 ? 1 : _flag;
            while (true)
            {
                if (index > TotalPackNum)
                    index = 1;

                if (0 != (_flag & (1 << (index - 1))))
                    break;
                index++;
            }

            return index;
        }

        /// <summary>
        /// 获取下一个Pack索引
        /// </summary>
        public byte GetNextPackIndex(int curPackIndex)
        {
            byte index = (byte)curPackIndex;
            uint _flag = Properties.Settings.Default.PacksFlag;
            _flag = _flag == 0 ? 1 : _flag;
            while (true)
            {
                index++;
                if (index > TotalPackNum)
                {
                    index = 1;
                }
                if (0 != (_flag & (1 << (index - 1))))
                    break;
            }
            return index;
        }

        /// <summary>
        /// 获取下一个在线Pack索引
        /// </summary>
        public byte GetNextOnlinePackIndex(int curPackIndex)
        {
            uint flags = 0;
            for (int i = 0; i < TotalPackNum; i++)
            {
                if (PackDataModelList[i].IsOnline)
                {
                    flags |= Convert.ToUInt32(1 << i);
                }
            }
            //并无在线
            if (flags == 0)
            {
                flags = Properties.Settings.Default.PacksFlag;
                flags = flags == 0 ? 1 : flags;
            }
            while (true)
            {
                curPackIndex++;
                if (curPackIndex > TotalPackNum)
                {
                    curPackIndex = 1;
                }
                if (0 != (flags & (1 << (curPackIndex - 1))))
                    break;
            }
            return (byte)curPackIndex;
        }

        private PackDataModel currentSelectPack;
        /// <summary>
        /// 当前选择Pack
        /// </summary>
        public PackDataModel CurrentSelectPack
        {
            get { return currentSelectPack; }
            set
            {
                SetProperty(ref currentSelectPack, value, "CurrentSelectPack");
            }
        }

        #endregion

        #region 通信

        /// <summary>
        ///将要建立通信的消息体Push到发送队列
        /// </summary>
        private void FramesEnterQueue(params RTUDataFrame[] frameArray)
        {
            int index = 0;
            if (commReqQueue.Count == 0 && !backgroundWorker.IsBusy)
            {
                TxdRequestFrame(frameArray[0]);
                index++;
            }

            for (int i = index; i < frameArray.Length; i++)
            {
                commReqQueue.Enqueue(frameArray[i]);
            }

        }

        /// <summary>
        /// 启动后台Worker建立通信
        /// </summary>
        private void TxdRequestFrame(object frame)
        {
            if (backgroundWorker.IsBusy == false)
            {
                backgroundWorker.RunWorkerAsync(frame);
            }
        }

        private void BackgroundWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            BackgroundWorker worker = sender as BackgroundWorker;
            RTUDataFrame reqFrame = (RTUDataFrame)e.Argument;
            try
            {
                MainSerialPort.DiscardInBuffer();
                var sendArray = reqFrame.GetSendByteArray();
                //接收长度
                int buffLen = 0;
                //接收缓存
                byte[] buff = null;
                int askTotalNum = reqFrame.AckTotalLength;

                //下发数据，循环接收
                MainSerialPort.Write(sendArray, 0, sendArray.Length);
                long ltNow = Util.QuerySystemTime();//取当前时间
                while (true)
                {
                    if (MainSerialPort.IsOpen)//直接进行循环读缓冲区数据长度//当串口收到字符后才开始循环读取串口
                    {
                        buffLen = MainSerialPort.BytesToRead;//获取缓冲区字节长度
                        if (buffLen == 5)
                        {
                            //如果正好是5个字节，为了确保是ErrorCode循环读取串口缓冲区数据数目
                            long ltNow1 = Util.QuerySystemTime();//取当前时间，等待200ms
                            while (true)
                            {
                                buffLen = MainSerialPort.BytesToRead;
                                if (buffLen > 5 || Util.QuerySystemTime() - ltNow1 > 100 * 1000)
                                {
                                    break;
                                }
                                System.Threading.Thread.Sleep(1);
                            }
                        }
                        if (buffLen == 5 || buffLen == askTotalNum)
                        {
                            //如果等待10ms读到的数据长度是5（Error Code）或者要求的自己长度
                            buff = new byte[buffLen];
                            MainSerialPort.Read(buff, 0, buffLen);            //读取数据（此数据的长度是正确的）
                            break;
                        }
                    }
                    if (worker.CancellationPending == true)
                    {
                        e.Cancel = true;

                        return;
                    }
                    if (Util.QuerySystemTime() - ltNow > MainSerialPort.ReadTimeout * 1000)
                    {
                        buffLen = MainSerialPort.BytesToRead;//获取缓冲区字节长度，以确保缓冲区确实有数据却没有读取到
                        if (buffLen == 0)
                        {
                            throw new TimeoutException();
                        }
                        else
                        {
                            if (MainSerialPort.IsOpen)
                            {
                                buff = new byte[buffLen];
                                MainSerialPort.Read(buff, 0, buffLen);            //读取数据（但此数据的长度是错误的）
                            }
                            break;
                        }
                    }
                    System.Threading.Thread.Sleep(2);//循环等待1ms
                }
                e.Result = new CommResult(reqFrame, buff);
            }

            catch (TimeoutException)
            {
                e.Result = new CommResult(reqFrame, null);
            }
            catch (Exception ex)
            {
                e.Result = new CommResult(reqFrame, null, ex.Message);
            }

            if (worker.CancellationPending == true)
            {
                e.Cancel = true;
            }
        }

        private void BackgroundWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (e.Error != null)
            {
                PreLinkOff();
                return;
            }
            else if (e.Cancelled)
            {
                return;
            }
            CommResult result = (CommResult)e.Result;

            if (result.rtuRecieveArray == null)
            {
                if (result.ErrMsg == string.Empty) //-接收超时
                {
                    AddRecordFrame(result.rtuRequestFrame, "Null", "TimeOut");
                    TreatRecieveError("Timeout", result.rtuRequestFrame);
                    SendCommRequest(true);
                }
                else  //-error
                {
                    AddRecordFrame(result.rtuRequestFrame, "Null", result.ErrMsg);
                    PreLinkOff();
                }
                return;
            }
            try
            {
                RTUDataFrame rcvFrame = RTUDataFrame.RTUFormat(result.rtuRecieveArray, result.rtuRequestFrame);
                //分析读取到信息
                TreatRcvFrame(result.rtuRequestFrame, rcvFrame);
                AddRecordFrame(result.rtuRequestFrame, rcvFrame.ToViewHexString());
            }
            catch (Exception ex)
            {
                AddRecordFrame(result.rtuRequestFrame, BLLCommon.GetMessage(result.rtuRecieveArray), ex.Message);
                //处理错误帧
                TreatRecieveError(ex.Message, result.rtuRequestFrame);
            }
            SendCommRequest(false);
        }

        /// <summary>
        ///  是否刷新遥测量标识
        /// </summary>   
        private bool HoldingDataFresh = false;

        /// <summary>
        ///  触发开始发送缓冲区命令
        /// </summary>         
        /// <param name="afterTimeout">超时标识</param>
        private void SendCommRequest(bool afterTimeout)
        {
            if (commReqQueue.Count > 0)
            {
                TxdRequestFrame(commReqQueue.Dequeue());
                return;
            }

            if (!isStartCycleRead)
            {
                freshDelayTimer.Stop();
                return;
            }

            //当（命令超时）或者（应该发送遥信）时触发,这种情况下就不用再重新启动定时器了
            if (afterTimeout || HoldingDataFresh == false)
            {
                SendMeterStateFrame();
            }
            else
            {
                //-启动发送延时   
                freshDelayTimer.Stop();
                freshDelayTimer.Interval = new TimeSpan(0, 0, 0, 0, Properties.Settings.Default.CommOverTime);
                freshDelayTimer.Start();
            }
        }

        //-延时时间到
        private void freshDelayTimer_Tick(object sender, EventArgs e)
        {
            //触发时间到就先关闭定时器,这样在断开连接时会自动关闭定时器
            freshDelayTimer.Stop();
            SendMeterStateFrame();
        }

        /// <summary>
        /// 发送遥测遥信数据
        /// </summary>
        public void SendMeterStateFrame()
        {
            object frame;
            //当teleMeterFresh为false代表已经发送好遥测信息,开始发送遥信信息
            if (HoldingDataFresh)
            {
                frame = ReqHoldingDataFrame();
                CurCommPackIndex = GetNextPackIndex(CurCommPackIndex);
            }
            else
            {
                frame = ReqCoilDataFrame();
            }
            HoldingDataFresh = !HoldingDataFresh;
            TxdRequestFrame(frame);
        }

        /// <summary>
        /// 获取Pack#{0}保持寄存器数据消息体格式       
        /// </summary>
        private RTUDataFrame ReqHoldingDataFrame()
        {
            var newFrame = new RTUDataFrame(CurCommPackIndex, RTUCommandClass.ReadHoldingCommand, 0x0000, AckLengthClass.HoldingInfoNum);
            newFrame.Comment = string.Format("获取保持寄存器值" + "(Pack#{0})", CurCommPackIndex);
            return newFrame;
        }
        /// <summary>
        /// 获取Pack#{0}开关寄存器数据消息体格式       
        /// </summary>
        private RTUDataFrame ReqCoilDataFrame()
        {
            var newFrame = new RTUDataFrame(CurCommPackIndex, RTUCommandClass.ReadCoilStatus, 0x0000, AckLengthClass.CoilInfoNum);
            newFrame.Comment = string.Format("获取开关寄存器值" + "(Pack#{0})", CurCommPackIndex);
            return newFrame;
        }

        #endregion

        #region 开始连接命令
        /// <summary>
        /// 开始连接命令
        /// </summary>
        public ICommand StartLinkCommand => new DelegateCommand(_ =>
        {
            if (!commPortSelected)
            {
                MessageBox.Show("请选择串口!", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else
            {
                if (MainSerialPort.IsOpen == false)
                {
                    try
                    {
                        //连接时重新设置串口
                        MainSerialPort.BaudRate = Properties.Settings.Default.PortBaudRate;
                        MainSerialPort.DataBits = Properties.Settings.Default.PortDataBits;
                        MainSerialPort.StopBits = Properties.Settings.Default.PortStopBits;
                        MainSerialPort.Parity = Properties.Settings.Default.PortParity;
                        MainSerialPort.ReadTimeout = Properties.Settings.Default.CommOverTime;
                        OperatePort(true);
                    }
                    catch (UnauthorizedAccessException)
                    {
                        string errMsg = String.Format(
                            "{0}" + "已被占用!" +
                            "   \r\n" + "请选择其他串口!",
                             MainSerialPort.PortName);

                        MessageBox.Show(errMsg, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            if (MainSerialPort.IsOpen)
            {
                Properties.Settings.Default.PortName = PortName;
                Properties.Settings.Default.Save();
                TryBuildLinking(false);
            }
        }, _ =>
        {
            return !IsStartCycleRead && ProtocolLoaded;
        });

        /// <summary>
        /// 尝试重新连接
        /// </summary>  
        public void TryBuildLinking(bool retry)
        {
            HoldingDataFresh = false;
            IsStartCycleRead = true;

            CommandManager.InvalidateRequerySuggested();

            commReqQueue.Clear();
            CurCommPackIndex = CurrentSelectPack.PackID;

            FramesEnterQueue(ReqCoilDataFrame(), ReqHoldingDataFrame());

            //开始记录实时数据
            StartRealTimeRecord();
        }

        #endregion

        #region 停止连接命令
        /// <summary>
        /// 停止连接命令
        /// </summary>
        public ICommand StopLinkCommand => new DelegateCommand(_ =>
        {
            PreLinkOff();
        }, _ =>
        {
            return IsStartCycleRead;
        });
        #endregion

        #region 处理信息

        /// <summary>
        /// 处理正常通信消息（根据请求和回复消息体）
        /// </summary>
        /// <param name="request">请求消息体</param>
        /// <param name="response">回复消息体</param>
        private void TreatRcvFrame(RTUDataFrame request, RTUDataFrame response)
        {
            try
            {
                var pack = PackDataModelList.FirstOrDefault(_ => _.PackID == response.ControlAddress);
                if (pack == null)
                {
                    return;
                }
                if (response.RtuCommand == RTUCommandClass.ReadHoldingCommand)
                {
                    pack.IsOnline = true;
                    foreach (var item in pack.HoldingInfoList)
                    {
                        if (IsRefreshControlData || item.VarDataType != "ControlInfo")
                        {
                            item.UpdateValue(response.INFO);
                        }
                    }

                    //-数据记录
                    if (DigitReocrding)
                    {
                        RealTimeRecord(pack);
                    }
                }
                else if (response.RtuCommand == RTUCommandClass.ReadCoilStatus)
                {
                    pack.IsOnline = true;
                    //************解析遥信信息******************//
                    foreach (var item in pack.StatusList)
                    {
                        item.UpdateValue(response.INFO);
                    }
                }
                else if (response.RtuCommand == RTUCommandClass.WriteCommand)
                {

                }

            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        /// <summary>
        /// 处理异常通信消息
        /// </summary>
        /// <param name="errMsg">异常消息</param>
        /// <param name="reqFrame">请求消息体</param>
        private void TreatRecieveError(string errMsg, RTUDataFrame reqFrame)
        {
            if (reqFrame == null)
            {
                return;
            }

            //遥测信息不回复代表离线
            var pack = PackDataModelList.FirstOrDefault(_ => _.PackID == reqFrame.ControlAddress);
            if (pack != null)
            {
                pack.IsOnline = false;
            }

        }
        /// <summary>
        /// 向通信记录中添加通信内容
        /// </summary>
        private void AddRecordFrame(RTUDataFrame reqFrame, string ackStr, string ackError = "")
        {
            if (LogFrameEnable)
            {
                CommunicationRecord record = new CommunicationRecord();

                record.ReqInfoText = DateTime.Now.ToString() + ":" + reqFrame.Comment;

                record.RequestText = reqFrame.ToViewHexString();
                if (ackError != "")
                {
                    record.ResponseText = ackStr;
                    record.AckInfoText = "设备响应异常 : " + ackError;
                    record.IsAckError = true;
                }
                else
                {
                    record.ResponseText = ackStr;
                    record.AckInfoText = "设备响应正常";
                    record.IsAckError = false;
                }
                if (RecordFrameList.Count > 1000)
                {
                    RecordFrameList.RemoveAt(0);
                }
                RecordFrameList.Add(record);
                ScrollAction?.Invoke("CommunicateRecord");
            }
        }
        #endregion

        #region  公共方法

        /// <summary>
        /// 获取遥信量告警信息
        /// </summary>
        private string GetStateWarnInfo(List<DigitVarModel> statusData)
        {
            StringBuilder sb = new StringBuilder();

            foreach (var model in statusData)
            {
                if (model.VarDataValue == 1 && model.VarIsDisplay)
                {
                    sb.Append(model.VarName);
                    sb.Append(' ');
                }
            }

            string warnMsg = sb.ToString();

            if (warnMsg == string.Empty)
                warnMsg = "无";

            return warnMsg;
        }

        public void StartRealTimeRecord()
        {
            try
            {
                string fileName = string.Format(
                       "RealTimeRecord\\{0:yyyyMMdd}", DateTime.Now);

                Directory.CreateDirectory(fileName);

                DigitRecordSyncFileName = fileName + "\\" + MainSerialPort.PortName;

                StringBuilder sb = new StringBuilder();
                string p_ColumnChar = "\t";
                string p_RowChar = "\r\n";

                //-Header
                foreach (DataColumn dataColumn in CurrentSelectPack.RealRecordDataTable.Columns)
                {
                    if (dataColumn != CurrentSelectPack.RealRecordDataTable.Columns[0])
                    {
                        sb.Append(dataColumn.Caption);
                        sb.Append(p_ColumnChar);
                    }
                }
                sb.Append(p_RowChar);

                for (int i = 1; i <= Properties.Settings.Default.TotalPackNum; i++)
                {
                    if (0 != (Properties.Settings.Default.PacksFlag & (1 << (i - 1))))
                    {
                        string packFileName = string.Format("{0}_Pack_{1}.xls", DigitRecordSyncFileName, i);
                        if (!File.Exists(packFileName))
                        {
                            File.WriteAllText(@packFileName, sb.ToString(), Encoding.Default);
                        }
                    }
                }
            }

            catch (Exception ex)
            {
                string msg = "创建文件失败! " + ex.Message;
                MessageBox.Show(msg, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            DigitReocrding = true;
        }

        /// <summary>
        /// 实时记录
        /// </summary>
        /// <param name="pack"></param>
        public void RealTimeRecord(PackDataModel pack)
        {
            var realRecordDataRow = pack.RealRecordDataTable.NewRow();

            pack.DigitRecordCount++;
            realRecordDataRow["序号"] = pack.DigitRecordCount;

            realRecordDataRow["Pack#"] = pack.PackID;

            realRecordDataRow["时间"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            realRecordDataRow["告警"] = GetStateWarnInfo(pack.StatusList);

            foreach (var digitVar in pack.realRecordDataDefList)
            {
                if (digitVar.VarIsDisplay)
                {
                    //根据精度显示小数
                    realRecordDataRow[digitVar.VarNameUnit] = digitVar.VarDataValueStr;
                }
            }

            if (pack.RealRecordDataTable.Rows.Count >= 100000)
                pack.RealRecordDataTable.Rows.RemoveAt(0);

            pack.RealRecordDataTable.Rows.Add(realRecordDataRow);

            if (pack.PackID == currentSelectPack.PackID)
            {
                ScrollAction?.Invoke("Real-Time");
            }

            string packFileName = string.Format("{0}_Pack_{1}.xls",
                       DigitRecordSyncFileName, pack.PackID);

            File.AppendAllText(@packFileName, dataRowToCSV(realRecordDataRow),
                Encoding.Default);
        }


        /// <summary>
        /// 断开连接
        /// </summary>
        public void PreLinkOff()
        {
            IsStartCycleRead = false;
            backgroundWorker.CancelAsync();
            try { OperatePort(false); }
            catch (Exception) { }
            CommandManager.InvalidateRequerySuggested();
        }

        /// <summary>
        /// 将行数据写入CSV文件中
        /// </summary>
        private string dataRowToCSV(DataRow dataRow)
        {
            StringBuilder sb = new StringBuilder();
            string p_ColumnChar = "\t", p_RowChar = "\r\n";

            //跳过序号列
            var itemArray = dataRow.ItemArray.Skip(1);

            sb.Append(string.Join(p_ColumnChar, itemArray));
            sb.Append(p_ColumnChar);
            sb.Append(p_RowChar);

            return sb.ToString();
        }

        #endregion        
    }
}
