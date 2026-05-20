# PRD: 104 EHR Portal 打卡時間查詢工具 (C# 版)

## 1. 概述

將現有 Python 打卡查詢腳本移植為 C# (.NET Framework 4.7.2) Windows Forms 應用程式，整合至現有的 system tray 浮動視窗中，讓用戶能即時查看今天打卡上班時間。

## 2. 現狀分析

### Python 版本現有流程
1. **初始化 Session** — 兩次 GET `loginFOpen.asp` 分別觸發 ASP / ASP.NET Session Cookie
2. **登入** — POST Form Data (companyno, companyid, username, password...)
3. **跟隨導向** — 從登入回應 HTML 中 regex 取出 `location.replace(...)` URL 並 GET
4. **建立 DEPT Session** — GET `/DEPT/` (可接受 403) + GET `/DEPT/Personal_Atten_Error.asp`
5. **查詢打卡** — GET `Personal_Atten_ErrorList.asp?YM1=...&YM2=...&page=1`
6. **解析 HTML** — regex 解析 `<tr>` / `<td>` 找出當日打卡時間

### C# 現有實作
- .NET Framework 4.7.2 WinForms
- `Form1.cs`: 無邊框浮動視窗 (300×50)，黑色背景 + TransparencyKey 達成透明
- 固定顯示 `lblDisplay.Text = "你好"`
- System Tray `NotifyIcon` + `ContextMenuStrip` (顯示視窗, 離開)
- 視窗可拖曳、預設右下角、關閉時隱藏至 tray

## 3. 目標

1. 程式啟動時先顯示「未設定帳密」狀態，用戶需先透過 tray menu 輸入帳密
2. 輸入帳密後自動查詢今日打卡上班時間
3. 成功獲取打卡時間後，動態顯示：
   - **第一行：** `上班: 08:45`（靜態，打卡時間）
   - **第二行：** `距離下班: 07:15`（每秒倒數更新，直到下班時間）
   - 超過下班時間後，改為：`該下班啦!` + `超時: 01:30`（累計 overtime，每秒更新）
4. 若查詢失敗，顯示 `查詢失敗`，用戶可透過 tray icon 右鍵 → **獲取時間** 重新查詢
5. tray menu 提供 **帳號 / 密碼** 選項讓用戶設定或修改
6. 用戶按 "離開" 後再點 exe 重開，timer 重新從頭計算

## 4. 實作計劃

### 4.1 新增 `AttendanceService` 類別

封裝完整 HTTP 通訊邏輯，與 Python 流程對應：

| 步驟 | Python | C# |
|------|--------|-----|
| Session 管理 | `requests.Session()` | `CookieContainer` + `HttpClientHandler` |
| 初始化 Session | 2 次 GET `loginFOpen.asp` | `HttpClient.GetAsync()` × 2 |
| 登入 | POST Form Data | `FormUrlEncodedContent` POST |
| 跟隨導向 | regex + GET | regex + `HttpClient.GetAsync()` |
| 建立 DEPT | GET `/DEPT/` + GET Error.asp | `HttpClient.GetAsync()` × 2 |
| 查詢打卡 | GET ErrorList.asp?params | `HttpClient.GetAsync()` with query string |
| 解析 HTML | regex (`<tr>`, `<td>`, date pattern) | `HtmlAgilityPack` 或 regex |
| 回傳結果 | 直接 print | 回傳 `AttendanceResult` 物件 |

**`AttendanceResult` 資料結構：**
```csharp
public class AttendanceResult
{
    public bool Success { get; set; }
    public string DisplayText { get; set; }   // "上班: 08:45" or "查詢失敗: ..."
    public string ClockInTime { get; set; }    // "08:45"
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

### 4.2 設定檔 (App.config)

```xml
<appSettings>
  <add key="BaseUrl" value="http://192.168.0.11/ehrportal" />
  <add key="CompanyNo" value="84469443" />
  <add key="CompanyId" value="1" />
  <add key="Username" value="" />
  <add key="Password" value="" />
