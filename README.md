# 臺北市 YouBike2.0 即時站點監測系統

使用 C# 與 WPF（.NET 8.0）開發的桌面監測程式，串接政府資料開放平台的臺北市 YouBike2.0 即時資訊，提供深色看板介面、雙圖表視覺化、離線備援機制、條件篩選與 CSV／JSON 匯出功能。

## 主要功能

- **即時讀取與離線備援**：透過 `HttpClient` 讀取臺北市政府交通局公開 JSON API（設定 10 秒連線逾時）；當網路中斷、連線逾時或伺服器異常時，自動切換讀取專案內建的 `youbike_immediate.json` 離線備援檔，並在標題列以紅／綠徽章標示目前資料來源。
- **定期更新與手動重新整理**：內建 `DispatcherTimer` 每 60 秒自動重新抓取資料（可透過核取方塊暫停／開啟），並提供「立即更新」按鈕；重新更新後會自動保留使用者原本勾選的站點。
- **深色主題上下分欄介面**：上半部為雙圖表區，下半部為滿寬站點清單（`ListView` + `GridView`），中間可透過 `GridSplitter` 上下拖曳調整高度比例。
- **區域即時統計小卡片**：依目前篩選結果即時統計「顯示站數、總可借車數、總可還空位、缺車／滿位／異常站數」。
- **條件篩選與異常警示**：支援行政區下拉篩選、站名／地址／站點代號關鍵字搜尋，以及「只看異常（無車可借、車位已滿或暫停營運）」快速篩選；異常站點在表格中以紅字標示。
- **第三方雙圖表視覺化（LiveCharts2）**：
  - **長條圖（`CartesianChart`）**：比較「可借車數 vs 可還空位」，可切換 4 種模式（可借最多前 10 站／空位最多前 10 站／缺車優先（前 10 站）／顯示已勾選站點）。
  - **圓餅圖（`PieChart`）**：呈現目前篩選範圍內「正常／無車可借／車位已滿／暫停營運」的站點數量比例（佔比小於 5% 的切片僅顯示於圖例，避免圖內數字重疊）。
- **資料選取與匯出**：支援單筆勾選、全選目前篩選結果、清除全部勾選，並透過 `SaveFileDialog` 將選取的站點匯出成：
  - **CSV（UTF-8 with BOM）**：使用 Excel 直接開啟中文不亂碼，並處理欄位逗號／引號跳脫。
  - **JSON（UTF-8）**：保留排版縮排與繁體中文，且排除僅供畫面顯示使用的輔助欄位。

## 資料來源

- **資料集名稱**：YouBike2.0臺北市公共自行車即時資訊
- **提供機關**：臺北市政府交通局
- **政府資料開放平台**：https://data.gov.tw/dataset/137993
- **臺北市資料大平臺**：https://data.taipei/dataset/detail?id=c6bc8aed-557d-41d5-bfb1-8da24f78f2fb
- **JSON 即時介接網址**：`https://tcgbusfs.blob.core.windows.net/dotapp/youbike/v2/youbike_immediate.json`
- **更新頻率**：每 1 分鐘
- **授權條款**：政府資料開放授權條款-第1版
- **API 金鑰**：**無須申請 API 金鑰**（本專案不包含任何金鑰或機密資訊）

> 註：實際 JSON 總車格欄位名稱為大寫開頭 `Quantity`，且部分站點可能因維修或鎖定車柱，使「可借車數 + 可還空位」略少於總停車格數；本程式直接讀取官方回傳的 `available_return_bikes` 欄位顯示。

## 使用技術與第三方套件

- **語言與框架**：C#、WPF（.NET 8.0）
- **開發工具**：Visual Studio
- **內建函式庫**：
  - `System.Net.Http`（`HttpClient` 非同步抓取即時資料，設定 10 秒逾時）
  - `System.Text.Json`（JSON 反序列化與匯出序列化）
  - `System.Windows.Threading`（`DispatcherTimer` 60 秒自動更新）
  - `Microsoft.Win32`（`SaveFileDialog` 檔案匯出對話框）
