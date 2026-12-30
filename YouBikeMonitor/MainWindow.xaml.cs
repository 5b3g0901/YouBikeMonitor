using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Win32;

namespace YouBikeMonitor
{
    public partial class MainWindow : Window
    {
        // 負責讀取線上 API 與離線 JSON 備援的服務物件
        private readonly DataService _dataService = new DataService();

        // 每 60 秒自動更新一次的計時器
        private readonly DispatcherTimer _refreshTimer = new DispatcherTimer();

        // 繪圖引擎專用的中文字型（避免圖表中文變成小方塊）
        private readonly SKTypeface _chineseTypeface = SKTypeface.FromFamilyName("Microsoft JhengHei");

        // 全部站點原始資料
        private List<YouBikeStation> _allStations = new List<YouBikeStation>();

        // 目前符合篩選條件、用來綁定到 ListView 的清單
        private ObservableCollection<YouBikeStation> _displayedStations = new ObservableCollection<YouBikeStation>();

        // 控制旗標：避免程式自動更新下拉選單或正在載入時重複觸發事件
        private bool _isLoading = false;
        private bool _isUpdatingFilter = false;

        public MainWindow()
        {
            InitializeComponent();

            // 設定 60 秒自動更新計時器
            _refreshTimer.Interval = TimeSpan.FromSeconds(60);
            _refreshTimer.Tick += async (s, e) => await LoadDataAsync();

            // 先設定兩張圖表的深色圖例文字樣式
            bikeChart.LegendTextPaint = new SolidColorPaint(SKColor.Parse("#E2E8F0"))
            {
                SKTypeface = _chineseTypeface
            };
            statusPieChart.LegendTextPaint = new SolidColorPaint(SKColor.Parse("#E2E8F0"))
            {
                SKTypeface = _chineseTypeface
            };
        }

        // 主視窗畫面顯示完成後，才開始抓資料（避免啟動時卡白畫面）
        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();

            if (chkAutoRefresh.IsChecked == true)
            {
                _refreshTimer.Start();
            }
        }

        // 核心流程：讀取資料 -> 保留勾選 -> 更新行政區選單 -> 更新畫面與圖表
        private async Task LoadDataAsync()
        {
            if (_isLoading) return; // 避免前一次還沒抓完又重複抓取
            _isLoading = true;
            btnRefresh.IsEnabled = false;
            txtStatus.Text = "正在讀取 YouBike2.0 資料，請稍候...";

            try
            {
                // 1. 先用 HashSet 記住使用者目前勾選的站點代號（避免重新載入後勾選不見）
                HashSet<string> selectedIds = _allStations
                    .Where(s => s.IsSelected)
                    .Select(s => s.StationId)
                    .ToHashSet();

                // 2. 呼叫 DataService 取得資料（線上優先，失敗改讀本機備援檔）
                LoadResult result = await _dataService.LoadStationsAsync();
                _allStations = result.Stations;

                // 3. 把原本勾選過的站點恢復為勾選狀態
                foreach (YouBikeStation station in _allStations)
                {
                    station.IsSelected = selectedIds.Contains(station.StationId);
                }

                // 4. 更新標題列旁的資料來源徽章顏色
                if (result.IsOnline)
                {
                    badgeSource.Background = new SolidColorBrush(Color.FromRgb(6, 95, 70));       // 深綠底
                    txtSourceBadge.Foreground = new SolidColorBrush(Color.FromRgb(110, 231, 183)); // 亮綠字
                    txtSourceBadge.Text = "● 線上即時";
                }
                else
                {
                    badgeSource.Background = new SolidColorBrush(Color.FromRgb(127, 29, 29));     // 深紅底
                    txtSourceBadge.Foreground = new SolidColorBrush(Color.FromRgb(252, 165, 165)); // 淺紅字
                    txtSourceBadge.Text = "● 離線備援";
                }

                string dataTime = _allStations.FirstOrDefault()?.UpdateTime ?? "";
                txtDataTime.Text = string.IsNullOrEmpty(dataTime) ? "" : $"資料時間：{dataTime}";
                txtStatus.Text = result.Message;

                // 5. 更新行政區下拉選單，並保留使用者原本選的行政區
                UpdateAreaComboBox();

                // 6. 套用篩選條件並重畫清單、統計卡片與兩張圖表
                ApplyFilterAndRefreshUi();
            }
            finally
            {
                btnRefresh.IsEnabled = true;
                _isLoading = false;
            }
        }

