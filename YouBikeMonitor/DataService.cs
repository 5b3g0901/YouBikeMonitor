using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace YouBikeMonitor
{
    // 用來一次打包「站點清單 + 是否線上成功 + 給畫面顯示的狀態訊息」
    public class LoadResult
    {
        public List<YouBikeStation> Stations { get; set; } = new List<YouBikeStation>();
        public bool IsOnline { get; set; }
        public string Message { get; set; } = "";
    }

    // 專門負責「線上 API 讀取」與「本機 JSON 離線備援」的類別
    public class DataService
    {
        // 臺北市 YouBike2.0 即時資料網址（免金鑰）
        private const string ApiUrl =
            "https://tcgbusfs.blob.core.windows.net/dotapp/youbike/v2/youbike_immediate.json";

        // 離線備援檔名（需與方案總管中的檔名完全一致）
        private const string BackupFileName = "youbike_immediate.json";

        // 共用同一個 HttpClient，並比照老師範例把逾時設為 10 秒
        private static readonly HttpClient _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        // JSON 讀取設定：忽略屬性名稱大小寫差異，多一層保險
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        // 非同步讀取資料：優先讀線上 API，失敗時自動改讀本機備援檔
        public async Task<LoadResult> LoadStationsAsync()
        {
            string onlineError;

            // 1. 先嘗試讀取線上即時 API
            try
            {
                using HttpResponseMessage response = await _httpClient.GetAsync(ApiUrl);
                response.EnsureSuccessStatusCode(); // 遇到 404、500 等錯誤狀態會跳進 catch

                // 先抓原始位元組，再指定用 UTF-8 轉文字，避免中文亂碼或檔頭符號造成解析錯誤
                byte[] bytes = await response.Content.ReadAsByteArrayAsync();
                string json = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');

                List<YouBikeStation>? stations =
                    JsonSerializer.Deserialize<List<YouBikeStation>>(json, JsonOptions);

                if (stations != null && stations.Count > 0)
                {
                    return new LoadResult
                    {
                        Stations = stations,
                        IsOnline = true,
                        Message = $"已從線上 API 讀取 {stations.Count} 站即時資料（{DateTime.Now:HH:mm:ss}）"
                    };
                }

                onlineError = "線上 API 回傳空資料";
            }
            catch (TaskCanceledException)
            {
                onlineError = "連線超過 10 秒逾時";
            }
            catch (HttpRequestException ex)
            {
                onlineError = $"網路或伺服器錯誤：{ex.Message}";
            }
            catch (JsonException)
            {
                onlineError = "線上 JSON 格式異常";
            }
            catch (Exception ex)
            {
                onlineError = ex.Message;
            }

            // 2. 線上失敗時，改讀本機的離線備援檔 youbike_immediate.json
            string backupPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, BackupFileName);

            if (!File.Exists(backupPath))
            {
                return new LoadResult
                {
                    Stations = new List<YouBikeStation>(),
                    IsOnline = false,
                    Message = $"線上讀取失敗（{onlineError}），且找不到備援檔 {BackupFileName}（請確認屬性已設為「有更新時才複製」）。"
                };
            }

            try
            {
                string backupJson = (await File.ReadAllTextAsync(backupPath, Encoding.UTF8)).TrimStart('\uFEFF');
                List<YouBikeStation>? backupStations =
                    JsonSerializer.Deserialize<List<YouBikeStation>>(backupJson, JsonOptions);

                if (backupStations != null && backupStations.Count > 0)
                {
                    return new LoadResult
                    {
                        Stations = backupStations,
                        IsOnline = false,
                        Message = $"線上讀取失敗（{onlineError}），已改用離線備援檔（共 {backupStations.Count} 站）"
                    };
                }

                return new LoadResult
                {
                    Stations = new List<YouBikeStation>(),
                    IsOnline = false,
                    Message = $"線上讀取失敗（{onlineError}），且離線備援檔內容為空。"
                };
            }
            catch (JsonException)
            {
                return new LoadResult
                {
                    Stations = new List<YouBikeStation>(),
                    IsOnline = false,
                    Message = $"線上讀取失敗（{onlineError}），且離線備援檔 JSON 格式錯誤。"
                };
            }
            catch (Exception ex)
            {
                return new LoadResult
                {
                    Stations = new List<YouBikeStation>(),
                    IsOnline = false,
                    Message = $"線上與離線資料皆讀取失敗：{ex.Message}"
                };
            }
        }
    }
}
