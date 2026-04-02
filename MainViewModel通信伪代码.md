# `MainViewModel.cs` 通信主流程伪代码（中文）

> 目标：把 `MainViewModel.cs` 的通信链路用“接近代码、但更好懂”的方式写出来。
> 适合有 C / Python 基础的同学快速建立心智模型。

---

## 1. 全局角色（先理解这几个成员）

```text
对象 MainViewModel
  串口对象: MainSerialPort
  后台线程器: backgroundWorker
  发送队列: commReqQueue
  轮询状态: IsStartCycleRead
  当前包号: CurCommPackIndex
  轮询切换标志: HoldingDataFresh
  通信记录列表: RecordFrameList
```

---

## 2. 启动通信（点击“开始”后的主入口）

```text
函数 StartLinkCommand()
  如果没有选择串口
    弹窗提示“请选择串口”
    返回

  如果串口还没打开
    从 Settings 读取串口参数（波特率/数据位/校验/停止位/超时）
    调用 OperatePort(true) 打开串口

  如果串口已打开
    保存端口名到 Settings
    调用 TryBuildLinking(false) 开始建立通信
```

---

## 3. 建立轮询（初始化首批请求）

```text
函数 TryBuildLinking(retry)
  HoldingDataFresh = false
  IsStartCycleRead = true

  清空发送队列 commReqQueue
  CurCommPackIndex = 当前选中的 PackID

  把两条请求放入队列:
    1) ReqCoilDataFrame()     // 功能码01，读线圈
    2) ReqHoldingDataFrame()  // 功能码03，读保持寄存器

  启动实时记录 StartRealTimeRecord()
```

---

## 4. 构造请求帧（01/03）

```text
函数 ReqCoilDataFrame()
  return 新 RTUDataFrame(
    从站地址 = CurCommPackIndex,
    功能码 = ReadCoilStatus(0x01),
    起始地址 = 0,
    数量 = AckLengthClass.CoilInfoNum
  )

函数 ReqHoldingDataFrame()
  return 新 RTUDataFrame(
    从站地址 = CurCommPackIndex,
    功能码 = ReadHoldingCommand(0x03),
    起始地址 = 0,
    数量 = AckLengthClass.HoldingInfoNum
  )
```

---

## 5. 发包 + 收包（后台线程）

```text
函数 BackgroundWorker_DoWork(reqFrame)
  清空串口输入缓冲区
  sendArray = reqFrame.GetSendByteArray()
  askTotalNum = reqFrame.AckTotalLength

  串口写入 sendArray

  循环等待串口返回:
    buffLen = 串口可读字节数

    如果 buffLen == 5
      // 可能是异常帧，稍等一下确认长度是否增长

    如果 buffLen == 5 或 buffLen == askTotalNum
      读取 buffLen 字节到 buff
      跳出循环

    如果超过超时时间
      如果缓冲区没数据
        抛 TimeoutException
      否则
        把当前缓冲区读出来（长度不完整也先读）
      跳出循环

  e.Result = CommResult(reqFrame, buff)

异常处理:
  TimeoutException -> CommResult(reqFrame, null)
  其他异常 -> CommResult(reqFrame, null, 错误消息)
```

---

## 6. 收包完成回调（主线程）

```text
函数 BackgroundWorker_RunWorkerCompleted(result)
  如果线程级错误
    PreLinkOff() 并返回

  如果接收数组为空
    如果错误为空 => 代表超时
      AddRecordFrame(请求, "Null", "TimeOut")
      TreatRecieveError("Timeout", 请求)
      SendCommRequest(true)
    否则 => 其他错误
      AddRecordFrame(请求, "Null", 错误)
      PreLinkOff()
    返回

  尝试解析响应:
    rcvFrame = RTUDataFrame.RTUFormat(接收字节, 请求帧)
    TreatRcvFrame(请求帧, rcvFrame)  // 更新模型数据
    AddRecordFrame(请求帧, rcvFrame.ToViewHexString())

  如果解析异常
    AddRecordFrame(请求帧, 原始报文HEX, 异常信息)
    TreatRecieveError(异常信息, 请求帧)

  SendCommRequest(false) // 继续下一轮
```

---

## 7. 正常响应如何更新到 UI

```text
函数 TreatRcvFrame(request, response)
  pack = 按 response.ControlAddress 找到对应 Pack
  如果 pack 不存在 -> 返回

  如果 response 功能码是 03
    pack.IsOnline = true
    遍历 pack.HoldingInfoList:
      item.UpdateValue(response.INFO)
    如果开启实时记录 -> RealTimeRecord(pack)

  否则如果 response 功能码是 01
    pack.IsOnline = true
    遍历 pack.StatusList:
      item.UpdateValue(response.INFO)

  否则如果 response 功能码是写命令
    （当前代码未做额外处理）
```

> 这里 `UpdateValue(...)` 更新了模型值，WPF 绑定机制会让 UI 自动刷新。

---

## 8. 下一条请求如何被调度

```text
函数 SendCommRequest(afterTimeout)
  如果发送队列里还有命令
    立刻发送队首
    返回

  如果已停止轮询
    停止定时器
    返回

  如果刚超时 或 当前应先发线圈
    SendMeterStateFrame()
  否则
    启动一个延时定时器，时间 = CommOverTime

函数 SendMeterStateFrame()
  如果 HoldingDataFresh == true
    发送保持寄存器请求(03)
    CurCommPackIndex 切到下一个包
  否则
    发送线圈请求(01)

  HoldingDataFresh 取反
```

---

## 9. 停止通信

```text
函数 StopLinkCommand()
  调用 PreLinkOff()
  // 关闭轮询、停止定时器、关闭串口（由 PreLinkOff 内部处理）
```

---

## 10. 一句话总流程（背这个就够）

```text
点击开始 -> 打开串口 -> 入队 01/03 请求 -> 后台发包收包 -> 主线程解析 -> 更新模型 -> UI刷新 -> 继续轮询
```

---

## 11. 你第一次改代码建议（最小风险）

1. 先不改 `RTUDataFrame` 的 CRC 与解析规则。  
2. 先改 `AddRecordFrame` 文案或补充调试日志。  
3. 每次改完都跑虚拟串口回归：必须仍然出现 `BMS response OK`。