        // 依實際資料動態產生不重複的行政區選單
        private void UpdateAreaComboBox()
        {
            string previousArea = cmbArea.SelectedItem as string ?? "全部行政區";

            List<string> areas = new List<string> { "全部行政區" };
            areas.AddRange(_allStations
                .Select(s => s.Area)
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Distinct()
                .OrderBy(a => a));

            _isUpdatingFilter = true;
            cmbArea.ItemsSource = areas;
            cmbArea.SelectedItem = areas.Contains(previousArea) ? previousArea : "全部行政區";
            _isUpdatingFilter = false;
        }

        // 篩選條件套用 -> 更新清單 -> 更新統計卡片 -> 更新長條圖與圓餅圖
        private void ApplyFilterAndRefreshUi()
        {
            string selectedArea = cmbArea.SelectedItem as string ?? "全部行政區";
            string keyword = txtSearch.Text.Trim();
            bool onlyAlert = chkOnlyAlert.IsChecked == true;

            IEnumerable<YouBikeStation> query = _allStations;

            if (selectedArea != "全部行政區")
            {
                query = query.Where(s => s.Area == selectedArea);
            }

            if (!string.IsNullOrEmpty(keyword))
            {
                query = query.Where(s =>
                    s.DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    s.Address.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    s.StationId.Contains(keyword, StringComparison.OrdinalIgnoreCase));
            }

            if (onlyAlert)
            {
                query = query.Where(s => s.IsAlert);
            }

            List<YouBikeStation> filtered = query.ToList();

            // 整批替換 ObservableCollection 並綁定至 ListView（比逐筆 Add 順暢很多）
            _displayedStations = new ObservableCollection<YouBikeStation>(filtered);
            lvStations.ItemsSource = _displayedStations;

            // 更新 4 張統計小卡片
            txtStatStations.Text = filtered.Count.ToString("N0");
            txtStatBikes.Text = filtered.Sum(s => s.AvailableBikes).ToString("N0");
            txtStatSpaces.Text = filtered.Sum(s => s.AvailableSpaces).ToString("N0");
            txtStatAlerts.Text = filtered.Count(s => s.IsAlert).ToString("N0");

            UpdateSelectedCount();
            UpdateBarChart(filtered);
            UpdatePieChart(filtered);
        }

        // 更新左上角長條圖：比較各站可借車數 vs 可還空位
        private void UpdateBarChart(List<YouBikeStation> filteredStations)
        {
            int mode = cmbChartMode.SelectedIndex;
            List<YouBikeStation> chartStations;

            if (mode == 1)
            {
                chartStations = filteredStations
                    .OrderByDescending(s => s.AvailableSpaces)
                    .Take(10)
                    .ToList();
                txtChartTitle.Text = "空位最多前 10 站（可借 vs 可還）";
            }
            else if (mode == 2)
            {
                chartStations = filteredStations
                    .OrderBy(s => s.AvailableBikes)
                    .ThenByDescending(s => s.TotalSpaces)
                    .Take(10)
                    .ToList();
                txtChartTitle.Text = "缺車優先：可借最少前 10 站（可借 vs 可還）";
            }
            else if (mode == 3)
            {
                chartStations = _allStations
                    .Where(s => s.IsSelected)
                    .Take(10)
                    .ToList();
                txtChartTitle.Text = chartStations.Count > 0
                    ? $"已勾選站點比較（顯示前 {chartStations.Count} 站）"
                    : "已勾選站點比較（目前尚未勾選任何站點）";
            }
            else
            {
                chartStations = filteredStations
                    .OrderByDescending(s => s.AvailableBikes)
                    .Take(10)
                    .ToList();
                txtChartTitle.Text = "可借最多前 10 站（可借 vs 可還）";
            }

            if (chartStations.Count == 0)
            {
                bikeChart.Series = Array.Empty<ISeries>();
                bikeChart.XAxes = new[] { new Axis { Labels = Array.Empty<string>() } };
                return;
            }

            string[] labels = chartStations.Select(s => ShortenName(s.DisplayName)).ToArray();

            bikeChart.Series = new ISeries[]
            {
                new ColumnSeries<int>
                {
                    Name = "可借車數",
                    Values = chartStations.Select(s => s.AvailableBikes).ToArray(),
                    Fill = new SolidColorPaint(SKColor.Parse("#FACC15")), // YouBike 黃
                    MaxBarWidth = 20
                },
                new ColumnSeries<int>
                {
                    Name = "可還空位",
                    Values = chartStations.Select(s => s.AvailableSpaces).ToArray(),
                    Fill = new SolidColorPaint(SKColor.Parse("#2DD4BF")), // 青綠色
                    MaxBarWidth = 20
                }
            };

            bikeChart.XAxes = new[]
            {
                new Axis
                {
                    Labels = labels,
                    LabelsPaint = new SolidColorPaint(SKColor.Parse("#CBD5E1"))
                    {
                        SKTypeface = _chineseTypeface
                    },
                    TextSize = 11,
                    LabelsRotation = 18,
                    SeparatorsPaint = null
                }
            };

            bikeChart.YAxes = new[]
            {
                new Axis
                {
                    MinLimit = 0,
                    LabelsPaint = new SolidColorPaint(SKColor.Parse("#CBD5E1"))
                    {
                        SKTypeface = _chineseTypeface
                    },
                    TextSize = 11,
                    SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#334155"))
                }
            };
        }

