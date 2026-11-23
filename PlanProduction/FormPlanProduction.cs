using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace PlanProduction
{
    public partial class FormPlanProduction : Form
    {
        // 現在表示中の手配先コードを格納する変数
        private string selectedOdCd;
        private OdCdSetting OdCdSetting;
        private DateTime PlanDate;

        // フォームのサイズ等セッティング
        private FormConfig settings;

        // 表示データ
        private DataTable planDt = new();
        private DataTable achieveDt = new();

        // コンストラクタ
        public FormPlanProduction()
        {
            InitializeComponent();

            this.KeyPreview = true;                     // フォームでキーイベントを受け取る設定

        }

        private void FormPlanProduction_Load(object sender, EventArgs e)
        {
            // フォームの状態を復元
            settings = Common.FormSettingsLoad();
            string key = this.Name;
            if (settings.Forms.TryGetValue(key, out FormSettings s))
            {
                if (s.X >= 0 && s.Y >= 0)
                {
                    this.StartPosition = FormStartPosition.Manual;
                    this.Location = new Point(s.X, s.Y);
                    this.Size = new Size(s.Width, s.Height);
                    this.splitContainerMain.SplitterDistance = s.SplitterMainDistance;
                    this.splitContainer上下.SplitterDistance = s.SplitterSubVerticalDistance;
                    this.splitContainer計画と実績.SplitterDistance = s.SplitterSubHorizontalDistance;
                }
            }

            this.Text = $"[生産計画]  {Common.UserId}:{Common.UserName}";

            PlanDate = DateTime.Now.Date;
            selectedOdCd = DataStore.DefaultOdCd;
            OdCdSetting = DataStore.OdCdSettings.FirstOrDefault(s => s.OdCd == selectedOdCd) ?? new OdCdSetting();
            ReCreateODCDButtons();

            monthCalendar1.MaxSelectionCount = 1; // 単一日付選択に制限
            monthCalendar1.SelectionStart = PlanDate;
            monthCalendar1.SelectionEnd = monthCalendar1.SelectionStart;
            monthCalendar1.DateSelected += MonthCalendar1_DateSelected; // 日付選択イベントの追加

            // コントロールの初期化
            dataGridViewPlan.EnableHeadersVisualStyles = false;
            dataGridViewPlan.ColumnHeadersDefaultCellStyle.BackColor = Color.DarkGray;
            dataGridViewPlan.RowHeadersVisible = false;
            dataGridViewPlan.DataBindingComplete += DataGridViewPlan_DataBindingComplete;

            dataGridViewAchieve.EnableHeadersVisualStyles = false;
            dataGridViewAchieve.ColumnHeadersDefaultCellStyle.BackColor = Color.DarkGray;
            dataGridViewAchieve.RowHeadersVisible = false;
            dataGridViewAchieve.DataBindingComplete += DataGridViewAchieve_DataBindingComplete;


            // 初期表示
            RefreshPlanProduction();

            // チャートイベント登録
            chart1.MouseClick += Chart1_MouseClick;
        }

        // 初期表示
        private void RefreshPlanProduction()
        {
            // タイトル設定
            labelTitle.Text = $"【{PlanDate:M/d}】 計画と実績";

            // 登録された計画日のカレンダーをBoldにする
            List<DateTime> planDates = DBAccessor.GetRegistDates(selectedOdCd);
            monthCalendar1.BoldedDates = [.. planDates];

            // 計画入力データの設定
            var paramPlan = new SaveOptions
            {
                OdCd = OdCdSetting.OdCd,
                PlanDate = PlanDate,
                Type = "P"
            };
            if (!DBAccessor.GetKD8020(ref paramPlan)) return;
            checkBoxPlanお昼稼働.Checked = paramPlan.昼稼働;
            checkBoxPlan休憩稼働.Checked = paramPlan.休憩稼働;
            checkBoxPlanピカピカ.Checked = paramPlan.ピカピカ;
            checkBoxPlan早昼.Checked = paramPlan.早昼;
            textBoxPlanStartTime.Text = paramPlan.開始時刻;
            textBoxPlanEndTime.Text = paramPlan.終了時刻;
            textBoxPlanQty.Text = (paramPlan.合計本数 == 0) ? "" : paramPlan.合計本数.ToString("N0");
            textBoxPlan可動率.Text = (paramPlan.明細可動率 == 0) ? "" : paramPlan.明細可動率.ToString();
            textBoxPlan稼働率.Text = (paramPlan.設備稼働率 == 0) ? "" : paramPlan.設備稼働率.ToString();
            planDt.Rows.Clear(); // ここから明細
            if (!DBAccessor.GetKD8030(ref planDt, paramPlan)) return;
            dataGridViewPlan.DataSource = planDt;

            // 実績入力データの設定
            var paramA = new SaveOptions
            {
                OdCd = OdCdSetting.OdCd,
                PlanDate = PlanDate,
                Type = "J"
            };
            if (!DBAccessor.GetKD8020(ref paramA)) return;
            checkBoxAchieveお昼稼働.Checked = paramA.昼稼働;
            checkBoxAchieve休憩稼働.Checked = paramA.休憩稼働;
            checkBoxAchieveピカピカ.Checked = paramA.ピカピカ;
            checkBoxAchieve早昼.Checked = paramA.早昼;
            textBoxAchieveStartTime.Text = paramA.開始時刻;
            textBoxAchieveEndTime.Text = paramA.終了時刻;
            textBoxAchieveQty.Text = (paramA.合計本数 != 0) ? paramA.合計本数.ToString("N0") : "";
            textBoxAchieve可動率.Text = (paramA.明細可動率 == 0) ? "" : paramA.明細可動率.ToString();
            textBoxAchieve稼働率.Text = (paramA.設備稼働率 == 0) ? "" : paramA.設備稼働率.ToString();
            achieveDt.Rows.Clear(); // ここから明細
            if (!DBAccessor.GetKD8030(ref achieveDt, paramA)) return;
            dataGridViewAchieve.DataSource = achieveDt;

            // Chartデータの更新
            DataTable dt = new();
            if (!DBAccessor.GetKD8020Chart(ref dt, selectedOdCd)) return;
            InitializeChart(ref dt);
        }

        // データバインド後の調整
        private void DataGridViewPlan_DataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            dataGridViewPlan.ColumnHeadersDefaultCellStyle.Font = new Font(
                    dataGridViewPlan.ColumnHeadersDefaultCellStyle.Font.FontFamily, 7.0f);      // 小さいサイズ

            string[] colNames1Plan = ["No", "CT", "本数", "可動率"];
            foreach (string colName in colNames1Plan)
            {
                var col = dataGridViewPlan.Columns[colName];
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;     // ヘッダー中央寄せ
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;      // セル右寄せ
            }
            dataGridViewPlan.Columns["CT"].DefaultCellStyle.Format = "N1";                      // CTは小数点以下1桁
            dataGridViewPlan.Columns["可動率"].DefaultCellStyle.Format = "N0";                  // 小数点以下0桁

            string[] colNames2Plan = ["開始時刻", "終了時刻", "休憩時間"];
            foreach (string colName in colNames2Plan)
            {
                var col = dataGridViewPlan.Columns[colName];
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;     // ヘッダー中央寄せ
                col.DefaultCellStyle.Alignment = (colName != "休憩時間") ?
                    DataGridViewContentAlignment.MiddleCenter :
                    DataGridViewContentAlignment.MiddleRight;
                col.ReadOnly = true;
            }

            dataGridViewPlan.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            // No列は固定幅
            var colNo = dataGridViewPlan.Columns["No"];
            colNo.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colNo.Width = 30;
        }

        // データバインド後の調整
        private void DataGridViewAchieve_DataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            dataGridViewAchieve.ColumnHeadersDefaultCellStyle.Font = new Font(
                    dataGridViewAchieve.ColumnHeadersDefaultCellStyle.Font.FontFamily, 7.0f);  // 小さいサイズ

            string[] colNames1Plan = ["No", "CT", "本数", "可動率"];
            foreach (string colName in colNames1Plan)
            {
                var col = dataGridViewAchieve.Columns[colName];
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;    // ヘッダー中央寄せ
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;     // セル右寄せ
            }
            dataGridViewAchieve.Columns["CT"].DefaultCellStyle.Format = "N1";                  // CTは小数点以下1桁
            dataGridViewAchieve.Columns["可動率"].DefaultCellStyle.Format = "N0";              // 小数点以下0桁

            string[] colNames2Plan = ["開始時刻", "終了時刻", "休憩時間"];
            foreach (string colName in colNames2Plan)
            {
                var col = dataGridViewAchieve.Columns[colName];
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;     // ヘッダー中央寄せ
                col.DefaultCellStyle.Alignment = (colName != "休憩時間") ?
                    DataGridViewContentAlignment.MiddleCenter :
                    DataGridViewContentAlignment.MiddleRight;
                col.ReadOnly = true;
            }

            dataGridViewAchieve.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            // No列は固定幅
            var colNo = dataGridViewAchieve.Columns["No"];
            colNo.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            colNo.Width = 30;
        }

        // チャートの作成
        private void InitializeChart(ref DataTable dt)
        {
            // ▼ デザイナで自動生成された Series を消す
            chart1.Series.Clear();
            chart1.ChartAreas.Clear();

            // ▼ ChartArea（必須）
            var area = new ChartArea("MainArea");
            chart1.ChartAreas.Add(area);

            chart1.ChartAreas["MainArea"].AxisY.MajorGrid.Enabled = false;      // グリッド線なし

            // ▼ 左軸（本数）
            area.AxisY.Title = "本数";
            area.AxisY.MajorGrid.Enabled = false;

            // ▼ 右軸（可動率・稼働率）
            area.AxisY2.Title = "率(%)";
            area.AxisY2.Enabled = AxisEnabled.True;
            area.AxisY2.MajorGrid.Enabled = false;
            area.AxisY2.LabelStyle.Format = "0'%'";
            area.AxisY2.Minimum = 0;
            area.AxisY2.Maximum = 100;

            // ▼ 縦棒グラフ（本数）
            var bar = new Series("本数")
            {
                ChartType = SeriesChartType.Column,
                XValueType = ChartValueType.String,
                YValueType = ChartValueType.Int32,
                ChartArea = "MainArea",
                IsValueShownAsLabel = true,
                Font = new Font("Meiryo", 7)
            };
            bar["BarLabelStyle"] = "Center";
            bar.SmartLabelStyle.Enabled = false;

            // ▼ 折れ線グラフ（可動率・稼働率）
            var line1 = new Series("可動率")
            {
                ChartType = SeriesChartType.Line,
                BorderWidth = 3,
                XValueType = ChartValueType.String,
                YValueType = ChartValueType.Double,
                ChartArea = "MainArea",
                YAxisType = AxisType.Secondary,   // ← 右側の軸を使う
                Color = Color.YellowGreen,
                MarkerStyle = MarkerStyle.Circle,
                MarkerSize = 7
            };

            // ▼ 折れ線グラフ（設備稼働率）
            var line2 = new Series("設備稼働率")
            {
                ChartType = SeriesChartType.Line,
                BorderWidth = 3,
                XValueType = ChartValueType.String,
                YValueType = ChartValueType.Double,
                ChartArea = "MainArea",
                YAxisType = AxisType.Secondary,
                Color = Color.LightSkyBlue,
                MarkerStyle = MarkerStyle.Diamond,
                MarkerSize = 7
            };

            // ▼ データ
            foreach (DataRow row in dt.Rows)
            {
                string plandt = ((DateTime)row["PLANDT"]).ToString("MM/dd");
                int count = Convert.ToInt32(row["TTLQTY"]);
                double rate1 = Convert.ToDouble(row["AVA"]); // 可動率
                double rate2 = Convert.ToDouble(row["EQU"]); // 稼働率

                bar.Points.AddXY(plandt, count);
                line1.Points.AddXY(plandt, rate1);
                line2.Points.AddXY(plandt, rate2);
            }

            chart1.Series.Add(bar);
            chart1.Series.Add(line1);
            chart1.Series.Add(line2);
        }

        // チャート縦棒クリックイベント
        private void Chart1_MouseClick(object sender, MouseEventArgs e)
        {
            HitTestResult result = chart1.HitTest(e.X, e.Y);

            if (result.ChartElementType == ChartElementType.DataPoint)
            {
                Series series = result.Series;
                int pointIndex = result.PointIndex;
                DataPoint point = series.Points[pointIndex];

                string dateLabel = point.AxisLabel;   // 例: "6/12"
                PlanDate = Common.HeaderTextToDateTime(dateLabel);
                monthCalendar1.SetDate(PlanDate);
                RefreshPlanProduction();
            }
        }

        // フォームの状態を保存
        private void FormPlanProduction_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (this.WindowState != FormWindowState.Minimized)
            {
                settings = Common.FormSettingsLoad(); // 他のフォームで変更された可能性があるので、最新の状態を読み込む
                string key = this.Name;
                if (!settings.Forms.ContainsKey(key)) settings.Forms[key] = new FormSettings();
                var s = settings.Forms[key];
                s.X = this.Location.X;
                s.Y = this.Location.Y;
                s.Width = this.Width;
                s.Height = this.Height;
                s.SplitterMainDistance = splitContainerMain.SplitterDistance;
                s.SplitterSubVerticalDistance = splitContainer上下.SplitterDistance;
                s.SplitterSubHorizontalDistance = splitContainer計画と実績.SplitterDistance;
                Common.FormSettingsSave(settings);
            }
        }

        // 左パネルに手配先ボタンを作成
        private void ReCreateODCDButtons()
        {
            // アプリケーション設定ファイルをグループ化
            var grouped = DataStore.dtKM5010kai.AsEnumerable()
                .Where(r => r.Field<bool>("CHECKED") == true)
                .GroupBy(r => new
                {
                    OdCd = r.Field<string>("ODCD"),
                    Name = r.Field<string>("ODRNM")
                })
                .Select(g => new
                {
                    ODCD = g.Key.OdCd,
                    ODRNM = g.Key.Name,
                    DisplayName = g.Key.OdCd + "：" + g.Key.Name
                })
                .OrderByDescending(x => x.ODCD)
                .ToList();
            ;
            // 既存のボタンを削除
            splitContainerMain.Panel1.Controls.Clear();
            // ボタンの作成
            int buttonCount = grouped.Count;
            int buttonHeight = (this.Height > buttonCount * 80) ? 80 : 50;
            float buttonFontSize = (buttonCount > 8) ? 10 : this.Font.Size;
            for (int i = 0; i < buttonCount; i++)
            {
                var btn = CreateTileButton(grouped[i].ODCD, grouped[i].ODRNM, buttonHeight, buttonFontSize);
                splitContainerMain.Panel1.Controls.Add(btn);
                // スペーサーを挟む
                var spacer = new Panel
                {
                    Height = 10,
                    Dock = DockStyle.Top
                };
                splitContainerMain.Panel1.Controls.Add(spacer);
            }
        }
        // ボタンの形状作成とイベント登録
        private Button CreateTileButton(string odcd, string odrnm, int buttonHeight, float buttonFontSize)
        {
            var btn = new Button
            {
                Name = odcd,
                Text = odcd + "\n" + odrnm,
                Height = buttonHeight,
                Dock = DockStyle.Top,
                BackColor = (odcd == selectedOdCd) ? Color.LightGreen : Color.LightGray,
                ForeColor = Color.Black
            };
            btn.Font = new Font(btn.Font.FontFamily, buttonFontSize);
            btn.FlatAppearance.BorderSize = 0;
            btn.Margin = new Padding(5);
            btn.Click += (s, e) =>
            {
                selectedOdCd = odcd;
                OdCdSetting = DataStore.OdCdSettings.FirstOrDefault(s => s.OdCd == selectedOdCd) ?? new OdCdSetting();
                foreach (Control ctrl in splitContainerMain.Panel1.Controls)
                {
                    if (ctrl is Button)
                        ctrl.BackColor = (ctrl.Name == selectedOdCd) ? Color.LightBlue : Color.LightGray;
                }
                RefreshPlanProduction();
            };
            btn.MouseEnter += (s, e) =>
            {
                btn.BackColor = Color.LightBlue;
            };

            btn.MouseLeave += (s, e) =>
            {
                btn.BackColor = (btn.Text.Contains(selectedOdCd + "\n")) ? Color.LightGreen : Color.LightGray;
            };
            return btn;
        }

        // フォームのショットカットイベント
        private void FormPlanProduction_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                Application.Exit();             // アプリケーション全体を終了
                e.Handled = true;
            }
            if (e.KeyCode == Keys.F5)
            {
                RefreshPlanProduction();
            }
        }

        // アプリケーションの終了
        private void ButtonExit_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        // 「設定画面」をモーダルで呼び出す
        private void ButtonSettings_Click(object sender, EventArgs e)
        {
            FormSrttings fm = new();
            fm.ShowDialog();
            if (DataStore.dtKM5010kai == null)
            {
                MessageBox.Show("異常が発生しました。\n再度アプリケーションを実行して下さい。", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }
            // アプリケーション設定が変更されているかを判定
            if (!DataTableEquals_MultiKey(DataStore.originalKM5010kai, DataStore.dtKM5010kai, "ODCD", "WKGRCD"))
            {
                OdCdSetting = DataStore.OdCdSettings.FirstOrDefault(s => s.OdCd == selectedOdCd) ?? new OdCdSetting();
                DataStore.originalKM5010kai = DataStore.dtKM5010kai.Copy();
                ReCreateODCDButtons();
                RefreshPlanProduction();
            }
            // アプリケーション設定が変更されているかを
            // 判定
            if (DataStore.originalDefaultOdCd != DataStore.DefaultOdCd)
            {
                selectedOdCd = DataStore.DefaultOdCd;
                OdCdSetting = DataStore.OdCdSettings.FirstOrDefault(s => s.OdCd == selectedOdCd) ?? new OdCdSetting();
                DataStore.originalDefaultOdCd = selectedOdCd;
                ReCreateODCDButtons();
                RefreshPlanProduction();
            }
        }

        // アプリケーション設定が変更されているかを判定
        private static bool DataTableEquals_MultiKey(DataTable dt1, DataTable dt2, string key1, string key2)
        {
            if (dt1 is null) return false;
            if (dt1.Rows.Count != dt2.Rows.Count) return false; // 行数が違えば即NG

            // dt2 を検索しやすいように Dictionary 化
            var dict2 = dt2.AsEnumerable()
                           .ToDictionary(
                               r => (r[key1], r[key2]),
                               r => r
                           );
            foreach (DataRow row1 in dt1.Rows)
            {
                var key = (row1[key1], row1[key2]);

                // 同じキーが dt2 に存在しない
                if (!dict2.TryGetValue(key, out DataRow row2))
                    return false;

                // 各列の値を比較
                if (!row1.ItemArray.SequenceEqual(row2.ItemArray))
                    return false;
            }
            return true;
        }

        // 「手配一覧の参照」ボタン（モードレスで呼び出す）
        private async void ButtonOrderList_Click(object sender, EventArgs e)
        {
            this.UseWaitCursor = true;
            await Task.Delay(100); // この処理を入れないとマウスポインターが変化してくれない（UIは固まらない）

            var frm = new FormOrderList(OdCdSetting, null);
            frm.Show();
            this.UseWaitCursor = false;
        }

        // 「計画入力」ボタン（計画入力画面と手配一覧画面（コールバック付き）をモードレスで呼び出す）
        private async void ButtonPlanEntry_Click(object sender, EventArgs e)
        {
            this.UseWaitCursor = true;
            await Task.Delay(100); // この処理を入れないとマウスポインターが変化してくれない（UIは固まらない）

            var frm = new FormPlanEntry(PlanDate, OdCdSetting);
            frm.IsUpdated += CallBackPlanEntry; // コールバックイベント登録
            frm.Show();
            this.UseWaitCursor = false;
        }
        // 「実績データの参照」ボタン
        private void ButtonAchieveList_Click(object sender, EventArgs e)
        {
            var frm = new FormAchieveList(OdCdSetting);
            frm.Show();
        }
        // コールバック関数（サブフォームからの戻り値を受け取る）
        private void CallBackPlanEntry(bool isupdated)
        {
            if (isupdated) RefreshPlanProduction();
        }
        // カレンダー選択
        private void MonthCalendar1_DateSelected(object sender, DateRangeEventArgs e)
        {
            PlanDate = monthCalendar1.SelectionStart;
            RefreshPlanProduction();
        }
    }// FormPlanProduction

}