</appSettings>
```

> 考量：帳號密碼由用戶透過 tray menu 設定，不儲存在 config 中（或可選儲存加密後的值）。

### 4.3 UI 修改 (`Form1.cs`)

| 項目 | 修改內容 |
|------|---------|
| 視窗大小 | 從 `300×50` 增加為 `300×80`，容納兩行文字 |
| 顯示元件 | 改用兩個 Label：`lblLine1`（上班時間）、`lblLine2`（倒數/超時），各 18pt 字體 |
| 啟動時 | 檢查有無帳密，無 → 兩行都顯示提示，有 → 自動查詢 |
| Tray Menu | 新增 **"獲取時間"**、**"帳號"**、**"密碼"** 三個選項 |
| 帳密輸入 | 點選 tray "帳號"/"密碼" 跳出 InputBox 讓用戶輸入 |
| 下班計時器 | `Timer` 每 1 秒觸發一次，更新 `lblLine2` 倒數文字 |

### 4.4 下班倒數邏輯 (`CountdownService`)

**工時規則：**
- 一天工時 8 小時 + 1 小時休息 = 9 小時總跨度
- 最早打卡 08:30 → 下班 17:30
- 最晚打卡 09:30 → 下班 18:30

**下班時間計算公式：**
```
rawEndTime = clockInTime + 9h
endTime = clamp(rawEndTime, 17:30, 18:30)
```
即：若 rawEndTime < 17:30 則 endTime = 17:30（打卡早於 08:30 時）
　　若 rawEndTime > 18:30 則 endTime = 18:30（打卡晚於 09:30 時）

**顯示邏輯（每秒更新）：**

| 時段 | lblLine1 | lblLine2 |
|------|----------|----------|
| 查詢成功，目前時間 < 下班時間 | `上班: 08:45` | `距離下班: 07:15` |
| 目前時間 ≥ 下班時間 | `上班: 08:45` | `該下班啦!` + `超時: 01:30` |
| 查詢失敗 | `查詢失敗` | `(錯誤訊息)` |
| 尚未設定帳密 | `請設定帳密` | `Tray 右鍵輸入` |

**計時器行為：**
- 成功取得打卡時間 → 啟動 1 秒 `Timer`
- 每次 tick → 計算 `endTime - now`，格式化為 `HH:mm`，更新 `lblLine2`
- 若 now ≥ endTime → 改顯示 `超時: HH:mm`（`now - endTime`）
- 程式關閉後重開 → timer 重新初始化

### 4.5 NuGet 套件

目標 `v4.7.2`，不需額外套件（內建 `System.Net.Http`、`System.Windows.Forms.Timer` 已足夠）。

## 5. 風險與困難點

### 5.1 HTML 解析的脆弱性
**現狀：** 打卡查詢 API 回傳的是 HTML 表格 (ASP 傳統頁面)，Python 用 regex 解析 `<tr>`/`<td>`。
**風險：** 若 EHR Portal 改版、欄位順序變動、HTML 結構微調，解析邏輯就會失效。
**建議選項：**

| 選項 | 做法 | 優點 | 缺點 |
|------|------|------|------|
| A. 續用 HTML 解析 | 移植 regex 到 C# (或改用 HtmlAgilityPack) | 不需改動 Server | 脆弱，維護成本高 |
| B. Server 加開 JSON API | 要求 EHR 團隊新增 `/api/attendance` 回傳 JSON | 穩定、乾淨 | 需跨團隊協調，時程長 |
| C. 中間層轉接 | 寫一個輕量 Web API 代理，由它爬 HTML 轉 JSON | C# client 接 JSON | 多一層維護 |

**建議短期走 A**（移植現有邏輯），長期推動 B。

### 5.2 Session / Cookie 生命週期
- ASP Session (`ASPSESSIONIDCCTRCRCB`) 與 ASP.NET Session (`ASP.NET_SessionId`) 各有逾時
- `ehrPortal_login` 可能也有有效期限
- 若 Session 過期，查詢會失敗，用戶需透過 tray 選單重試

### 5.3 非同步 vs 同步
- `HttpClient` 應使用非同步 (`async/await`)
- Form 啟動事件 `OnLoad` / `Shown` 中無法直接 `await`，需使用 `async void` 或 task fire-and-forget

## 6. 實作優先級

| 優先級 | 項目 | 預計工時 |
|--------|------|---------|
| P0 | `AttendanceService` 主流程 (登入 + 查詢) | 4h |
| P0 | HTML 解析邏輯 (regex 移植) | 2h |
| P0 | UI 整合 (雙行 Label + tray "獲取時間") | 1h |
| P0 | tray 帳號/密碼 InputBox 輸入功能 | 1h |
| P0 | 下班倒數 Timer + `CountdownService` 邏輯 | 1.5h |
| P1 | 錯誤處理 & 重試機制 | 1h |
| P2 | 視窗大小調整、字型美化 | 0.5h |

**總計：約 11h**

## 7. 測試方式

1. **正常流程** — 輸入正確帳密後：
   - 第一行顯示 `上班: XX:XX`
   - 第二行每秒倒數 `距離下班: XX:XX`
   - 超過下班時間後變為 `該下班啦!` + `超時: XX:XX`
2. **帳密錯誤** — 故意輸入錯誤帳密 → 顯示 "查詢失敗"
3. **tray 更新** — 按 "獲取時間" 重新查詢並更新顯示
4. **重啟測試** — 按離開 → 重開 exe → timer 重新計算
5. **邊界測試：**
   - 打卡 08:00 → 下班 17:30（早打卡仍以 17:30 為準）
   - 打卡 08:45 → 下班 17:45（08:45 + 9h = 17:45）
   - 打卡 10:00 → 下班 18:30（晚打卡仍以 18:30 為準）
6. **網路異常** — 拔掉網路線啟動，確認錯誤訊息正確

## 8. 附錄：Python → C# 對照 Mapping

| Python | C# |
|--------|-----|
| `requests.Session()` | `HttpClient` + `HttpClientHandler { CookieContainer }` |
| `session.get(url, headers)` | `httpClient.GetAsync(url)` |
| `session.post(url, data)` | `httpClient.PostAsync(url, formContent)` |
| `re.search(pattern, text)` | `Regex.Match(text, pattern)` |
| `re.findall(pattern, text, re.DOTALL)` | `Regex.Matches(text, pattern, RegexOptions.Singleline)` |
| `BeautifulSoup` / regex parsing | `HtmlAgilityPack.HtmlDocument` |
| `getpass.getpass()` | 文字方塊 / App.config |
| `time.sleep(0.5)` | `Task.Delay(500)` |
