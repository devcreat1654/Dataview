using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Xml;
using System.IO;
using System.Data;
using DataView.DataModel;
using System.Collections.ObjectModel;
using DataView.Common;

namespace DataView.DataBLL
{
    partial class MdbDataLoad
    {
        private static ObservableCollection<PackDataModel> packItemsList;

        public static string ProtocolFileLoadMain(string fileName, ObservableCollection<PackDataModel> list)
        {
            packItemsList = list;
            string errMsg = string.Empty;
            try
            {
                foreach (var item in packItemsList)
                {
                    item.HoldingInfoList.Clear();
                    item.MainInfoList.Clear();
                    item.StatusList.Clear();
                    item.CellVList.Clear();
                    item.CellTList.Clear();
                }

                //加载Mdb格式协议文件
                AccessHelper.SetConnString(fileName);
                //Basic
                LoadBasicDataDefine(AccessHelper.Adapter("select * from [Basic] order by ID asc"));
                //保持寄存器信息
                LoadHoldingDataDefine(AccessHelper.Adapter("select * from [HoldingInfo] order by ID asc"));
                //开关寄存器信息
                LoadCoilDataDefine(AccessHelper.Adapter("select * from [CoilInfo] order by ID asc"));

                foreach (var item in packItemsList)
                {
                    ApplyAblationSemantic(item);
                    InitRealTimeRecordDataTable(item);
                }
            }
            catch (Exception ex)
            {
                errMsg = ex.Message;
            }

            CommandManager.InvalidateRequerySuggested();

            return errMsg;
        }

        public static void LoadBasicDataDefine(DataTable dt)
        {
            foreach (DataRow dr in dt.Rows)
            {
                var strName = dr["attributeName"].ToString();
                if (strName == "HoldingInfoNum")
                {
                    AckLengthClass.HoldingInfoNum = Convert.ToByte(dr["attributeValue"]);
                }
                else if (strName == "CoilInfoNum")
                {
                    AckLengthClass.CoilInfoNum = Convert.ToByte(dr["attributeValue"]);
                }
            }
        }

        private static void LoadHoldingDataDefine(DataTable dt)
        {
            foreach (var pack in packItemsList)
            {
                foreach (DataRow dr in dt.Rows)
                {
                    DigitVarModel newVar = new DigitVarModel(dr);
                    if (newVar.VarDataType == "MainInfo")
                    {
                        DigitVarModel existVar = GetExistDigitVar(newVar.VarName, pack);
                        if (existVar != null)
                        {
                            DigitVarModel.CopyTo(existVar, newVar);  //- existVar <-- newvar
                            newVar = existVar;
                        }
                        pack.MainInfoList.Add(newVar);
                    }
                    else if (newVar.VarDataType == "CellVInfo")
                    {
                        pack.CellVList.Add(newVar);
                    }
                    else if (newVar.VarDataType == "CellTInfo")
                    {
                        pack.CellTList.Add(newVar);
                    }
                    else if (newVar.VarDataType == "ControlInfo")
                    {
                        pack.ControlList.Add(newVar);
                    }
                    else if (newVar.VarDataType == "LinkInfo")
                    {
                        pack.LinkList.Add(newVar);
                    }
                    pack.HoldingInfoList.Add(newVar);
                }

                //binding Link
                foreach (var item in pack.ControlList)
                {
                    if (item.VarLinkSqlStr != "-")
                    {
                        var linkModel = pack.HoldingInfoList.Find(_ => _.VarSqlKey == item.VarLinkSqlStr);
                        if (linkModel != null)
                        {
                            item.linkVarModel = linkModel;
                        }
                    }
                }
                foreach (var item in pack.LinkList)
                {
                    if (item.VarLinkSqlStr != "-")
                    {
                        var linkModel = pack.HoldingInfoList.Find(_ => _.VarSqlKey == item.VarLinkSqlStr);
                        if (linkModel != null)
                        {
                            item.linkVarModel = linkModel;
                        }
                    }
                }
            }

        }