        // 更新右上角圓餅圖：統計 4 種站點狀態比例
        private void UpdatePieChart(List<YouBikeStation> stations)
        {
            if (stations.Count == 0)
            {
                statusPieChart.Series = Array.Empty<ISeries>();
                txtPieTitle.Text = "站點狀態比例（目前無符合資料）";
                return;
            }

            int normalCount = stations.Count(s => s.StatusText == "正常");
            int noBikeCount = stations.Count(s => s.StatusText == "無車可借");
            int fullCount = stations.Count(s => s.StatusText == "車位已滿");
            int pausedCount = stations.Count(s => s.StatusText == "暫停營運");

            txtPieTitle.Text = $"站點狀態比例（共 {stations.Count:N0} 站）";

            List<ISeries> pieSeries = new List<ISeries>();

            AddPieSlice(pieSeries, "正常", normalCount, stations.Count, "#4ADE80");
            AddPieSlice(pieSeries, "無車可借", noBikeCount, stations.Count, "#F87171");
            AddPieSlice(pieSeries, "車位已滿", fullCount, stations.Count, "#FB923C");
            AddPieSlice(pieSeries, "暫停營運", pausedCount, stations.Count, "#94A3B8");

            statusPieChart.Series = pieSeries;
        }

        // 只把數量大於 0 的狀態放進圓餅圖；佔比小於 5% 不印圖內數字避免重疊
        private void AddPieSlice(List<ISeries> seriesList, string label, int count, int totalCount, string hexColor)
        {
            if (count <= 0) return;

            bool showLabel = totalCount > 0 && ((double)count / totalCount) >= 0.05;

            PieSeries<int> series = new PieSeries<int>
            {
                Name = $"{label} ({count})",
                Values = new[] { count },
                Fill = new SolidColorPaint(SKColor.Parse(hexColor))
            };

            if (showLabel)
            {
                series.DataLabelsPaint = new SolidColorPaint(SKColor.Parse("#0F172A"))
                {
                    SKTypeface = _chineseTypeface
                };
                series.DataLabelsSize = 12;
                series.DataLabelsPosition = PolarLabelsPosition.Middle;
            }

            seriesList.Add(series);
        }

        // 把太長的站名截短，讓長條圖 X 軸不容易重疊
        private string ShortenName(string name)
        {
            return name.Length > 7 ? name.Substring(0, 7) + "…" : name;
        }

        // 更新狀態列右側的已勾選站數
        private void UpdateSelectedCount()
        {
            int count = _allStations.Count(s => s.IsSelected);
            txtSelectedCount.Text = $"已勾選：{count} 站";
        }

        // --- 畫面操作事件 ---

        private async void btnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private void chkAutoRefresh_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;

