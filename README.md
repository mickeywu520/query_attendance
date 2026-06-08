# 打卡查詢工具

104 EHR Portal 打卡時間查詢工具 — 以 system tray 浮動視窗即時顯示今日上班時間、下班倒數與超時統計。

## 功能一覽

- **即時打卡查詢** — 連接公司 EHR Portal 自動查詢今日上班打卡時間
- **自動更新** — 每天 08:30 後每 10 分鐘自動查詢一次，成功後即停止，避免無效流量
- **手動更新** — 隨時可透過 tray 選單「獲取時間」強制重新查詢
- **下班倒數** — 第一行顯示上班時間，第二行每秒倒數距離下班時間
- **超時統計** — 超過下班時間後自動切換為超時顯示
- **自訂提示詞** — 可修改倒數前綴與超時提示文字
- **文字顏色** — 自由選擇顯示顏色
- **浮動顯示** — 無邊框穿透視窗，固定於螢幕右下角，可拖曳移動

## 系統需求

- 作業系統：Windows 7 SP1 以上
- 執行環境：[.NET Framework 4.7.2](https://dotnet.microsoft.com/download/dotnet-framework/net472) 或更新版本
- 網路：需可連線至公司 EHR Portal（預設 `http://192.168.0.11/ehrportal`）

## 使用說明

### 初次使用

1. 執行 `query_attendance.exe`
2. 在工作列系統匣找到時鐘圖示，按右鍵
3. 選擇「帳號密碼」，輸入員工編號與密碼
4. 按下確定後會自動查詢今日打卡時間

### 日常使用

- 程式啟動後自動常駐於系統匣
- 上班時間會顯示在螢幕右下角的浮動視窗
- 確認打卡成功後即可關閉視窗（會縮小至系統匣，不會退出）

### 系統匣功能

| 功能 | 說明 |
|------|------|
| 獲取時間 | 手動重新查詢今日打卡 |
| 帳號密碼 | 修改員工編號與密碼 |
| 下班提示詞 | 自訂倒數前與下班後的顯示文字 |
| 顏色 | 調整文字顯示顏色 |
| 恢復預設 | 顯示主視窗並移回右下角 |
| 離開 | 完全結束程式 |

## 設定檔

編輯執行檔同目錄下的 `query_attendance.exe.config`（若無則建立），可修改伺服器連線設定：

```xml
<configuration>
  <appSettings>
    <add key="BaseUrl" value="http://192.168.0.11/ehrportal" />
    <add key="CompanyNo" value="84469443" />
    <add key="CompanyId" value="1" />
  </appSettings>
</configuration>
```

> 帳號密碼不儲存在設定檔中，每次重啟程式需重新輸入。

## 下班時間計算規則

- 一天工時 8 小時 + 1 小時休息 = 9 小時總跨度
- 下班時間 = 打卡時間 + 9 小時
- 最早下班：17:30（打卡早於 08:30 時）
- 最晚下班：18:30（打卡晚於 09:30 時）

## 建置方式

```bash
# 使用 MSBuild (Visual Studio 2022)
MSBuild.exe query_attendance.sln /p:Configuration=Release /p:Platform="Any CPU"

# 或直接使用 Visual Studio 開啟 query_attendance.sln 建置
```

## 技術架構

| 元件 | 說明 |
|------|------|
| 語言 | C# 7.3 |
| 框架 | .NET Framework 4.7.2 |
| UI | Windows Forms (無邊框穿透視窗) |
| HTTP | HttpClient + CookieContainer |
| 解析 | Regex HTML 解析 |
| 計時 | System.Windows.Forms.Timer |
