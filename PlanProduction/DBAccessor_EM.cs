using DecryptPassword;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;

namespace PlanProduction
{
    /// <summary>
	/// データベース アクセス クラス (EM テーブル)
    /// </summary>
    public partial class DBAccessor
    {
        private static OracleConnection oraCnn;     // Oracle データベース接続 (ODAC)

        public static bool IsConnectedOraSchema()
        {
            return oraCnn != null;
        }

        /// <summary>
        /// Oracle データベース接続
        /// </summary>
        /// <param name="dbConf">データベース設定</param>
        /// <param name="oraCnn">EM データベースへの接続クラス</param>
        /// <returns>結果 (false: 失敗, true: 成功)</returns>
        public static bool OpenOraSchema()
        {
            bool ret;

            string user = Common.DbConfig[Common.DB_CONFIG_EM].User; // ユーザー

            // パスワード復号化
            var dpc = new DecryptPasswordClass();
            dpc.DecryptPassword(Common.DbConfig[Common.DB_CONFIG_EM].EncPasswd, out string decPasswd);

            // データソース
            string ds = "(DESCRIPTION="
                        + "(ADDRESS="
                          + "(PROTOCOL=" + Common.DbConfig[Common.DB_CONFIG_EM].Protocol + ")"
                          + "(HOST=" + Common.DbConfig[Common.DB_CONFIG_EM].Host + ")"
                          + "(PORT=" + Common.DbConfig[Common.DB_CONFIG_EM].Port + ")"
                        + ")"
                        + "(CONNECT_DATA="
                          + "(SERVICE_NAME=" + Common.DbConfig[Common.DB_CONFIG_EM].ServiceName + ")"
                        + ")"
                      + ")";  // Oracle Client を使用せず直接接続する

            // Oracle 接続文字列を組み立てる
            string connectString = "User Id=" + user + ";"
                                 + "Password=" + decPasswd + ";"
                                 + "Data Source=" + ds + ";"
                                 + "Pooling=true";
            try
            {
                oraCnn = new OracleConnection(connectString);

                // Oracle へのコネクションの確立
                oraCnn.Open();
                ret = true;
            }
            catch
            {
                // 接続を閉じる
                DBAccessor.CloseOraSchema();
                ret = false;
            }
            return ret;
        }

        /// <summary>
        /// Oracle データベース スキーマからの切断
        /// </summary>
        /// <param name="oraCnn">Oracle データベースへの接続クラス</param>
        public static void CloseOraSchema()
        {
            if (oraCnn?.State == System.Data.ConnectionState.Open)
            {
                oraCnn.Close();
                oraCnn.Dispose();
            }
            oraCnn = null;
        }
        