            if (chkAutoRefresh.IsChecked == true)
            {
                _refreshTimer.Start();
                txtStatus.Text = "已開啟每 60 秒自動更新。";
            }
            else
            {
                _refreshTimer.Stop();
                txtStatus.Text = "已暫停自動更新。";
            }
        }

        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || _isUpdatingFilter) return;
            ApplyFilterAndRefreshUi();
        }

        private void txtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyFilterAndRefreshUi();
        }

        private void chkOnlyAlert_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyFilterAndRefreshUi();
        }

        private void RowCheckBox_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectedCount();

            // 如果長條圖目前切在「顯示已勾選站點」，勾選時就立即重畫長條圖
            if (cmbChartMode.SelectedIndex == 3)
            {
                UpdateBarChart(_displayedStations.ToList());
            }
        }

        // --- 全選、清除勾選與匯出 CSV／JSON ---

        // 只全選「目前篩選出來」的站點，方便匯出某個行政區或異常站點
        private void btnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            if (_displayedStations.Count == 0)
            {
                txtStatus.Text = "目前篩選結果沒有站點可以全選。";
                return;
            }

            foreach (YouBikeStation station in _displayedStations)
            {
                station.IsSelected = true;
            }

            // 通知 ListView 重畫畫面上的勾選框
            lvStations.Items.Refresh();
            UpdateSelectedCount();

            if (cmbChartMode.SelectedIndex == 3)
            {
                UpdateBarChart(_displayedStations.ToList());
            }

            txtStatus.Text = $"已全選目前顯示的 {_displayedStations.Count} 個站點。";
        }

        // 清除「全部站點」的勾選（包含目前沒顯示在畫面上的行政區）
        private void btnClearSelection_Click(object sender, RoutedEventArgs e)
        {
            foreach (YouBikeStation station in _allStations)
            {
                station.IsSelected = false;
            }

            lvStations.Items.Refresh();
            UpdateSelectedCount();

            if (cmbChartMode.SelectedIndex == 3)
            {
                UpdateBarChart(_displayedStations.ToList());
            }

            txtStatus.Text = "已清除所有勾選狀態。";
        }

        // 將使用者勾選的站點匯出成 CSV 或 JSON 檔案
        private void btnExport_Click(object sender, RoutedEventArgs e)
        {
            List<YouBikeStation> selected = _allStations
                .Where(s => s.IsSelected)
                .ToList();

            if (selected.Count == 0)
            {
                MessageBox.Show("請先勾選至少一個站點，再按匯出。", "尚未選取資料",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog dlg = new SaveFileDialog
            {
                Title = "匯出所選 YouBike 站點資料",
                Filter = "CSV 試算表 (*.csv)|*.csv|JSON 資料檔 (*.json)|*.json",
                DefaultExt = ".csv",
                FileName = $"YouBike_Selected_{DateTime.Now:yyyyMMdd_HHmm}"
            };

            if (dlg.ShowDialog() != true) return;

            try
            {
                string ext = Path.GetExtension(dlg.FileName).ToLower();

                if (ext == ".json")
                {
                    SaveAsJson(dlg.FileName, selected);
                }
                else
                {
                    SaveAsCsv(dlg.FileName, selected);
                }

                txtStatus.Text = $"已匯出 {selected.Count} 筆站點資料至：{Path.GetFileName(dlg.FileName)}";
                MessageBox.Show($"已成功匯出 {selected.Count} 筆站點資料！\n檔案位置：\n{dlg.FileName}",
                    "匯出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (IOException)
            {
                MessageBox.Show("無法寫入檔案，請確認該檔案是否正被 Excel 或其他程式開啟。",
                    "匯出失敗", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"匯出時發生錯誤：{ex.Message}",
                    "匯出失敗", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // 存成 JSON（保留縮排並防止中文被轉成 \uXXXX）
        private void SaveAsJson(string filePath, List<YouBikeStation> stations)
        {
            JsonSerializerOptions options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            string json = JsonSerializer.Serialize(stations, options);
            File.WriteAllText(filePath, json, new UTF8Encoding(false));
        }

        // 存成 CSV（加上 UTF-8 BOM，讓 Excel 開啟中文不亂碼）
        private void SaveAsCsv(string filePath, List<YouBikeStation> stations)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("站點代號,站名,行政區,地址,總停車格,可借車數,可還空位,狀態,資料更新時間,緯度,經度");

            foreach (YouBikeStation s in stations)
            {
                string[] columns =
                {
                    EscapeCsv(s.StationId),
                    EscapeCsv(s.DisplayName),
                    EscapeCsv(s.Area),
                    EscapeCsv(s.Address),
                    s.TotalSpaces.ToString(),
                    s.AvailableBikes.ToString(),
                    s.AvailableSpaces.ToString(),
                    EscapeCsv(s.StatusText),
                    EscapeCsv(s.UpdateTime),
                    s.Latitude.ToString(),
                    s.Longitude.ToString()
                };

                sb.AppendLine(string.Join(",", columns));
            }

            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        }

        // 若欄位內容包含逗號、雙引號或換行，補上外層雙引號避免 CSV 欄位錯位
        private string EscapeCsv(string? value)
        {
            string text = value ?? "";
            if (text.Contains(',') || text.Contains('"') || text.Contains('\n') || text.Contains('\r'))
            {
                return $"\"{text.Replace("\"", "\"\"")}\"";
            }
            return text;
        }
    }
}