        private static void LoadCoilDataDefine(DataTable dt)
        {
            foreach (var pack in packItemsList)
            {
                foreach (DataRow dr in dt.Rows)
                {
                    DigitVarModel newVar = new DigitVarModel(dr);
                    pack.StatusList.Add(newVar);
                }
            }
        }

        /// <summary>
        /// 查询是否已存在该变量名
        /// </summary>
        public static DigitVarModel GetExistDigitVar(string varName, PackDataModel pdm)
        {
            DigitVarModel existVar;

            if (varName == pdm.VarParallelA.VarName)
                existVar = pdm.VarParallelA;

            else if (varName == pdm.VarTotalA.VarName)
                existVar = pdm.VarTotalA;

            else if (varName == pdm.VarMaxCellV.VarName)
                existVar = pdm.VarMaxCellV;

            else if (varName == pdm.VarMaxTemp.VarName)
                existVar = pdm.VarMaxTemp;

            else if (varName == pdm.VarMinCellV.VarName)
                existVar = pdm.VarMinCellV;

            else if (varName == pdm.VarMinTemp.VarName)
                existVar = pdm.VarMinTemp;

            else if (varName == pdm.VarSOC.VarName)
                existVar = pdm.VarSOC;

            else if (varName == pdm.VarSOH.VarName)
                existVar = pdm.VarSOH;

            else if (varName == pdm.VarTotalPackV.VarName)
                existVar = pdm.VarTotalPackV;

            else if (varName == pdm.VarTotalV.VarName)
                existVar = pdm.VarTotalV;

            else
                existVar = null;

            return existVar;
        }

        /// <summary>
        /// 应用消融设备语义映射（第二刀：仅改显示语义，不改通信内核）
        /// </summary>
        private static void ApplyAblationSemantic(PackDataModel pm)
        {
            pm.PackName = $"通道 #{pm.PackID:00}";

            if (pm.MainInfoList.Count > 0)
            {
                pm.MainInfoList[0].VarName = "设备状态";
                pm.MainInfoList[0].VarUnit = "-";
            }
            if (pm.MainInfoList.Count > 1)
            {
                pm.MainInfoList[1].VarName = "输出功率";
                pm.MainInfoList[1].VarUnit = "W";
            }
            if (pm.MainInfoList.Count > 2)
            {
                pm.MainInfoList[2].VarName = "阻抗";
                pm.MainInfoList[2].VarUnit = "Ω";
            }
            if (pm.MainInfoList.Count > 3)
            {
                pm.MainInfoList[3].VarName = "探头温度";
                pm.MainInfoList[3].VarUnit = "℃";
            }
            if (pm.MainInfoList.Count > 4)
            {
                pm.MainInfoList[4].VarName = "累计能量";
                pm.MainInfoList[4].VarUnit = "J";
            }
        }

        /// <summary>
        /// 初始化实时记录表格
        /// </summary>
        public static void InitRealTimeRecordDataTable(PackDataModel pm)
        {
            //-Init data def list
            pm.realRecordDataDefList.Clear();

            foreach (DigitVarModel digitVar in pm.HoldingInfoList)
                pm.realRecordDataDefList.Add(digitVar);

            //-Init Datatable
            pm.RealRecordDataTable.Columns.Clear();

            pm.RealRecordDataTable.Columns.Add("序号");

            pm.RealRecordDataTable.Columns.Add("Pack#");

            pm.RealRecordDataTable.Columns.Add("时间");

            pm.RealRecordDataTable.Columns.Add("告警");

            foreach (DigitVarModel digitVar in pm.realRecordDataDefList)
            {
                if (digitVar.VarIsDisplay == false)
                {
                    continue;
                }
                pm.RealRecordDataTable.Columns.Add(digitVar.VarNameUnit);
            }
        }
    }
}
