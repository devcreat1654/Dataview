using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace DataView
{
    /// <summary>
    /// 定义一个COMMAND_INFO的简单数据结构，value=命令内容，ByteNum=字节数
    /// </summary>
    public class SendParaInfo
    {
        /// <summary>
        /// 小段标志
        /// </summary>
        public bool isLittleEdian = false;
        public int Value;
        public int ByteNum;
    }
    /// <summary>
    /// CMD
    /// </summary>
    public class RTUCommandClass
    {
        /// <summary>
        /// 读保持寄存器
        /// </summary>
        public const byte ReadHoldingCommand = 0x03;
        /// <summary>
        /// 读输入寄存器
        /// </summary>
        public const byte ReadCommand = 0x04;
        /// <summary>
        /// 写单寄存器
        /// </summary>
        public const byte WriteSingleRegister = 0x06;
        /// <summary>
        /// 写多寄存器
        /// </summary>
        public const byte WriteCommand = 0x10;
        /// <summary>
        /// 读取线圈状态
        /// </summary>
        public const byte ReadCoilStatus = 0x01;
        /// <summary>
        /// 写线圈状态
        /// </summary>
        public const byte WriteCoilStatus = 0x0F;
    }
    /// <summary>
    /// Error
    /// </summary>
    public class ErrorCode
    {
        /// <summary>
        /// Function that does not exist
        /// </summary>
        public const byte illegalCode = 0x01;
        /// <summary>
        /// Register address that does not exist
        /// </summary>
        public const byte illegalAddress = 0x02;
        /// <summary>
        /// Data value is not allowed
        /// </summary>
        public const byte illegalVaue = 0x03;
        /// <summary>
        /// Salve node fault
        /// </summary>
        public const byte SDF = 0x04;
        /// <summary>
        /// Current pack busy now
        /// </summary>
        public const byte CPBN = 0x05;
        /// <summary>
        /// Slave device busy
        /// </summary>
        public const byte SDB = 0x06;
        /// <summary>
        /// Memory parity error
        /// </summary>
        public const byte MPE = 0x08;
        /// <summary>
        /// Gateway path unavailable
        /// </summary>
        public const byte GPU = 0x0A;
        /// <summary>
        /// Gateway target device failed to respond
        /// </summary>
        public const byte GTF = 0x0B;
        /// <summary>
        /// There is no history data
        /// </summary>
        public const byte NHR = 0x81;
    }
    public class RTUDataFrame
    {
        /// <summary>
        ///原始数据
        /// </summary>
        public List<byte> originalList = new List<byte> { };
        /// <summary>
        /// 控制设备ID
        /// </summary>
        public byte ControlAddress;
        /// <summary>
        /// 控制命令
        /// </summary>
        public byte RtuCommand;
        /// <summary>
        /// 起始地址（包括寄存器和线圈）
        /// </summary>
        public ushort BeginningAddress;
        /// <summary>
        /// 请求数据个数（包括寄存器和线圈）
        /// </summary>
        public ushort AskNumber;
        /// <summary>
        ///具体数据
        /// </summary>
        public List<byte> INFO = new List<byte> { };
        /// <summary>
        /// 校验和码
        /// </summary>
        public ushort CHECKSUM;
        /// <summary>
        /// INFO字节长度
        /// </summary>
        public byte LENGTH;
        /// <summary>
        /// 要求回传的字节长度
        /// </summary>
        public int AckTotalLength;
        /// <summary>
        /// 消息备注，表示当前消息体（Reponse或者Request）的意义
        /// </summary>
        public string Comment;
        public RTUDataFrame() { }
        /// <summary>
        /// 根据接收到的字符串和发送的数据整理格式化成 接收ModbusRTUCore
        /// </summary>
        /// <param name="receivedBuff"></param>
        /// <param name="requestFrame"></param>
        public static RTUDataFrame RTUFormat(byte[] receivedBuff, RTUDataFrame requestFrame)
        {
            var rtuFormat = new RTUDataFrame();
            rtuFormat.originalList = receivedBuff.ToList();

            if (receivedBuff.Length <= 5)
            {
                throw new Exception("Total length error!");
            }

            rtuFormat.CHECKSUM = (ushort)((receivedBuff[receivedBuff.Length - 1] << 8) + receivedBuff[receivedBuff.Length - 2]);


            if (CRC16(receivedBuff, 0, receivedBuff.Length - 2) != rtuFormat.CHECKSUM)
            {
                throw new Exception("Format error(CRC)!");
            }
            else
            {
                rtuFormat.ControlAddress = receivedBuff[0];
                if (rtuFormat.ControlAddress != requestFrame.ControlAddress)
                {
                    throw new Exception((string)Application.Current.Resources["CSAnswerError"]);
                }
                rtuFormat.RtuCommand = receivedBuff[1];
                if (rtuFormat.RtuCommand != requestFrame.RtuCommand)
                {
                    if (rtuFormat.RtuCommand == requestFrame.RtuCommand + 128)
                    {
                        switch (receivedBuff[2])
                        {
                            case ErrorCode.illegalCode:
                                throw new Exception("Function that does not exist!");
                            case ErrorCode.illegalAddress:
                                throw new Exception("Register address that does not exist!");
                            case ErrorCode.illegalVaue:
                                throw new Exception("Its operation is not allowed!");
                            case ErrorCode.SDF:
                                throw new Exception("Salve node fault!");
                            case ErrorCode.CPBN:
                                throw new Exception("Current Pack busy now!");
                            case ErrorCode.SDB:
                                throw new Exception("Slave device busy!");
                            case ErrorCode.MPE:
                                throw new Exception("Memory parity error!");
                            case ErrorCode.GPU:
                                throw new Exception("Gateway path unavailable!");
                            case ErrorCode.GTF:
                                throw new Exception("Gateway target device failed to respond!");
                            case ErrorCode.NHR:
                                throw new Exception("There is no history data!");
                            default:
                                throw new Exception("Unknow Error!");
                        }
                    }
                    else
                    {
                        throw new Exception((string)Application.Current.Resources["CSAnswerError"]);
                    }
                }
                switch (rtuFormat.RtuCommand)
                {
                    case RTUCommandClass.ReadHoldingCommand:
                    case RTUCommandClass.ReadCommand:
                        rtuFormat.LENGTH = receivedBuff[2];
                        rtuFormat.BeginningAddress = requestFrame.BeginningAddress;
                        //历史记录不检测长度
                        if (rtuFormat.LENGTH != requestFrame.AskNumber * 2)
                        {
                            throw new Exception("Length Error!");
                        }
                        rtuFormat.AskNumber = requestFrame.AskNumber;

                        rtuFormat.INFO.AddRange(receivedBuff.Skip(3).Take(rtuFormat.LENGTH));
                        break;
                    case RTUCommandClass.ReadCoilStatus:
                        rtuFormat.LENGTH = receivedBuff[2];
                        if (rtuFormat.LENGTH != (requestFrame.AskNumber % 8 == 0 ? requestFrame.AskNumber / 8 : (requestFrame.AskNumber / 8 + 1)))
                        {
                            throw new Exception("Length Error!");
                        }
                        rtuFormat.BeginningAddress = requestFrame.BeginningAddress;
                        rtuFormat.AskNumber = requestFrame.AskNumber;
                        rtuFormat.INFO.AddRange(receivedBuff.Skip(3).Take(rtuFormat.LENGTH));
                        break;
                    case RTUCommandClass.WriteSingleRegister:
                    case RTUCommandClass.WriteCommand:
                    case RTUCommandClass.WriteCoilStatus:
                        rtuFormat.BeginningAddress = (ushort)((receivedBuff[2] << 8) + receivedBuff[3]);
                        if (rtuFormat.BeginningAddress != requestFrame.BeginningAddress)
                        {
                            throw new Exception("Beginning address Error!");
                        }
                        rtuFormat.AskNumber = (ushort)((receivedBuff[4] << 8) + receivedBuff[5]);
                        if (rtuFormat.AskNumber != requestFrame.AskNumber)
                        {
                            throw new Exception("ReBack number Error!");
                        }
                        break;
                    default:
                        break;
                }
                return rtuFormat;
            }
        }
        /// <summary>
        /// 生成要发送的ModbusRTUCore
        /// </summary>
        /// <param name="controlAddress"></param>
        /// <param name="rtuCommand"></param>
        /// <param name="sendArray"></param>
        public RTUDataFrame(byte controlAddress, byte rtuCommand, ushort beginningAdress, ushort askNum, params SendParaInfo[] sendArray)
        {
            ControlAddress = controlAddress;
            RtuCommand = rtuCommand;
            BeginningAddress = beginningAdress;
            AskNumber = askNum;
            if (sendArray.Length != 0)
            {
                INFO = new List<byte>();

                foreach (SendParaInfo para in sendArray)
                {
                    if (para.isLittleEdian)
                    {
                        for (int i = 0; i < para.ByteNum; i++)
                        {
                            INFO.Add((byte)((para.Value >> i * 8) & 0xFF));
                        }
                    }
                    else
                    {
                        for (int i = para.ByteNum - 1; i >= 0; i--)
                        {
                            INFO.Add((byte)((para.Value >> i * 8) & 0xFF));
                        }
                    }

                }
                LENGTH = (byte)INFO.Count;
            }
            switch (RtuCommand)
            {
                case RTUCommandClass.ReadHoldingCommand:
                case RTUCommandClass.ReadCommand:
                    AckTotalLength = 5 + AskNumber * 2;
                    break;
                case RTUCommandClass.ReadCoilStatus:
                    AckTotalLength = 5 + (AskNumber % 8 == 0 ? AskNumber / 8 : (AskNumber / 8 + 1));
                    break;
                case RTUCommandClass.WriteSingleRegister:
                case RTUCommandClass.WriteCommand:
                case RTUCommandClass.WriteCoilStatus:
                    AckTotalLength = 8;
                    break;
                default:
                    break;
            }
        }
        /// <summary>
        /// 要发送的字符串
        /// </summary>
        /// <returns></returns>
        public byte[] GetSendByteArray()
        {
            List<byte> sendList = new List<byte> { };
            sendList.Add(ControlAddress);
            sendList.Add(RtuCommand);
            sendList.Add((byte)((BeginningAddress >> 8) & 0xFF));
            sendList.Add((byte)(BeginningAddress << 8 >> 8));
            sendList.Add((byte)((AskNumber >> 8) & 0xFF));
            sendList.Add((byte)(AskNumber << 8 >> 8));
            switch (RtuCommand)
            {
                case RTUCommandClass.WriteCoilStatus:
                case RTUCommandClass.WriteCommand:
                    sendList.Add(LENGTH);
                    sendList.AddRange(INFO);
                    break;
                default:
                    break;
            }
            CHECKSUM = CRC16(sendList.ToArray(), 0, sendList.Count);
            //检验
            sendList.Add((byte)(CHECKSUM << 8 >> 8));
            sendList.Add((byte)(CHECKSUM >> 8));

            //给原始报文列表赋值
            originalList = sendList;
            return sendList.ToArray();
        }

        #region 校验
        private static readonly byte[] aucCRCHi = {
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x00, 0xC1, 0x81, 0x40,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x00, 0xC1, 0x81, 0x40,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x00, 0xC1, 0x81, 0x40,
            0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41, 0x00, 0xC1, 0x81, 0x40,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x00, 0xC1, 0x81, 0x40,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41,
            0x01, 0xC0, 0x80, 0x41, 0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x00, 0xC1, 0x81, 0x40,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40, 0x01, 0xC0, 0x80, 0x41, 0x01, 0xC0, 0x80, 0x41,
            0x00, 0xC1, 0x81, 0x40
        };
        private static readonly byte[] aucCRCLo = {
            0x00, 0xC0, 0xC1, 0x01, 0xC3, 0x03, 0x02, 0xC2, 0xC6, 0x06, 0x07, 0xC7,
            0x05, 0xC5, 0xC4, 0x04, 0xCC, 0x0C, 0x0D, 0xCD, 0x0F, 0xCF, 0xCE, 0x0E,
            0x0A, 0xCA, 0xCB, 0x0B, 0xC9, 0x09, 0x08, 0xC8, 0xD8, 0x18, 0x19, 0xD9,
            0x1B, 0xDB, 0xDA, 0x1A, 0x1E, 0xDE, 0xDF, 0x1F, 0xDD, 0x1D, 0x1C, 0xDC,
            0x14, 0xD4, 0xD5, 0x15, 0xD7, 0x17, 0x16, 0xD6, 0xD2, 0x12, 0x13, 0xD3,
            0x11, 0xD1, 0xD0, 0x10, 0xF0, 0x30, 0x31, 0xF1, 0x33, 0xF3, 0xF2, 0x32,
            0x36, 0xF6, 0xF7, 0x37, 0xF5, 0x35, 0x34, 0xF4, 0x3C, 0xFC, 0xFD, 0x3D,
            0xFF, 0x3F, 0x3E, 0xFE, 0xFA, 0x3A, 0x3B, 0xFB, 0x39, 0xF9, 0xF8, 0x38,
            0x28, 0xE8, 0xE9, 0x29, 0xEB, 0x2B, 0x2A, 0xEA, 0xEE, 0x2E, 0x2F, 0xEF,
            0x2D, 0xED, 0xEC, 0x2C, 0xE4, 0x24, 0x25, 0xE5, 0x27, 0xE7, 0xE6, 0x26,
            0x22, 0xE2, 0xE3, 0x23, 0xE1, 0x21, 0x20, 0xE0, 0xA0, 0x60, 0x61, 0xA1,
            0x63, 0xA3, 0xA2, 0x62, 0x66, 0xA6, 0xA7, 0x67, 0xA5, 0x65, 0x64, 0xA4,
            0x6C, 0xAC, 0xAD, 0x6D, 0xAF, 0x6F, 0x6E, 0xAE, 0xAA, 0x6A, 0x6B, 0xAB,
            0x69, 0xA9, 0xA8, 0x68, 0x78, 0xB8, 0xB9, 0x79, 0xBB, 0x7B, 0x7A, 0xBA,
            0xBE, 0x7E, 0x7F, 0xBF, 0x7D, 0xBD, 0xBC, 0x7C, 0xB4, 0x74, 0x75, 0xB5,
            0x77, 0xB7, 0xB6, 0x76, 0x72, 0xB2, 0xB3, 0x73, 0xB1, 0x71, 0x70, 0xB0,
            0x50, 0x90, 0x91, 0x51, 0x93, 0x53, 0x52, 0x92, 0x96, 0x56, 0x57, 0x97,
            0x55, 0x95, 0x94, 0x54, 0x9C, 0x5C, 0x5D, 0x9D, 0x5F, 0x9F, 0x9E, 0x5E,
            0x5A, 0x9A, 0x9B, 0x5B, 0x99, 0x59, 0x58, 0x98, 0x88, 0x48, 0x49, 0x89,
            0x4B, 0x8B, 0x8A, 0x4A, 0x4E, 0x8E, 0x8F, 0x4F, 0x8D, 0x4D, 0x4C, 0x8C,
            0x44, 0x84, 0x85, 0x45, 0x87, 0x47, 0x46, 0x86, 0x82, 0x42, 0x43, 0x83,
            0x41, 0x81, 0x80, 0x40
        };
        /// <summary>
        /// CRC效验
        /// </summary>
        /// <param name="pucFrame">效验数据</param>
        /// <param name="usLen">数据长度</param>
        /// <returns>效验结果</returns>
        public static int Crc16(byte[] pucFrame, int usLen)
        {
            int i = 0;
            byte ucCRCHi = 0xFF;
            byte ucCRCLo = 0xFF;
            UInt16 iIndex = 0x0000;

            while (usLen-- > 0)
            {
                iIndex = (UInt16)(ucCRCLo ^ pucFrame[i++]);
                ucCRCLo = (byte)(ucCRCHi ^ aucCRCHi[iIndex]);
                ucCRCHi = aucCRCLo[iIndex];
            }
            return (ucCRCHi << 8 | ucCRCLo);
        }

        /// <summary>
        /// 简洁CRC校验
        /// </summary>
        /// <param name="datas"></param>
        /// <param name="startIndex"></param>
        /// <param name="length"></param>
        /// <returns></returns>
        public static ushort CRC16(byte[] datas, int startIndex, int length)
        {
            const ushort polinomio = 0xA001;
            ushort result = 0xFFFF;
            if (startIndex > datas.Length - 1 || length > datas.Length)
            {
                Exception e = new Exception("计算参数超出CRC计算源数据界限");
                throw e;
            }
            for (int i = startIndex; i < length; i++)
            {
                byte tmp = datas[i];
                result = (ushort)(tmp ^ result);
                for (int j = 0; j < 8; j++)
                {
                    if ((result & 0x0001) == 1)
                    {
                        result = (ushort)((result >> 1) ^ polinomio);
                    }
                    else
                    {
                        result = (ushort)(result >> 1);
                    }
                }
            }
            return result;
        }
        #endregion

        /// <summary>
        ///  对要发送的数据Request进行规范化(将整合之后的字符串转化成十六进制）      
        /// </summary>
        /// <returns>返回处理后的数据（string类型数据）</returns>
        public string ToViewHexString()
        {
            StringBuilder sb = new StringBuilder();
            foreach (var ch in originalList)
            {
                sb.AppendFormat("{0:X2} ", ch);
            }
            return sb.ToString();
        }

        #region 根据DATA_INFO的内部索引位置（或者 起始位置+字节数）获取指定的内容
        public int GetByteData(int loc)
        {
            return this.INFO[loc];
        }
        //小端
        public int GetIntData(int start, int byteNum, bool isLittleEdian = false)
        {
            if (byteNum > 4)
                throw new Exception("Not Supported");

            int tmpVal = 0;
            byte[] data = INFO.GetRange(start, byteNum).ToArray();

            if (isLittleEdian)
            {
                Array.Reverse(data);
            }
            for (int i = 0; i < byteNum; i++)
            {
                tmpVal <<= 8;
                tmpVal |= data[i];
            }

            return tmpVal;
        }

        //小端
        public float GetFloatData(int start, int byteNum)
        {
            Int64 tmpVal = 0;
            for (int i = 0; i < byteNum; i++)
            {
                tmpVal <<= 8;
                tmpVal |= this.INFO[start + i];
            }
            return (float)tmpVal;
        }

        public string GetStringData(int start, int charNum)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < charNum; i++)
            {
                if (this.INFO[start + i] < 0x20)
                {
                    break;//只显示非控制符
                }
                sb.Append((char)this.INFO[start + i]);
            }
            return sb.ToString();
        }

        public DateTime GetDateTime(int start, int byteNum)
        {
            if (byteNum < 7)
                throw new Exception("Illeagle byte Num for DateTime");

            int year = this.GetIntData(start, 2, true);
            int month = this.INFO[start + 2];
            int day = this.INFO[start + 3];
            int hour = this.INFO[start + 4];
            int minute = this.INFO[start + 5];
            int second = this.INFO[start + 6];

            return new DateTime(year, month, day, hour, minute, second);
        }

        public string GetTextData(int start, int charNum)
        {
            char[] charArray = new char[charNum];

            for (int i = 0; i < charNum; i++)
            {
                charArray[i] = (char)this.INFO[start + i];
            }
            return new string(charArray);
        }
        #endregion
    }

    public class AckLengthClass
    {
        /// <summary>
        /// 保持寄存器数据返回寄存器数
        /// </summary>
        public static byte HoldingInfoNum = 89;
        /// <summary>
        /// 开关寄存器数据返回寄存器数
        /// </summary>
        public static byte CoilInfoNum = 27;
    }
}