- **第三方 NuGet 套件**：
  - `LiveChartsCore.SkiaSharpView.WPF`（版本 `2.2.0`）：繪製長條圖（`CartesianChart`）與狀態比例圓餅圖（`PieChart`），搭配 SkiaSharp 指定 `Microsoft JhengHei` 字型正常顯示中文。

## 畫面截圖

### 主畫面（線上即時與雙圖表）
![主畫面總覽](screenshots/main-online.png)

### 篩選行政區與只看異常
![篩選異常站點](screenshots/filter-alert.png)

### 已勾選站點長條圖
![已勾選站點比較](screenshots/selected-chart.png)

### 離線備援模式
![離線備援模式](screenshots/offline-backup.png)

### 匯出檔案結果（CSV / JSON）
| CSV（Excel 開啟） | JSON（記事本開啟） |
| --- | --- |
| ![匯出 CSV](screenshots/export-csv.png) | ![匯出 JSON](screenshots/export-json.png) |

## 專案檔案結構

```text
YouBikeMonitor/
├── YouBikeMonitor.slnx            # Visual Studio 方案檔
├── README.md                      # 專案說明文件
├── screenshots/                   # 執行畫面截圖
└── YouBikeMonitor/
    ├── YouBikeMonitor.csproj      # 專案設定檔（.NET 8.0 與 NuGet 套件參照）
    ├── App.xaml / App.xaml.cs     # 應用程式進入點
    ├── MainWindow.xaml            # 主視窗深色主題排版與圖表配置
    ├── MainWindow.xaml.cs         # 篩選、圖表更新、定時器與 CSV／JSON 匯出邏輯
    ├── DataService.cs             # 線上 API 讀取與本機離線備援服務
    ├── YouBikeStation.cs          # 站點資料模型（JSON 欄位對應與狀態判斷）
    └── youbike_immediate.json     # 離線備援資料檔（輸出目錄複製）
```

## 安裝與執行方式

### 環境需求
- Windows 10 / 11
- Visual Studio（需安裝「.NET 桌面開發」工作負載與 **.NET 8.0 SDK**）
- 網際網路連線（用於抓取即時資料與還原 NuGet 套件；斷網時仍可使用內建備援檔執行）

### 操作步驟
1. **下載專案**
   ```bash
   git clone [https://github.com/5b3g0901/YouBikeMonitor.git](https://github.com/5b3g0901)
   ```
   （或直接在 GitHub 頁面點選 **Code → Download ZIP** 解壓縮。）

2. **開啟專案**
   - 使用 Visual Studio 開啟 **`YouBikeMonitor.slnx`**。
   - 若使用較舊版本的 Visual Studio 無法開啟 `.slnx`，請改為直接開啟 **`YouBikeMonitor/YouBikeMonitor.csproj`**。

3. **還原 NuGet 套件**
   - Visual Studio 通常會自動還原 `LiveChartsCore.SkiaSharpView.WPF`（`2.2.0`）。
   - 若未自動還原，請在右側「方案總管」對 **`YouBikeMonitor` 專案**按右鍵 → **「管理 NuGet 套件」** → **「還原」**（或於開發人員命令列執行 `dotnet restore`）。

4. **確認離線備援檔屬性**
   - 在方案總管點選 `youbike_immediate.json`，按 `F4` 確認「複製到輸出目錄」為 **「有更新時才複製」**。

5. **建置並執行**
   - 按 **`Ctrl + Shift + B`** 建置方案，確認 0 錯誤後按 **`F5`** 啟動程式。
   - 啟動後程式會自動讀取線上即時資料；若無法連線，會在 10 秒內自動切換為離線備援檔。

## 注意事項

- 本程式採用臺北市政府開放資料，**無須任何 API 金鑰即可執行**。
- `bin/`、`obj/`、`.vs/` 等本機編譯快取已透過 `.gitignore` 排除，不包含在版本庫中。