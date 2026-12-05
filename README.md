# FileBox

FileBox 是一個 Windows 常駐的浮動暫存架。使用者可從檔案總管的「傳送到」選單加入檔案或資料夾，再切換到目的地執行複製或移動，不必持續按住滑鼠拖曳。

本專案使用 C#、.NET 10 與 WPF，目標框架為 `net10.0-windows`，以 Windows 10/11 x64 為支援平台。

## 建置需求

- Windows 10 或 Windows 11 x64
- .NET SDK 10.0.401 或相容的 .NET 10 SDK
- PowerShell

## 建置與測試

在專案根目錄執行：

```powershell
dotnet restore
dotnet build -c Debug
dotnet test
```

直接執行建置後的程式：

```powershell
.\src\FileBox\bin\Debug\net10.0-windows\FileBox.exe
```

## 使用方式

1. 啟動 FileBox 後，程式會常駐系統托盤，不會顯示主視窗。
2. 在檔案總管選取一個或多個檔案／資料夾，按右鍵 → **傳送到 → FileBox**。架子會展開並顯示「已加入 N 個項目」；單純選取檔案不會自動彈出。
3. 用 `Ctrl+Alt+Space` 顯示或隱藏暫存架；也可按托盤圖示。
4. 仍可直接從檔案總管拖入多個檔案或資料夾。FileBox 只記錄完整路徑，不搬動、複製或刪除來源。
5. 在清單中可多選項目、逐項移除、清空，或雙擊項目在檔案總管顯示所在位置。
6. 使用「複製／移動」切換傳送模式：
   - 將項目拖到檔案總管；Windows 仍可用 `Ctrl`／`Shift` 臨時改變效果。
   - 或按下「送出」，傳送到目前檔案總管資料夾；找不到可用資料夾時會開啟資料夾選擇器。
7. 目的地列會顯示「自動偵測目前資料夾」、「本次」或「已鎖定」狀態。「變更」選單可跟隨目前資料夾、手動選擇一次，或明確勾選「保持鎖定」；手動選擇在成功送出後回到自動，鎖定則持續到選擇「跟隨目前資料夾」。
8. 傳送結果區的「開啟目的地」只會開啟最近一次實際成功送達的資料夾；全部失敗、目的地已不存在或無法存取時不會啟用。
9. 同名項目會逐項詢問「覆寫／略過／取消」，不會靜默覆寫。

浮動架依目前監視器的實體工作區與 DPI 換算位置，支援 `DpiChanged` 與顯示設定變更；100%、125%、150%、200% 與多螢幕配置由 placement matrix 覆蓋，實際 production 125% HWND 已量測在工作區內。

托盤右鍵選單提供：

- 顯示暫存架
- 清空暫存架
- 設定
- 開機啟動
- 退出

設定視窗可調整預設複製／移動模式、複製成功後是否保留，以及開機啟動。

## 安裝／移除「傳送到 FileBox」

托盤右鍵選單提供：

- **安裝右鍵選單（傳送到 FileBox）**
- **移除右鍵選單**

安裝會在以下位置建立 FileBox 專用捷徑，不需要管理員權限：

```text
%APPDATA%\Microsoft\Windows\SendTo\FileBox.lnk
```

捷徑 target 是目前 FileBox 執行檔，arguments 為 `--add`，working directory 為執行檔所在資料夾。移除時只會刪除 `FileBox.lnk`，不會動到其他 SendTo 項目。

第一次正常啟動時若尚未安裝，FileBox 會詢問一次是否安裝；使用者選「是」才會建立捷徑。

## 命令列

直接加入路徑：

```powershell
FileBox.exe --add "C:\檔案.txt" "C:\資料夾" "C:\emoji 😀.txt"
```

使用 JSON 路徑陣列處理較長選取：

```json
[
  "C:\\檔案.txt",
  "C:\\資料夾",
  "C:\\emoji 😀.txt"
]
```

```powershell
FileBox.exe --manifest "C:\selection.json"
```

