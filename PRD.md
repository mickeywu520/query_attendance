# PRD: 104 EHR Portal 打卡時間查詢工具 (C# 版)

## 1. 概述

將現有 Python 打卡查詢腳本移植為 C# (.NET Framework 4.7.2) Windows Forms 應用程式，以 system tray 浮動視窗呈現，讓用戶能即時查看今日上班打卡時間、下班倒數與超時統計。

## 2. 現有功能

### 2.1 打卡查詢流程
1. **初始化 Session** — 兩次 GET `loginFOpen.asp` 分別觸發 ASP / ASP.NET Session Cookie
2. **登入** — POST Form Data (companyno, companyid, username, password...)
3. **跟隨導向** — 從登入回應 HTML 中 regex 取出 `location.replace(...)` URL 並 GET
4. **建立 DEPT Session** — GET `/DEPT/` (可接受 403) + GET `/DEPT/Personal_Atten_Error.asp`
5. **查詢打卡** — GET `Personal_Atten_ErrorList.asp?YM1=...&YM2=...&page=1`（支援分頁查詢）
6. **解析 HTML** — regex 解析 `<tr>` / `<td>` 找出當日第一筆「上班」打卡時間

### 2.2 完整功能清單

#### 視窗 UI
- 無邊框穿透浮動視窗（320×56），黑色背景 + TransparencyKey 透明
- 固定螢幕右下角、最上層顯示（TopMost）
- 滑鼠拖曳移動（點擊表單或任一文字區塊）
- 關閉時縮小至系統匣，雙擊 tray 圖示恢復顯示
- 自訂文字顏色（透過 ColorDialog，FullOpen）
- 兩行顯示：第一行上班時間（12pt）、第二行倒數/超時（10pt）

#### 系統匣功能表
| 選項 | 說明 |
|------|------|
| 獲取時間 | 手動即時查詢今日打卡時間 |
| 帳號密碼 | 設定員工編號與密碼，設定後自動查詢 |
| 下班提示詞 | 自訂倒數前綴（預設：距離下班）與超時提示（預設：該下班啦!） |
| 顏色 | 變更文字顏色 |
| 恢復預設 | 顯示視窗並移回右下角 |
| 離開 | 停止計時器、釋放資源、結束程式 |

#### 自動查詢機制（v2 新增）
- 每 10 分鐘自動觸發查詢
- 僅於超過早上 08:30 後執行
- 當日已經查詢成功則不再重複查詢
- 手動「獲取時間」不受影響，可隨時強制查詢

#### 下班倒數邏輯
- 工時規則：打卡時間 + 9 小時 = 預計下班時間
- 時間區間夾緊：最早 17:30 下班、最晚 18:30 下班
- 下班前：顯示 `距離下班: HH:mm:ss`（每秒更新）
- 下班後：顯示 `該下班啦! 超時: HH:mm:ss`（每秒更新）
- 倒數前綴與超時提示均可自訂

## 3. 技術架構

### 3.1 專案結構

```
query_attendance/
├── Program.cs              # 進入點 (Application.Run)
├── Form1.cs                # 主表單：UI、計時器、查詢觸發
├── Form1.Designer.cs       # Designer 自動產生（極簡）
├── AttendanceService.cs    # HTTP 打卡查詢（登入、Session、HTML 解析）
├── AttendanceResult.cs     # 資料模型（Success、ClockInTime、ErrorMessage）
├── CountdownService.cs     # 下班時間計算與倒數/超時格式化
├── App.config              # 設定檔（BaseUrl、CompanyNo、CompanyId）
└── clock_alarm.ico         # 系統匣圖示
```

### 3.2 依賴套件
- 不需 NuGet 套件，全數使用 .NET Framework 4.7.2 內建功能
- `System.Net.Http` — HTTP 通訊
- `System.Windows.Forms.Timer` — 倒數計時與自動查詢
- `System.Drawing` — 顏色選擇
- `System.Configuration` — App.config 讀取

### 3.3 設定檔 (App.config)

```xml
<appSettings>
  <add key="BaseUrl" value="http://192.168.0.11/ehrportal" />
  <add key="CompanyNo" value="84469443" />
  <add key="CompanyId" value="1" />
</appSettings>
```

帳號密碼由用戶透過 tray menu 設定，不儲存在 config 中（記憶體暫存，重啟需重新輸入）。

## 4. 資料模型

```csharp
public class AttendanceResult
{
    public bool Success { get; set; }
    public string ClockInTime { get; set; }     // "2026/06/08 08:45"
    public string ErrorMessage { get; set; }
    public List<AttendanceRecord> Records { get; set; }
}

public class AttendanceRecord
{
    public string CardType { get; set; }   // 卡別 (上班/下班)
    public string Scheduled { get; set; }  // 應打卡
    public string Actual { get; set; }     // 實際打卡
    public string Status { get; set; }     // 狀態
}
```

## 5. 風險與限制

### 5.1 HTML 解析的脆弱性
打卡查詢 API 回傳 HTML 表格，使用 regex 解析。若 EHR Portal 改版或 HTML 結構變動，解析邏輯會失效。

### 5.2 Session / Cookie 生命週期
- ASP Session 與 ASP.NET Session 各有逾時
- 若 Session 過期查詢會失敗，需透過「獲取時間」或自動查詢重試

### 5.3 無持久化
帳密、提示詞、文字顏色均儲存在記憶體中，程式重啟後需重新設定。

## 6. 測試方式

1. **正常流程** — 輸入正確帳密後：
   - 第一行顯示 `上班: XX:XX`
   - 第二行每秒倒數 `距離下班: XX:XX:XX`
   - 超過下班時間後變為 `該下班啦! 超時: XX:XX:XX`

2. **帳密錯誤** — 故意輸入錯誤帳密 → 顯示「查詢失敗」+ 錯誤訊息

3. **手動更新** — 按 tray「獲取時間」重新查詢並更新顯示

4. **自動查詢** — 超過 08:30 且當日尚未查詢成功時，觀察是否每 10 分鐘自動查詢

5. **打卡時間邊界**：
   - 打卡 08:00 → 下班 17:30（早打卡仍以 17:30 為準）
   - 打卡 08:45 → 下班 17:45（08:45 + 9h = 17:45）
   - 打卡 10:00 → 下班 18:30（晚打卡仍以 18:30 為準）

6. **網路異常** — 拔掉網路線或關閉伺服器，確認錯誤訊息正確顯示