        /// <summary>
        /// 従業員確認 (KM0010 従業員マスタ)
        /// </summary>
        /// <returns>権限あり</returns>
        public static bool IsAuthrizedEMPUser(string userid)
        {
            bool ret = false;

            // DB接続
            if (oraCnn is null) OpenOraSchema();

            try
            {
                string sql = "SELECT EMPNO, ACTIVE, NAME "
                        + "FROM "
                        + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM0010 "
                        + "WHERE "
                        + "EMPNO = '" + userid + "'";
                using OracleCommand myCmd = new(sql, oraCnn);
                using OracleDataAdapter myDa = new(myCmd);
                var myDt = new DataTable();
                // 結果取得
                myDa.Fill(myDt);
                if (myDt.Rows.Count == 0)
                {
                    MessageBox.Show("従業員番号が存在しません．", "認証", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    ret = false;
                }
                else if (myDt.Rows[0]["ACTIVE"].ToString() == "0")
                {
                    MessageBox.Show("有効な従業員番号ではありません．", "認証", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    ret = false;
                }
                else
                {
                    Common.UserName = myDt.Rows[0]["NAME"].ToString();
                    ret = true;
                }
            }
            catch (Exception e)
            {
                MessageBox.Show("プログラムで異常が発生しました．\n" + e.Message, "認証", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ret = false;
            }
            // 接続を閉じる
            DBAccessor.CloseOraSchema();
            return ret;
        }

        /// <summary>
        /// EM マスタ読み込みデータストアへセット (KM5010 作業グループマスタ)
        /// </summary>
        /// <returns>権限あり</returns>
        public static bool ReadKM5010()
        {
            bool ret = false;
            try
            {
                if (oraCnn is null) OpenOraSchema();
                string sql= "SELECT "
                    + "a.ODCD "
                    + ", a.WKGRCD "
                    + ", a.WKGRNM "
                    + ", nvl(m.ODRNM, a.WKGRNM) as ODRNM " // ボタン名称に使用している
                    + "FROM "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5010 a "
                    + "LEFT OUTER JOIN "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".M0300 m "
                    + "on a.ODCD=m.ODCD "
                    + "ORDER BY a.ODCD, a.WKGRCD"
                    ;
                using OracleCommand myCmd = new(sql, oraCnn);
                using OracleDataAdapter myDa = new(myCmd);
                DataStore.dtKM5010kai = new DataTable();
                myDa.Fill(DataStore.dtKM5010kai);
                // 列の追加
                DataStore.dtKM5010kai.Columns.Add("CHECKED", typeof(bool));
                DataStore.dtKM5010kai.Columns.Add("SORTORDER1", typeof(string));
                DataStore.dtKM5010kai.Columns.Add("SORTORDER2", typeof(string));
                DataStore.dtKM5010kai.Columns.Add("TANNAME", typeof(string));
                DataStore.dtKM5010kai.Columns.Add("AVA", typeof(string));
                DataStore.dtKM5010kai.Columns.Add("STARTTIME", typeof(string));
                DataStore.dtKM5010kai.Columns.Add("DANDORI", typeof(int));
                DataStore.dtKM5010kai.Columns.Add("EXCELNAME", typeof(string));
                DataStore.dtKM5010kai.Columns.Add("FULLPATH", typeof(string));
                // 主キーを設定して検索に使用
                DataStore.dtKM5010kai.PrimaryKey =
                [
                    DataStore.dtKM5010kai.Columns["ODCD"],
                    DataStore.dtKM5010kai.Columns["WKGRCD"]
                ];
                // 追加した列に対して初期化を設定
                foreach (DataRow row in DataStore.dtKM5010kai.Rows)
                {
                    row["CHECKED"] = false;
                    row["TANNAME"] = string.Empty;
                    row["AVA"] = string.Empty;
                    row["STARTTIME"] = string.Empty;
                    row["DANDORI"] = 0;
                    row["EXCELNAME"] = string.Empty;
                    row["FULLPATH"] = string.Empty;
                }
                ret = true;
            }
            catch (Exception ex)
            {
                // エラー
                string msg = "Exception Source = " + ex.Source + ", Message = " + ex.Message;
                MessageBox.Show(msg);
            }
            return ret;
        }

        /// <summary>
        /// EM マスタ読み込み (KM5020 段取りマスタ)
        /// </summary>
        public static bool ReadKM5020(ref DataTable dt, string odcd, string wkgrcd)
        {
            bool ret = false;
            try
            {
                if (oraCnn is null) OpenOraSchema();
                string sql = "SELECT * FROM "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5020 "
                    + $"WHERE ODCD = '{odcd}' and WKGRCD like '{wkgrcd}' "
                    + "ORDER BY HMCD, WKSEQ";
                using OracleCommand myCmd = new(sql, oraCnn);
                using OracleDataAdapter myDa = new(myCmd);
                myDa.Fill(dt);
                ret = true;
            }
            catch (Exception ex)
            {
                // エラー
                string msg = "Exception Source = " + ex.Source + ", Message = " + ex.Message;
                MessageBox.Show(msg);
            }
            return ret;
        }

        /// <summary>
        /// EM マスタ読み込み (KM5020 標準作業時間マスタ)（品番でグルーピングし受注リストで使用）
        /// </summary>
        public static bool ReadKM5020GroupBy(ref DataTable dt, string odcd, string wkgrcd)
        {
            bool ret = false;
            try
            {
                if (oraCnn is null) OpenOraSchema();
                string sql = "SELECT ODCD, WKGRCD, HMCD"
                    + ", LISTAGG(WORK, ',') WITHIN GROUP (ORDER BY WKSEQ) as WORK "
                    + ", sum(SETUPTMMP) as SETUPTMMP "
                    + "FROM "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5020 "
                    + $"WHERE ODCD = '{odcd}' and WKGRCD like '{wkgrcd}' "
                    + "GROUP BY ODCD, WKGRCD, HMCD";
                using OracleCommand myCmd = new(sql, oraCnn);
                using OracleDataAdapter myDa = new(myCmd);
                myDa.Fill(dt);
                ret = true;
            }
            catch (Exception ex)
            {
                // エラー
                string msg = "Exception Source = " + ex.Source + ", Message = " + ex.Message;
                MessageBox.Show(msg);
            }
            return ret;
        }

        /// <summary>
        /// EM マスタ読み込み (KM5030 標準作業時間マスタ)
        /// </summary>
        public static bool ReadKM5030(ref DataTable dt, string odcd, string wkgrcd)
        {
            bool ret = false;
            try
            {
                if (oraCnn is null) OpenOraSchema();
                string sql = "SELECT * FROM "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5030 "
                    + $"WHERE ODCD = '{odcd}' and WKGRCD like '{wkgrcd}' "
                    + "ORDER BY HMCD, WKSEQ";
                using OracleCommand myCmd = new(sql, oraCnn);
                using OracleDataAdapter myDa = new(myCmd);
                myDa.Fill(dt);
                ret = true;
            }
            catch (Exception ex)
            {
                // エラー
                string msg = "Exception Source = " + ex.Source + ", Message = " + ex.Message;
                MessageBox.Show(msg);
            }
            return ret;
        }

        /// <summary>
        /// EM マスタ読み込み (KM5030 標準作業時間マスタ)（品番でグルーピングし受注リストで使用）
        /// </summary>
        public static bool ReadKM5030GroupBy(ref DataTable dt, string odcd, string wkgrcd)
        {
            bool ret = false;
            try
            {
                if (oraCnn is null) OpenOraSchema();
                string sql = "SELECT ODCD, WKGRCD, HMCD"
                    + ", sum(CT) as CT "
                    + "FROM "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5030 "
                    + $"WHERE ODCD = '{odcd}' and WKGRCD like '{wkgrcd}' "
                    + "GROUP BY ODCD, WKGRCD, HMCD";
                using OracleCommand myCmd = new(sql, oraCnn);
                using OracleDataAdapter myDa = new(myCmd);
                myDa.Fill(dt);
                ret = true;
            }
            catch (Exception ex)
            {
                // エラー
                string msg = "Exception Source = " + ex.Source + ", Message = " + ex.Message;
                MessageBox.Show(msg);
            }
            return ret;
        }

        /// <summary>
        /// EM マスタ読み込み (KM5030 標準作業時間マスタ、KM5020 段取りマスタ)
        /// </summary>
        public static bool ReadKM502030(ref DataTable dt, string odcd, string wkgrcd)
        {
            return false;
        }

        /// <summary>
        /// EM マスタ読み込み (KM5030 標準作業時間マスタ、KM5020 段取りマスタ)
        /// </summary>
        public static bool ReadKM50305020(ref DataTable dt, string odcd, string wkgrcd)
        {
            bool ret = false;
            try
            {
                if (oraCnn is null) OpenOraSchema();

                // Oracle版の string.Join サンプルを取っておく
                //   LISTAGG(b.WORK, ',') WITHIN GROUP (ORDER BY b.WKSEQ) as \"段取内容\" "

                string sql = "SELECT a.HMCD as \"品番\", a.VALDTF as \"適用開始日\" "
                    + ", a.WKSEQ \"順序\" "
                    + ", a.CT "
                    + ", b.WORK as \"段取内容\" "
                    + ", nvl(b.SETUPTMMP,0) as \"段取時間\" "
                    + "FROM "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5030 a left outer join "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5020 b on "
                    + "a.ODCD=b.ODCD and a.WKGRCD=b.WKGRCD and a.HMCD=b.HMCD and a.VALDTF=b.VALDTF and a.WKSEQ=b.WKSEQ "
                    + $"WHERE a.ODCD = '{odcd}' and a.WKGRCD like '{wkgrcd}' "
                    + "ORDER BY a.HMCD,a.VALDTF,a.WKSEQ";
                using OracleCommand myCmd = new(sql, oraCnn);
                using OracleDataAdapter myDa = new(myCmd);
                myDa.Fill(dt);
                ret = true;
            }
            catch (Exception ex)
            {
                // エラー
                string msg = "Exception Source = " + ex.Source + ", Message = " + ex.Message;
                MessageBox.Show(msg);
            }
            return ret;
        }

        /// <summary>
        /// EM マスタ更新 (KM5020 段取りマスタ)
        /// </summary>
        public static bool SaveKM5020(ref DataTable dt)
        {
            bool ret = false;
            using OracleTransaction txn = oraCnn.BeginTransaction();
            try
            {
                DataTable dtUpdate = new();
                using (OracleDataAdapter adapter = new())
                {
                    string sql = "SELECT * FROM "
                        + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5020" + " "
                        + "WHERE ROWNUM < 1";
                    adapter.SelectCommand = new OracleCommand(sql, oraCnn);
                    using var buider = new OracleCommandBuilder(adapter);
                    // 全件読み込み
                    adapter.Fill(dtUpdate);
                    adapter.Update(dt);
                }
                txn.Commit();
                dt.AcceptChanges();
                ret = true;
            }
            catch (Exception ex)
            {
                txn.Rollback();
                MessageBox.Show("更新に失敗しました．\n" + ex.Message);
            }
            return ret;
        }

        /// <summary>
        /// EM マスタ更新 (KM5030 標準作業時間マスタ)
        /// </summary>
        public static bool SaveKM5030(ref DataTable dt)
        {
            bool ret = false;
            using OracleTransaction txn = oraCnn.BeginTransaction();
            try
            {
                DataTable dtUpdate = new();
                using (OracleDataAdapter adapter = new())
                {
                    string sql = "SELECT * FROM "
                        + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5030" + " "
                        + "WHERE ROWNUM < 1";
                    adapter.SelectCommand = new OracleCommand(sql, oraCnn);
                    using var buider = new OracleCommandBuilder(adapter);
                    // 全件読み込み
                    adapter.Fill(dtUpdate);
                    adapter.Update(dt);
                }
                txn.Commit();
                dt.AcceptChanges();
                ret = true;
            }
            catch (Exception ex)
            {
                txn.Rollback();
                MessageBox.Show("更新に失敗しました．\n" + ex.Message);
            }
            return ret;
        }

        /// <summary>
        /// EM マスタ読み込みデータストアへセット (M300 手配先マスタ)
        /// </summary>
        public static bool ReadM300()
        {
            bool ret = false;
            try
            {
                if (oraCnn is null) OpenOraSchema();
                string sql = "select a.ODCD, nvl(m.ODRNM, a.WKGRNM) as ODRNM "
                    + "from ("
                        + "select ODCD, listagg(WKGRNM, ',') as WKGRNM from "
                        + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".KM5010 group by ODCD "
                    + ") a left outer join "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".M0300 m "
                    + "on m.ODCD=a.ODCD "
                    + "ORDER BY a.ODCD";
                using OracleCommand myCmd = new(sql, oraCnn);
                using OracleDataAdapter myDa = new(myCmd);
                DataTable dt = new();
                myDa.Fill(dt);
                var map = dt.AsEnumerable().ToDictionary(row => row[0].ToString(), row => row[1].ToString());
                DataStore.M0300Map = map;

                ret = true;
            }
            catch (Exception ex)
            {
                // エラー
                string msg = "Exception Source = " + ex.Source + ", Message = " + ex.Message;
                MessageBox.Show(msg);
            }
            return ret;
        }

        /// <summary>
        /// EM 手配ファイルを読み込み作業標準マスタにない品番を返却
        /// </summary>
        /// <returns>DataTable</returns>
        public static bool ReadD0410ConvertToMaster(ref DataTable dt, OdCdSetting s, string opt = "")
        {
            bool ret = false;
            string sql = string.Empty;
            try
            {
                // 特別処理
                string odcdin =
                    (opt == "EWUBEND") ? "('60420','60430')" :
                    (opt == "HB&油B") ? "('6032X')" :
                    (opt == "ｼﾞ炉") ? "('60720','60708')" :
                    $"'{s.OdCd}'";

                string p = DateTime.Now.AddYears(-2).ToString("yyMM");
                sql = "select HMCD from "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".D0410 a "
                    + $"WHERE ODRNO > '{p}000000' and ODCD in {odcdin} and KTCD like '{s.KtCd}' "
                    + $"and not exists(select 1 from KM5030 m where ODCD in {odcdin} and KTCD like '{s.KtCd}' and m.HMCD=a.HMCD) "
                    + "group by HMCD order by HMCD";
                using (OracleCommand myCmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter myDa = new(myCmd);
                    myDa.Fill(dt);
                }
                ret = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(sql + "\n" + ex.Message);
            }
            return ret;
        }

        /// <summary>
        /// EM 手配日程ファイルを読み込み作業標準マスタにない品番を返却
        /// </summary>
        /// <returns>DataTable</returns>
        public static bool ReadD0440ConvertToMaster(ref DataTable dt, string odcd, string ktcd)
        {
            bool ret = false;
            string sql = string.Empty;
            try
            {
                sql = "select HMCD from "
                    + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".D0440 a "
                    + $"WHERE ODCD = '{odcd}' and KTCD like '{ktcd}' "
                    + $"and not exists(select 1 from KM5030 m where ODCD='{odcd}' and KTCD like '{ktcd}' and m.HMCD=a.HMCD) "
                    + "group by HMCD order by HMCD";
                using (OracleCommand myCmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter myDa = new(myCmd);
                    myDa.Fill(dt);
                }
                ret = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(sql + "\n" + ex.Message);
            }
            return ret;
        }

        /// <summary>
        /// EM 手配ファイルを読み込みPivotテーブルを作成し返却
        /// </summary>
        /// <returns>DataTable</returns>
        public static bool ReadD0410Pivot(ref DataTable dt, OdCdSetting s, string opt = "")
        {
            bool ret = false;
            string sql = string.Empty;
            try
            {
                if (oraCnn is null) OpenOraSchema();
                // 特別処理
                string odcdin = 
                    (opt == "EWUBEND") ? "('60420','60430')" :
                    (opt == "HB&油B") ? "('6032X')" :
                    (opt == "ｼﾞ炉") ? "('60720','60708')" :
                    $"'{s.OdCd}'";

                // trunc(sysdate)前後の7営業日を取得して FROM ～ TO を決める
                DataTable fromtoDt = new();
                sql = "with plusrec as ( "
                        + "select YMD from s0820 where caltyp='00001' and wkkbn='1' "
                        + "and ymd between trunc(sysdate) and sysdate + 30 order by YMD asc "
                    + "), "
                    + "minusrec as ( "
                        + "select YMD from s0820 where caltyp='00001' and wkkbn='1' "
                        + "and ymd between sysdate - 30 and trunc(sysdate) order by YMD desc "
                    + ") "
                    + "select to_char(min(YMD),'YYYY-MM-DD') as FROMDT "
                    + ", to_char(max(YMD),'YYYY-MM-DD') as TODT from "
                    + "( "
                        + "select YMD from minusrec where rownum <= 8 "
                        + "union  "
                        + "select YMD from plusrec where rownum <= 8 "
                    + ")";
                using (OracleCommand myCmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter myDa = new(myCmd);
                    myDa.Fill(fromtoDt);
                }
                string from = fromtoDt.Rows[0]["FROMDT"].ToString();
                string to = fromtoDt.Rows[0]["TODT"].ToString();

                // Pivotテーブル用の列ヘッダーを取得
                // 「行番号、YMD(YYYY-MM-DD)、MD(MM/DD)」
                DataTable headerDt = new();
                sql = "select ROW_NUMBER() OVER(ORDER BY EDDT) AS 行番号 "
                    + ", to_char(eddt, 'yyyy-MM-dd') as YMD, to_char(eddt, 'mm/dd') as MD "
                    + "from ( "
                        + "select EDDT from "
                        + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".D0410 "
                        + $"where EDDT between '{from}' and '{to}' "
                        + $"and ODCD in {odcdin} and KTCD like '{s.KtCd}' and ODRSTS in ('2', '3') "
                        + "and ODRNO > to_char(sysdate - 90, 'YYMM') || '000000' "
                    + "group by EDDT)";
                using (OracleCommand myCmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter myDa = new(myCmd);
                    myDa.Fill(headerDt);
                }


                // Pivot IN 句の作成
                // 例）DATE '2026-03-18' AS '3/18' 
                var conditions = new List<string>();
                foreach (DataRow row in headerDt.Rows)
                {
                    string cond = $"DATE '{row["YMD"]}' as \"{row["MD"]}\"";
                    conditions.Add(cond);
                }
                string pivotList = string.Join(",", conditions);
                if (conditions.Count == 0) pivotList = "DATE '2999-12-31' AS \"12/31\" ";

                // Case When 句の作成
                // 例）when '3/18' is not null then 1
                conditions = [];
                foreach (DataRow row in headerDt.Rows)
                {
                    string cond = $"when \"{row["MD"]}\" is not null then {row["行番号"]}";
                    conditions.Add(cond);
                }
                string casewhenList = string.Join(" ", conditions) + " ";
                if (conditions.Count == 0) casewhenList = "when \"12/31\" is not null then 1 ";


                // 6032X:HB&油Bの追加条件（特別処理）
                string condition6032X = string.Empty;
                if (s.OdCd.StartsWith("6032X"))
                {
                    condition6032X = "and a.HMCD in (select HMCD from "
                        + $"{Common.DbConfig[Common.DB_CONFIG_EM].Schema}.KM5020 where ODCD='{s.OdCd}') ";
                }

                // 6072X:ｼﾞ炉の追加条件（特別処理）
                string condition6072X = string.Empty;
                if (s.OdCd.StartsWith("6072X"))
                {
                    condition6072X = "and a.HMCD in (select HMCD from "
                        + $"{Common.DbConfig[Common.DB_CONFIG_EM].Schema}.KM5020 where ODCD='{s.OdCd}') ";
                }

                // 実際の取得
                sql =
                    "WITH pivot as ( "
                        + "SELECT * "
                        + "FROM ( "
                            + "SELECT "
                                + "a.HMCD as 品番, a.ODCD, a.KTCD, m50.HMRNM as 品目略称, m51.KTSEQ"
                                + ", m51.WKNOTE as 作業内容, m51.WKCOMMENT as 作業注釈"
                                + ", TRUNC(a.EDDT) AS 手配日, a.ODRQTY - a.JIQTY as ODRQTY "
                            + "FROM "
                                + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".D0410 a, "
                                + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".M0500 m50, "
                                + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".M0510 m51 "
                            + "WHERE "
                                + "m50.HMCD = a.HMCD "
                                + "and m51.HMCD = a.HMCD "
                                + "and m51.ODCD = a.ODCD and m51.KTCD = a.KTCD and m51.VALDTF = "
                                    + "(select max(VALDTF) from M0510 where HMCD=a.HMCD and ODCD=a.ODCD and KTCD=a.KTCD) "
                                + "and a.EDDT between sysdate - 30 and sysdate + 30 "
                                + $"and a.ODCD in {odcdin} and a.KTCD like '{s.KtCd}' and a.ODRSTS in ('2', '3') "
                                + "and a.ODRNO > to_char(sysdate - 90, 'YYMM') || '000000' "
                                + condition6032X
                                + condition6072X
                        + ") src "
                        + "PIVOT ( "
                            + "SUM(ODRQTY) "
                            + "FOR 手配日 IN ( "
                                + pivotList
                            + ") "
                        + ") "
                    + ") "
                    + "select "
                        + "case "
                        + casewhenList
                        + "else 9 end as 優先度 "
                        + ", pivot.* "
                    + "from pivot "
                    + "ORDER BY pivot.品番";
                using (OracleCommand myCmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter myDa = new(myCmd);
                    myDa.Fill(dt);
                    ret = true;
                }
            }
            catch (Exception ex)
            {
                // エラー
                string msg = "Exception Source = " + ex.Source + ", Message = " + ex.Message;
                MessageBox.Show(msg + "\n" + sql);
            }
            return ret;
        }

        /// <summary>
        /// EM 手配日程ファイルを読み込みPivotテーブルを作成し返却
        /// </summary>
        /// <returns>DataTable</returns>
        public static bool ReadD0440Pivot(ref DataTable dt, OdCdSetting s)
        {
            bool ret = false;
            string sql = string.Empty;
            try
            {
                if (oraCnn is null) OpenOraSchema();
                // trunc(sysdate)前7～後5営業日を取得して FROM ～ TO を決める
                DataTable fromtoDt = new();
                sql = "with plusrec as ( "
                        + "select YMD from s0820 where caltyp='00001' and wkkbn='1' "
                        + "and ymd between trunc(sysdate) and sysdate + 30 order by YMD asc "
                    + "), "
                    + "minusrec as ( "
                        + "select YMD from s0820 where caltyp='00001' and wkkbn='1' "
                        + "and ymd between sysdate - 30 and trunc(sysdate) order by YMD desc "
                    + ") "
                    + "select to_char(min(YMD),'YYYY-MM-DD') as FROMDT "
                    + ", to_char(max(YMD),'YYYY-MM-DD') as TODT from "
                    + "( "
                        + "select YMD from minusrec where rownum <= 8 "
                        + "union  "
                        + "select YMD from plusrec where rownum <= 6 "
                    + ")";
                using (OracleCommand myCmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter myDa = new(myCmd);
                    myDa.Fill(fromtoDt);
                }
                string from = fromtoDt.Rows[0]["FROMDT"].ToString();
                string to = fromtoDt.Rows[0]["TODT"].ToString();

                // Pivotテーブル用の列ヘッダーを取得
                // 「行番号、YMD(YYYY-MM-DD)、MD(MM/DD)」
                DataTable headerDt = new();
                sql = "select ROW_NUMBER() OVER(ORDER BY EDDT) AS 行番号 "
                    + ", to_char(eddt, 'yyyy-MM-dd') as YMD, to_char(eddt, 'mm/dd') as MD "
                    + "from ( "
                        + "select EDDT from "
                        + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".D0440 "
                        + $"where EDDT between '{from}' and '{to}' "
                        + $"and ODCD = '{s.OdCd}' and KTCD like '{s.KtCd}' and ODRSTS in ('2', '3') "
                    + "group by EDDT)";
                using (OracleCommand myCmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter myDa = new(myCmd);
                    myDa.Fill(headerDt);
                }


                // Pivot IN 句の作成
                // 例）DATE '2026-03-18' AS '3/18' 
                var conditions = new List<string>();
                foreach (DataRow row in headerDt.Rows)
                {
                    string cond = $"DATE '{row["YMD"]}' as \"{row["MD"]}\"";
                    conditions.Add(cond);
                }
                string pivotList = string.Join(",", conditions);
                if (conditions.Count == 0) pivotList = "DATE '2999-12-31' AS \"12/31\" ";

                // Case When 句の作成
                // 例）when '3/18' is not null then 1
                conditions = [];
                foreach (DataRow row in headerDt.Rows)
                {
                    string cond = $"when \"{row["MD"]}\" is not null then {row["行番号"]}";
                    conditions.Add(cond);
                }
                string casewhenList = string.Join(" ", conditions) + " ";
                if (conditions.Count == 0) casewhenList = "when \"12/31\" is not null then 1 ";

                // 実際の取得
                sql =
                    "WITH pivot as ( "
                        + "SELECT * "
                        + "FROM ( "
                            + "SELECT "
                                + "a.HMCD as 品番, a.ODCD, a.KTCD, m50.HMRNM as 品目略称, m51.KTSEQ"
                                + ", m51.WKNOTE as 作業内容, m51.WKCOMMENT as 作業注釈"
                                + ", TRUNC(a.EDDT) AS 手配日, a.ODRQTY - a.JIQTY as ODRQTY "
                            + "FROM "
                                + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".D0440 a, "
                                + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".M0500 m50, "
                                + Common.DbConfig[Common.DB_CONFIG_EM].Schema + ".M0510 m51 "
                            + "WHERE "
                                + "m50.HMCD = a.HMCD "
                                + "and m51.HMCD = a.HMCD "
                                + "and m51.ODCD = a.ODCD and m51.KTCD = a.KTCD and m51.VALDTF = "
                                    + "(select max(VALDTF) from M0510 where HMCD=a.HMCD and ODCD=a.ODCD and KTCD=a.KTCD) "
                                + "and a.EDDT between sysdate - 30 and sysdate + 30 "
                                + $"and a.ODCD = '{s.OdCd}' and a.KTCD like '{s.KtCd}' and a.ODRSTS in ('2', '3') "
                        + ") src "
                        + "PIVOT ( "
                            + "SUM(ODRQTY) "
                            + "FOR 手配日 IN ( "
                                + pivotList
                            + ") "
                        + ") "
                    + ") "
                    + "select "
                        + "case "
                        + casewhenList
                        + "else 9 end as 優先度 "
                        + ", pivot.* "
                    + "from pivot "
                    + "ORDER BY pivot.品番";
                using (OracleCommand myCmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter myDa = new(myCmd);
                    myDa.Fill(dt);
                    ret = true;
                }
            }
            catch (Exception ex)
            {
                // エラー
                string msg = "Exception Source = " + ex.Source + ", Message = " + ex.Message;
                MessageBox.Show(msg + "\n" + sql);
            }
            return ret;
        }

        /// <summary>
        /// EM 在庫情報取得
        /// dtD0410のデータから自工程の在庫情報と前工程の在庫情報を取得
        /// </summary>
        public static bool ReadD0520FromPrevious(ref DataTable dtD0410, ref DataTable dtD0520)
        {
            bool ret = false;
            string sql = string.Empty;
            try
            {
                // 空のデータテーブルを作成
                dtD0520.Columns.Add("HMCD", typeof(string));
                dtD0520.Columns.Add("MZAIQTY", typeof(int));
                dtD0520.Columns.Add("ZAIQTY", typeof(int));

                // 条件作成
                // ①工程SEQが初工程(10)の場合
                // ②工程SEQが初工程(10)以外の場合
                List<string> s10 = [];
                List<string> s20 = [];
                foreach (DataRow dr in dtD0410.Rows)
                {
                    if (dr["KTSEQ"].ToIntOrDefault() == 10)
                    {
                        s10.Add(string.Concat("'", dr["品番"].ToString(), dr["KTCD"].ToString(), dr["ODCD"].ToString(), "'"));
                    }
                    else
                    {
                        s20.Add(string.Concat("'", dr["品番"].ToString(), dr["KTCD"].ToString(), dr["ODCD"].ToString(), "'"));
                    }
                }
                string conditions10 = string.Concat("(", string.Join(",", s10), ")");
                string conditions20 = string.Concat("(", string.Join(",", s20), ")");
                // 初工程(SEQ=10)の場合は、M0520子品番の在庫(KTCD is null)を取得
                if (s10.Count > 0)
                {
                    string sql10 =
                        "select target.HMCD, min(mz.ZAIQTY) as MZAIQTY, min(z.ZAIQTY) as ZAIQTY from " +
                        "(" +
                            $"select a.HMCD, a.VALDTF, a.KTSEQ, a.KTCD from m0510 a where a.HMCD || a.KTCD || a.ODCD in {conditions10} " +
                            "and a.valdtf = (select max(valdtf) from m0510 where hmcd = a.hmcd) " +
                        ") target " +
                        "left outer join D0520 z on z.HMCD = target.HMCD and z.KTCD = target.KTCD, " +
                        "m0520 maekt " +
                        "left outer join D0520 mz on mz.HMCD = maekt.KOHMCD and mz.KTCD is null " +
                        "where maekt.OYAHMCD = target.HMCD " +
                        "group by target.HMCD";
                    sql = sql10;
                    using (OracleCommand cmd = new(sql10, oraCnn))
                    {
                        using OracleDataAdapter da = new(cmd);
                        da.Fill(dtD0520);
                    }
                }
                // 2工程目以降の場合は、M0510前工程の在庫(KTCD = 前工程コード)を取得
                if (s20.Count > 0)
                {
                    string sql20 =
                        "with VIRTUALTBL as (" +
                        "select target.HMCD, maekt.KTSEQ, mz.ZAIQTY as MZAIQTY, z.ZAIQTY from " +
                        "(" +
                            "select a.HMCD, a.VALDTF, a.KTSEQ, a.KTCD from M0510 a where " +
                            $"a.HMCD || a.KTCD || a.ODCD in {conditions20}" +
                            "and a.VALDTF = (select max(b.valdtf) from m0510 b where b.hmcd=a.hmcd) " +
                        ") target " +
                        "left outer join D0520 z on z.HMCD = target.HMCD and z.KTCD = target.KTCD " +
                        "left outer join M0510 maekt on " +
                            "maekt.HMCD = target.HMCD and " +
                            "maekt.VALDTF = target.VALDTF and " +
                            "maekt.KTSEQ < target.KTSEQ and " +
                            "maekt.JIKBN = '1' " +
                        "left outer join D0520 mz on mz.HMCD = maekt.HMCD and mz.KTCD = maekt.KTCD" +
                        ") select * from VIRTUALTBL c where c.KTSEQ=" +
                        "(select max(KTSEQ) from VIRTUALTBL d where d.hmcd=c.HMCD)";
                    sql = sql20;
                    using (OracleCommand cmd = new(sql20, oraCnn))
                    {
                        using OracleDataAdapter da = new(cmd);
                        DataTable dt2 = new();
                        da.Fill(dt2);
                        dtD0520.Merge(dt2);
                    }
                }
                ret = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(sql + "\n" + ex.Message);
            }
            return ret;
        }

        /// <summary>
        /// BE工程の EM 在庫情報取得
        /// DataGridViewPlanから自工程の在庫情報と前工程の在庫情報を取得
        /// </summary>
        public static bool ReadD0520FromPreviousBE(ref DataTable dtD0520, string hinbanIn)
        {
            bool ret = false;
            string sql = string.Empty;
            try
            {
                // 空のデータテーブルを作成
                dtD0520.Columns.Add("HMCD", typeof(string));
                dtD0520.Columns.Add("MZAIQTY", typeof(int));
                dtD0520.Columns.Add("ZAIQTY", typeof(int));

                // 入力データを作成
                DataTable dt = new();
                sql = "select a.HMCD as 品番, a.KTSEQ, a.KTCD, a.ODCD "
                    + "from M0510 a "
                    + "where a.HMCD || a.ODCD in (" + hinbanIn + ") "
                    + "and a.KTCD like 'BE%' "
                    + "and a.VALDTF = (select max(tmp.VALDTF) from M0510 tmp where tmp.HMCD=a.HMCD)";
                using (OracleCommand cmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter da = new(cmd);
                    da.Fill(dt);
                }

                // 条件作成
                // ①工程SEQが初工程(10)の場合
                // ②工程SEQが初工程(10)以外の場合
                List<string> s10 = [];
                List<string> s20 = [];
                foreach (DataRow dr in dt.Rows)
                {
                    if (dr["KTSEQ"].ToIntOrDefault() == 10)
                    {
                        s10.Add(string.Concat("'", dr["品番"].ToString(), dr["KTCD"].ToString(), dr["ODCD"].ToString(), "'"));
                    }
                    else
                    {
                        s20.Add(string.Concat("'", dr["品番"].ToString(), dr["KTCD"].ToString(), dr["ODCD"].ToString(), "'"));
                    }
                }
                string conditions10 = string.Concat("(", string.Join(",", s10), ")");
                string conditions20 = string.Concat("(", string.Join(",", s20), ")");
                // 初工程(SEQ=10)の場合は、M0520子品番の在庫(KTCD is null)を取得
                if (s10.Count > 0)
                {
                    string sql10 =
                        "select target.HMCD, min(mz.ZAIQTY) as MZAIQTY, min(z.ZAIQTY) as ZAIQTY from " +
                        "(" +
                            $"select a.HMCD, a.VALDTF, a.KTSEQ, a.KTCD from m0510 a where a.HMCD || a.KTCD || a.ODCD in {conditions10} " +
                            "and a.valdtf = (select max(valdtf) from m0510 where hmcd = a.hmcd) " +
                        ") target " +
                        "left outer join D0520 z on z.HMCD = target.HMCD and z.KTCD = target.KTCD, " +
                        "m0520 maekt " +
                        "left outer join D0520 mz on mz.HMCD = maekt.KOHMCD and mz.KTCD is null " +
                        "where maekt.OYAHMCD = target.HMCD " +
                        "group by target.HMCD";
                    sql = sql10;
                    using (OracleCommand cmd = new(sql10, oraCnn))
                    {
                        using OracleDataAdapter da = new(cmd);
                        da.Fill(dtD0520);
                    }
                }
                // 2工程目以降の場合は、M0510前工程の在庫(KTCD = 前工程コード)を取得
                if (s20.Count > 0)
                {
                    string sql20 =
                        "with VIRTUALTBL as (" +
                        "select target.HMCD, maekt.KTSEQ, mz.ZAIQTY as MZAIQTY, z.ZAIQTY from " +
                        "(" +
                            "select a.HMCD, a.VALDTF, a.KTSEQ, a.KTCD from M0510 a where " +
                            $"a.HMCD || a.KTCD || a.ODCD in {conditions20}" +
                            "and a.VALDTF = (select max(b.valdtf) from m0510 b where b.hmcd=a.hmcd) " +
                        ") target " +
                        "left outer join D0520 z on z.HMCD = target.HMCD and z.KTCD = target.KTCD " +
                        "left outer join M0510 maekt on " +
                            "maekt.HMCD = target.HMCD and " +
                            "maekt.VALDTF = target.VALDTF and " +
                            "maekt.KTSEQ < target.KTSEQ and " +
                            "maekt.JIKBN = '1' " +
                        "left outer join D0520 mz on mz.HMCD = maekt.HMCD and mz.KTCD = maekt.KTCD" +
                        ") select * from VIRTUALTBL c where c.KTSEQ=" +
                        "(select max(KTSEQ) from VIRTUALTBL d where d.hmcd=c.HMCD)";
                    sql = sql20;
                    using (OracleCommand cmd = new(sql20, oraCnn))
                    {
                        using OracleDataAdapter da = new(cmd);
                        DataTable dt2 = new();
                        da.Fill(dt2);
                        dtD0520.Merge(dt2);
                    }
                }
                ret = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(sql + "\n" + ex.Message);
            }
            return ret;
        }

        /// <summary>
        /// 手配先コードに紐つく品番一覧の EM 在庫情報取得
        /// DataGridViewPlanから自工程の在庫情報と前工程の在庫情報を取得
        /// </summary>
        public static bool ReadD0520FromPreviousODCD(ref DataTable dtD0520, string hinbanIn, string odcd)
        {
            bool ret = false;
            string sql = string.Empty;
            try
            {
                // 空のデータテーブルを作成
                dtD0520.Columns.Add("HMCD", typeof(string));
                dtD0520.Columns.Add("MZAIQTY", typeof(int));
                dtD0520.Columns.Add("ZAIQTY", typeof(int));

                // 入力データを作成
                DataTable dt = new();
                sql = "select a.HMCD as 品番, a.KTSEQ, a.KTCD, a.ODCD "
                    + "from M0510 a "
                    + "where a.HMCD || a.ODCD in (" + hinbanIn + ") "
                    + $"and a.ODCD like '{odcd}' "
                    + "and a.VALDTF = (select max(tmp.VALDTF) from M0510 tmp where tmp.HMCD=a.HMCD)";
                using (OracleCommand cmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter da = new(cmd);
                    da.Fill(dt);
                }

                // 条件作成
                // ①工程SEQが初工程(10)の場合
                // ②工程SEQが初工程(10)以外の場合
                List<string> s10 = [];
                List<string> s20 = [];
                foreach (DataRow dr in dt.Rows)
                {
                    if (dr["KTSEQ"].ToIntOrDefault() == 10)
                    {
                        s10.Add(string.Concat("'", dr["品番"].ToString(), dr["KTCD"].ToString(), dr["ODCD"].ToString(), "'"));
                    }
                    else
                    {
                        s20.Add(string.Concat("'", dr["品番"].ToString(), dr["KTCD"].ToString(), dr["ODCD"].ToString(), "'"));
                    }
                }
                string conditions10 = string.Concat("(", string.Join(",", s10), ")");
                string conditions20 = string.Concat("(", string.Join(",", s20), ")");
                // 初工程(SEQ=10)の場合は、M0520子品番の在庫(KTCD is null)を取得
                if (s10.Count > 0)
                {
                    string sql10 =
                        "select target.HMCD, min(mz.ZAIQTY) as MZAIQTY, min(z.ZAIQTY) as ZAIQTY from " +
                        "(" +
                            $"select a.HMCD, a.VALDTF, a.KTSEQ, a.KTCD from m0510 a where a.HMCD || a.KTCD || a.ODCD in {conditions10} " +
                            "and a.valdtf = (select max(valdtf) from m0510 where hmcd = a.hmcd) " +
                        ") target " +
                        "left outer join D0520 z on z.HMCD = target.HMCD and z.KTCD = target.KTCD, " +
                        "m0520 maekt " +
                        "left outer join D0520 mz on mz.HMCD = maekt.KOHMCD and mz.KTCD is null " +
                        "where maekt.OYAHMCD = target.HMCD " +
                        "group by target.HMCD";
                    sql = sql10;
                    using (OracleCommand cmd = new(sql10, oraCnn))
                    {
                        using OracleDataAdapter da = new(cmd);
                        da.Fill(dtD0520);
                    }
                }
                // 2工程目以降の場合は、M0510前工程の在庫(KTCD = 前工程コード)を取得
                if (s20.Count > 0)
                {
                    string sql20 =
                        "with VIRTUALTBL as (" +
                        "select target.HMCD, maekt.KTSEQ, mz.ZAIQTY as MZAIQTY, z.ZAIQTY from " +
                        "(" +
                            "select a.HMCD, a.VALDTF, a.KTSEQ, a.KTCD from M0510 a where " +
                            $"a.HMCD || a.KTCD || a.ODCD in {conditions20}" +
                            "and a.VALDTF = (select max(b.valdtf) from m0510 b where b.hmcd=a.hmcd) " +
                        ") target " +
                        "left outer join D0520 z on z.HMCD = target.HMCD and z.KTCD = target.KTCD " +
                        "left outer join M0510 maekt on " +
                            "maekt.HMCD = target.HMCD and " +
                            "maekt.VALDTF = target.VALDTF and " +
                            "maekt.KTSEQ < target.KTSEQ and " +
                            "maekt.JIKBN = '1' " +
                        "left outer join D0520 mz on mz.HMCD = maekt.HMCD and mz.KTCD = maekt.KTCD" +
                        ") select * from VIRTUALTBL c where c.KTSEQ=" +
                        "(select max(KTSEQ) from VIRTUALTBL d where d.hmcd=c.HMCD)";
                    sql = sql20;
                    using (OracleCommand cmd = new(sql20, oraCnn))
                    {
                        using OracleDataAdapter da = new(cmd);
                        DataTable dt2 = new();
                        da.Fill(dt2);
                        dtD0520.Merge(dt2);
                    }
                }
                ret = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(sql + "\n" + ex.Message);
            }
            return ret;
        }

        /// <summary>
        /// EM 品目手順マスタを読み込み返却
        /// </summary>
        /// <returns>DataTable</returns>
        public static bool GetM0510ToMaster(ref DataTable dt, string odcd, string hinbanIn)
        {
            bool ret = false;
            string sql = string.Empty;
            try
            {
                sql = "select a.HMCD, a.WKNOTE, a.WKCOMMENT "
                    + "from M0510 a "
                    + "where a.VALDTF = (select max(tmp.VALDTF) from M0510 tmp where tmp.HMCD = a.HMCD) "
                    + $"and a.ODCD = '{odcd}' and a.HMCD in ({hinbanIn})";
                using (OracleCommand myCmd = new(sql, oraCnn))
                {
                    using OracleDataAdapter myDa = new(myCmd);
                    myDa.Fill(dt);
                }
                ret = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(sql + "\n" + ex.Message);
            }
            return ret;
        }




    }
}