若 FileBox 已在執行，新程序會透過單一實例 Named Pipe 轉交路徑，然後退出。

## 檔案安全行為

- 移動只有在 Shell `IFileOperation` 成功且目的地已存在、來源已不存在時，才會從暫存架移除。
- 複製成功後依設定保留或移除暫存架項目，但不會刪除來源。
- 使用者選擇覆寫時，原本的同名目的地會先改名成暫時備份；傳送失敗時會嘗試還原。
- 在移動舊目的地之前會先寫入 atomic transfer journal。程式若中斷，下次啟動會掃描 journal 所指資料夾中的 `.filebox-backup-*`、`.filebox-failed-*`、`.filebox-partial-*`，提供「還原備份」或「保留目前狀態」提示。
- 傳送失敗或取消的項目保留在暫存架，並顯示逐項原因。
- 手動選擇的目的地若不存在或無法存取，會顯示原因並要求重新選擇，不會靜默改送到其他資料夾。
- 資料夾不能被移動或複製到自己的子資料夾。

## 資料位置

- 設定：`%APPDATA%\FileBox\settings.json`
- 損壞設定備份：`%APPDATA%\FileBox\settings.json.bad`
- 未完成傳送 journal：`%LOCALAPPDATA%\FileBox\transfers`
- 本機記錄：`%LOCALAPPDATA%\FileBox\logs\filebox.log`

記錄檔預設不寫入完整檔案路徑或例外訊息內容。

## 隱私與限制

- 執行時不連網、不包含遙測、不上傳檔案。
- 不使用全域滑鼠或鍵盤 hook；熱鍵使用 `RegisterHotKey`。
- 選取檔案後不會背景輪詢或自動顯示架子；只有 SendTo、拖入、熱鍵、托盤或命令列會觸發。
- DSH 複審時已實際用 `Ctrl+Alt+Space` 完成顯示／隱藏；先前一次環境探針曾取得 Win32 1409，代表該組合鍵可能被其他程式暫時占用。FileBox 遇到占用時會顯示托盤通知，托盤與拖放仍可使用；釋放衝突後重新啟動 FileBox 即可再註冊。
- 檔案總管選取偵測使用 `Shell.Application` COM。桌面圖示、虛擬資料夾、部分 Windows 11 分頁或特殊 Shell 命名空間可能讀不到。
- 目前會依視窗所在監視器重新定位；跨次啟動的多螢幕位置記憶、完整鍵盤無障礙與 self-contained 發行仍屬 P1。
- 程式以一般使用者權限執行；受系統保護的目的地仍需由 Windows 顯示權限提示。
- SendTo 位於「傳送到」子選單，不是 Shell extension 或 Win11 新式右鍵選單。
- 檔案總管會把選取路徑附加到 SendTo arguments；超大量選取可能受 Windows 命令列長度限制，請改用 `--manifest` 或分批加入。

## 驗證

`dotnet test` 包含：

- 暫存去重、50 項上限、失效來源與事件
- 設定預設、損壞復原與 JSON 往返
- 同名衝突、子資料夾阻擋與部分輸出隔離
- WPF 視窗 XAML／繫結 smoke test
- 100%／125%／150%／200% 與多螢幕 DPI 定位回歸，以及實際 125% HWND 邊界量測
- Named Pipe 單一實例
- `FileDrop` 與 `Preferred DropEffect` 資料契約
- 無前景 Explorer 時的目的地選擇器 fallback
- transfer journal、中斷復原、取消還原失敗與復原提示
- Windows `CommandLineToArgvW` 命令列／manifest 解析
- Named Pipe `add` 轉發與舊 `show` 相容
- SendTo 捷徑 target／arguments／working directory 與只刪除 FileBox 捷徑
- 已移除 AutoShow／TriggerService 的回歸檢查
- Auto／ManualOnce／Locked 目的地狀態、無效目的地與失敗／取消保留
- 「開啟目的地」使用實際成功路徑、全部失敗與目的地刪除邊界
- 真實 `IFileOperation` 檔案及資料夾複製／移動

