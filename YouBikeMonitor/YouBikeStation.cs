using System.Text.Json.Serialization;

namespace YouBikeMonitor
{
    // 代表「一個 YouBike 站點」的資料類別
    public class YouBikeStation
    {
        // --- 對應臺北市 YouBike2.0 JSON 的原始欄位 ---

        [JsonPropertyName("sno")]
        public string StationId { get; set; } = "";

        [JsonPropertyName("sna")]
        public string RawName { get; set; } = "";

        [JsonPropertyName("sarea")]
        public string Area { get; set; } = "";

        [JsonPropertyName("ar")]
        public string Address { get; set; } = "";

        // 注意：實際 JSON 的總停車格是「大寫 Q」的 Quantity
        [JsonPropertyName("Quantity")]
        public int TotalSpaces { get; set; }

        [JsonPropertyName("available_rent_bikes")]
        public int AvailableBikes { get; set; }

        [JsonPropertyName("available_return_bikes")]
        public int AvailableSpaces { get; set; }

        [JsonPropertyName("mday")]
        public string UpdateTime { get; set; } = "";

        // 站點狀態：在 JSON 中是字串 "1"（營運中）或 "0"（暫停營運）
        [JsonPropertyName("act")]
        public string IsActive { get; set; } = "1";

        [JsonPropertyName("latitude")]
        public double Latitude { get; set; }

        [JsonPropertyName("longitude")]
        public double Longitude { get; set; }

        // --- 下面 4 個是畫面顯示與操作專用，不屬於原始 JSON 欄位 ---

        // 記錄這筆站點有沒有被使用者打勾
        [JsonIgnore]
        public bool IsSelected { get; set; }

        // 把站名前面重複的 "YouBike2.0_" 去掉，讓表格與圖表比較乾淨
        [JsonIgnore]
        public string DisplayName => RawName.Replace("YouBike2.0_", "");

        // 判斷是否為異常狀態（暫停營運、無車可借、或車位已滿）
        [JsonIgnore]
        public bool IsAlert => IsActive != "1" || AvailableBikes == 0 || AvailableSpaces == 0;

        // 顯示在畫面上的中文狀態文字
        [JsonIgnore]
        public string StatusText
        {
            get
            {
                if (IsActive != "1") return "暫停營運";
                if (AvailableBikes == 0) return "無車可借";
                if (AvailableSpaces == 0) return "車位已滿";
                return "正常";
            }
        }
    }
}