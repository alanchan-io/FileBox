# FileBox 設計規格

- 版本：1.0
- 日期：2026年12月5日
- 狀態：待實作（MVP）
- 目標平台：Windows 10/11（x64）
- 介面語言：繁體中文
- 程式語言：C#（.NET 10）

## 1. 產品目標

FileBox 是一個 Windows 常駐小工具，提供一個「浮動暫存架」（Shelf）：

1. 使用者在檔案總管選取檔案或資料夾時，架子從螢幕邊緣出現。
2. 使用者把選取項目拖進架子暫存。
3. 使用者可以自由去尋找目的地資料夾，不需要一直按住滑鼠拖曳。
4. 到目的地後，把項目拖出或按「送出」，選擇複製或移動。

要解決的問題：拖曳檔案時必須一直按住滑鼠去尋找資料夾，過程漫長且容易放錯位置。FileBox 把「選取」與「放到目的地」拆成兩個獨立步驟。

## 2. 核心設計決策

1. **拖入只記路徑**：架子只儲存完整路徑，不複製、不移動、不讀取檔案內容。拖入必須是瞬間的。
2. **傳送時才執行**：真正的複製／移動，發生在最後送到目的地時。
3. **複製／移動可選**：架上有 `[複製] [移動]` 切換；拖出時 Ctrl（強制複製）、Shift（強制移動）由 Windows 處理。
4. **自動出現但不干擾**：選取後只顯示螢幕邊緣的細條（peek），滑鼠靠近或拖曳經過才展開；設定可完全關閉自動出現。
5. **不搶焦點**：浮動架出現時不得搶走檔案總管的焦點。
6. **安全第一**：移動失敗時來源必須保留；不得在傳送成功前刪除任何東西；不得靜默覆寫。

## 3. 使用者流程

1. 使用者在檔案總管選取一或多個檔案／資料夾。
2. 浮動架以邊緣細條出現，顯示暫存數量；滑鼠靠近或拖曳經過時展開。
3. 使用者把選取項目拖進架子。
4. 架子顯示圖示、名稱、大小；原檔案完全不動。
5. 使用者切換到目的地資料夾。
6. 使用者選擇其中一種方式：
   - 把架子項目拖到檔案總管視窗；或
   - 按「送到目前資料夾」。
7. 完成後：
   - 移動成功的項目從架子移除；
   - 複製成功的項目預設保留（可設定清除）；
   - 失敗的項目保留並顯示原因。

## 4. 技術選型

| 層面 | 選擇 | 說明 |
|---|---|---|
| 程式語言 | C# | .NET 10 LTS |
| UI 框架 | WPF | 浮動窗、清單、動畫、拖放 |
| 目標框架 | `net10.0-windows` | x64 |
| 托盤圖示 | H.NotifyIcon.Wpf | 系統托盤與選單 |
| Shell 整合 | Vanara.Windows.Shell + P/Invoke | `IFileOperation`、Shell 圖示、全屏狀態 |
| 檔案總管選取 | `Shell.Application` COM（MVP） | 後續可升級 `IShellWindows`／UIA |
| 拖放 | WPF + OLE `CF_HDROP` | 拖入／拖出 |
| 設定 | System.Text.Json | `%APPDATA%\FileBox\settings.json` |
| 測試 | xUnit | 核心邏輯單元測試 |
| 打包 | `dotnet publish` self-contained（P1） | 免裝 runtime |

### 4.1 實作上的務實選擇

- **檔案總管選取**：MVP 用 late-bound `Shell.Application` COM（`Windows()`、`Document.SelectedItems()`、`Document.Folder.Self.Path`）。它比手寫 `IShellWindows`／`IFolderView` interop 簡單，足以支援一般檔案總管視窗。若遇到 Win11 分頁或穩定性問題，再把 `ExplorerSelectionService` 換成 `IShellWindows` 或 UI Automation；介面不變。
- **複製／移動**：優先使用 `Vanara.Windows.Shell` 的 `IFileOperation` 包裝。若套件 API 造成無法編譯，才退回 `Microsoft.VisualBasic.FileIO.FileSystem` 的 `UIOption.AllDialogs`，並在 `CODEX_REPORT.md` 明確記錄這個偏差。
- **資料夾選擇器**：MVP 可用 `System.Windows.Forms.FolderBrowserDialog`，減少 COM interop。
- **全屏抑制**：P/Invoke `SHQueryUserNotificationState`；若回傳 `QUNS_RUNNING_D3D_FULL_SCREEN`、`QUNS_PRESENTATION_MODE`、`QUNS_QUIET_TIME`，暫停 peek。

## 5. 功能需求

優先級：P0 必須完成；P1 時間許可才做；P2 不在本次範圍。

| ID | 優先 | 需求 | 驗收標準 |
|---|---|---|---|
| FR-01 | P0 | 啟動後常駐系統托盤，不顯示主視窗；托盤選單有「顯示暫存架」「設定」「退出」。 | 啟動 3 秒內托盤圖示出現；按退出後程序結束。 |
| FR-02 | P0 | 全域熱鍵 `Ctrl+Alt+Space` 顯示／隱藏浮動架。 | 在檔案總管及其他前景程式都能觸發；不可重複註冊。 |
| FR-03 | P0 | 浮動架是無邊框、圓角、置頂、不顯示在工作列、出現時不搶焦點的視窗；預設在主要螢幕右緣垂直居中。 | 選取檔案後架子出現，但檔案總管仍是前景；Alt+Tab 不顯示架子。 |
| FR-04 | P0 | 前景是檔案總管且選取 ≥1 項時，500ms 內顯示邊緣 peek；選取清空且架子為空時收起。 | 選取單檔、多檔、資料夾都觸發；切到其他程式不觸發；全屏時不觸發。 |
| FR-05 | P0 | 接受從檔案總管／桌面拖入的 `CF_HDROP` 檔案與資料夾；支援多選；只記路徑；重複路徑去重；上限 50 項；非檔案系統項目拒絕並提示。 | 拖入 3 個檔案顯示 3 項；再拖同一批不增加；拖入資料夾顯示 1 項；原檔位置不變。 |
| FR-06 | P0 | 清單顯示圖示、名稱、檔案大小（資料夾不顯示大小）；可移除單項、清空全部；雙擊在檔案總管顯示所在位置。 | 每項有移除按鈕；清空後顯示空狀態；雙擊開啟正確資料夾並選取該項目。 |
| FR-07 | P0 | 複製／移動切換，預設複製；記住上次選擇；UI 清楚顯示目前模式。 | 切換後重啟仍保留；移動模式有視覺區分。 |
| FR-08 | P0 | 從架子拖出到檔案總管：提供 `FileDrop` + `Preferred DropEffect`；可拖單項或多選；拖出後不自動刪除架子項目；Ctrl／Shift 由 Windows 處理。 | 拖到資料夾後檔案出現；複製模式原檔保留；移動模式原檔消失；架子仍顯示直到手動清除。 |
| FR-09 | P0 | 「送到目前資料夾」：讀取前景檔案總管的資料夾；沒有則開資料夾選擇器；對選取項目（無選取則全部）執行複製或移動；顯示進度；逐項結果；移動成功移除、複製成功保留；失敗保留並顯示原因。 | 在目標資料夾按送出，檔案正確出現；移動後來源消失；複製後來源保留；取消或失敗不刪來源。 |
| FR-10 | P0 | 設定視窗：自動顯示開關、預設模式、複製後保留、開機啟動、熱鍵顯示。設定存 JSON，重啟保留。 | 關閉自動顯示後選取不彈出；設定檔可讀；損壞時回預設。 |
| FR-11 | P0 | 單一實例：重複啟動不開第二個常駐，只叫出架子。 | 第二次啟動後只有一個托盤圖示，架子顯示。 |
| FR-12 | P1 | 全屏／簡報抑制：用 `SHQueryUserNotificationState` 判斷，抑制 peek。 | 全屏播放時選取不彈；退出全屏後恢復。 |
| FR-13 | P1 | 多螢幕與 DPI：記住架子位置；PerMonitorV2；混合 DPI 不模糊。 | 在第二螢幕右緣顯示；縮放 150% 仍清晰。 |
| FR-14 | P1 | 開機啟動：HKCU Run，可關閉。 | 勾選後重開機自動啟動；取消後移除。 |
| FR-15 | P1 | 鍵盤與無障礙：Tab／方向鍵操作、Esc 收起、UIA 名稱完整。 | 不依賴滑鼠可完成選取與送出。 |
| FR-16 | P2 | 虛擬檔案拖出、最近目的地、復原上一次、多語系、自動更新。 | 不在本次 MVP。 |

## 6. 非功能需求

- 啟動到托盤可用 < 3 秒。
- 閒置 CPU < 1%；記憶體 < 150MB。
- UI 操作回應 < 100ms；複製／移動不得凍結 UI。
- 無網路、無遙測、無背景上傳。
- 不使用全域滑鼠／鍵盤 hook。
- 不需要管理員權限（`asInvoker`）。
- 支援長路徑（manifest `longPathAware`）與 Unicode／emoji 檔名。
- 所有使用者可見文字使用繁體中文。
- 日誌只寫本地；預設不記錄完整路徑。
- 程式碼需可維護：服務以介面隔離，核心邏輯有單元測試。

## 7. 系統架構

```
使用者／檔案總管
      │ 選取變更
      ▼
TriggerService ──▶ ShelfWindow ──▶ StagingStore
      │                  │                │
      │ 熱鍵／剪貼簿      │ 拖入／拖出      │ 路徑清單
      ▼                  ▼                ▼
ExplorerSelection   TransferService（IFileOperation）
```

### 7.1 模組職責

- `TriggerService`：前景視窗判斷、Explorer 選取輪詢、熱鍵、全屏抑制、peek 顯示決策。
- `ExplorerSelectionService`：用 `Shell.Application` 讀取目前選取路徑與目前資料夾。
- `ShelfWindow` / `ShelfViewModel`：浮動架 UI、狀態、拖入／拖出、清單操作。
- `StagingStore`：暫存清單；正規化、去重、上限、失效標記。
- `DestinationResolver`：取得目前檔案總管資料夾；失敗時開資料夾選擇器。
- `TransferService`：複製／移動；逐項結果；進度；安全檢查。
- `SettingsService`：JSON 設定載入／儲存；預設值；損壞復原。
- `TrayService`、`HotkeyService`、`SingleInstanceService`、`LogService`。

### 7.2 資料模型

```csharp
public sealed class ShelfItem
{
    public string FullPath { get; init; } = "";
    public bool IsDirectory { get; init; }
    public long? Size { get; init; }
    public DateTimeOffset AddedAt { get; init; } = DateTimeOffset.Now;
    public bool IsMissing { get; set; }
}

public enum TransferMode
{
    Copy,
    Move
}

public sealed class TransferResult
{
    public required ShelfItem Item { get; init; }
    public bool Success { get; init; }
    public string? Error { get; init; }
}
```

## 8. 關鍵技術設計

### 8.1 浮動窗

- WPF 視窗屬性：
  - `WindowStyle=None`
  - `AllowsTransparency=True`
  - `Background=Transparent`
  - `Topmost=True`
  - `ShowInTaskbar=False`
  - `ShowActivated=False`
  - `ResizeMode=NoResize`
- 顯示時用 `SetWindowPos(HWND_TOPMOST, SWP_NOACTIVATE)`，避免搶焦點。
- 使用 `WS_EX_TOOLWINDOW` 讓視窗不出現在 Alt+Tab。
- 圓角 `Border` + 半透明深色背景 + `DropShadowEffect`。
- 預設位置：主要螢幕工作區右緣，垂直居中；記住上次位置。
- 收合狀態：寬約 44px、高約 96px 的邊緣小條，顯示數量。
- 展開狀態：寬約 380px，高度依內容，最大 520px。
- 展開／收合使用 `DoubleAnimation`；尊重 `SystemParameters.ClientAreaAnimation`。
- 滑鼠進入展開；離開且無拖曳時，延遲 800ms 收合；架子為空時可完全隱藏。

### 8.2 檔案總管選取偵測（MVP）

用 `Shell.Application` late-bound COM：

1. `Type.GetTypeFromProgID("Shell.Application")` 建立 COM 物件。
2. `shell.Windows()` 取得目前檔案總管視窗集合。
3. 逐一比對 `window.HWND` 與 `GetForegroundWindow()`。
4. 找到前景視窗後：
   - `window.Document.SelectedItems()` 取得選取項目；
   - 每項 `item.Path` 取得完整路徑；
   - `window.Document.Folder.Self.Path` 取得目前資料夾。
5. 在 `finally` 中用 `Marshal.FinalReleaseComObject` 釋放 COM 物件。

輪詢策略：

- 使用 `DispatcherTimer`，間隔 500ms。
- 只有前景視窗 class 是 `CabinetWClass` 或 `ExploreWClass` 時才查詢。
- 選取路徑集合的正規化字串（排序後以 `\0` 連接）與上次不同時，才更新 UI。
- 選取 ≥1 且自動顯示開啟：延遲 300ms 後顯示 peek。
- 選取變空且架子為空：收合。
- 若 COM 拋出例外：記錄一次、暫停 5 秒再試，不可讓程式崩潰。
- 前景是 FileBox 自己時，不觸發。
- 全屏抑制：`SHQueryUserNotificationState`。
- 設定關閉自動顯示時，完全不輪詢。

> 已知限制：Win11 分頁、桌面圖示、虛擬資料夾可能讀不到正確路徑。MVP 以一般檔案總管視窗為準；失敗時仍可用熱鍵與拖入。

### 8.3 拖入暫存架

- `ShelfWindow.AllowDrop = true`。
- `DragEnter`：若 `DataFormats.FileDrop` 存在，設定 `e.Effects = DragDropEffects.Copy`，展開架子、顯示高亮。
- `DragOver`：同上，保持高亮。
- `DragLeave`：取消高亮；若架子為空則收合。
- `Drop`：
  - 取得 `string[] paths = (string[])e.Data.GetData(DataFormats.FileDrop)`。
  - 逐一驗證 `File.Exists` 或 `Directory.Exists`；無效項目跳過並記錄。
  - `Path.GetFullPath` 正規化；以 `StringComparer.OrdinalIgnoreCase` 去重。
  - 資料夾只記路徑，不遞歸。
  - 上限 50 項；超過部分丟棄並提示。
  - 加入 `StagingStore`；顯示「已暫存 N 個項目」。
- 不讀取檔案內容；大小與圖示非同步取得，失敗時顯示通用圖示。

### 8.4 拖出到檔案總管

- 在清單項目上 `PreviewMouseLeftButtonDown` 記錄起點與項目。
- `MouseMove` 時若左鍵仍按下且移動超過 `SystemParameters.MinimumHorizontalDragDistance`，開始拖曳。
- 建立 `DataObject`：
  - `SetData(DataFormats.FileDrop, paths)`；
  - `SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes((int)effect)))`；
  - `effect` 為 `DragDropEffects.Copy` 或 `DragDropEffects.Move`（與目前模式一致）。
- `DragDrop.DoDragDrop(source, data, DragDropEffects.Copy | DragDropEffects.Move)`。
- 拖曳的項目：若清單有多選，拖曳所有選取項；否則拖曳滑鼠所在項。
- 拖出後**不自動移除**架子項目；顯示「已拖出；如已移動，可清除清單」。
- 不自行刪除來源；移動由 Windows 目標端處理。

### 8.5 送到目前資料夾

- `DestinationResolver`：
  - 用 `Shell.Application` 找前景檔案總管的 `Document.Folder.Self.Path`；
  - 若沒有或不是檔案系統路徑，開 `FolderBrowserDialog`；
  - 使用者取消則中止。
- `TransferService`：
  - 對每個項目計算目的地：`Path.Combine(destFolder, Path.GetFileName(source))`。
  - 檢查來源存在；不存在則標記失敗「找不到來源」。
  - 檢查來源與目的地是否相同；相同則跳過。
  - 移動資料夾到自己的子資料夾：偵測並阻止。
  - 目的地已存在：逐項詢問「覆寫／跳過／取消」；不得靜默覆寫。
  - 複製／移動建議使用 `IFileOperation`；若使用 VB `FileSystem`，必須顯示 `UIOption.AllDialogs` 進度，且先做上述衝突檢查。
  - 在背景 STA 執行緒執行，逐項回報結果；UI 透過 `Dispatcher` 更新。
  - 移動成功才移除架子項目；複製成功依設定保留；失敗保留並顯示原因。
  - 使用者取消：停止後續項目；已完成項目照結果處理；不得刪除未完成的來源。
- 結果摘要：例如「已移動 2 個、失敗 1 個」，失敗項目可展開看原因。

### 8.6 複製／移動切換

- 以 `RadioButton` 或 `ToggleButton` 呈現；`TransferMode` 繫結至 ViewModel。
- 預設 `Copy`；變更時立即存設定。
- 拖出時依模式設定 `Preferred DropEffect`；Ctrl／Shift 由 Windows 覆寫。
- 按「送出」時把模式傳給 `TransferService`。

### 8.7 托盤、熱鍵、單一實例

- 托盤：`H.NotifyIcon.Wpf.TaskbarIcon`；左鍵點擊切換架子；右鍵選單：
  - 顯示暫存架
  - 清空暫存架
  - 設定
  - 開機啟動（勾選）
  - 退出
- 熱鍵：`RegisterHotKey`，`MOD_CONTROL | MOD_ALT` + `VK_SPACE`；用 `HwndSource.AddHook` 接收 `WM_HOTKEY`；結束時 `UnregisterHotKey`。註冊失敗時顯示提示，但托盤仍可用。
- 單一實例：`Mutex` 名稱 `Local\FileBox.SingleInstance`。若已存在，透過 `NamedPipeClientStream` 送 `show` 給第一個實例；第一個實例用 `NamedPipeServerStream` 非同步接收並叫出架子。
- 退出：移除托盤、取消熱鍵、停止輪詢、釋放 Mutex。

### 8.8 設定

路徑：`%APPDATA%\FileBox\settings.json`

```json
{
  "autoShow": true,
  "defaultMode": "Copy",
  "keepAfterCopy": true,
  "autoStart": false,
  "shelfEdge": "Right",
  "shelfTop": null,
  "hotkey": "Ctrl+Alt+Space"
}
```

- 載入時若檔案不存在或損壞：使用預設值；損壞檔備份為 `settings.json.bad`。
- 儲存採原子寫入：寫 `settings.json.tmp`，再 `File.Move(tmp, path, overwrite: true)`。
- 開機啟動：HKCU `Software\Microsoft\Windows\CurrentVersion\Run`，值名 `FileBox`，內容為 `Environment.ProcessPath`。

### 8.9 UI 規格

展開狀態：

```
[FileBox 暫存架]  3 個項目        ⚙  –
- [圖示] 報告.docx          35 KB   ×
- [圖示] 預算.xlsx         128 KB   ×
- [圖示] 產品相片                   ×
模式： (•) 複製   ( ) 移動
送到：C:\Users\...\下載      [送出]
[清空]
```

- 標題：`FileBox 暫存架`。
- 空狀態：`把檔案或資料夾拖進來`。
- 狀態列：`已暫存 3 個項目`、`已移動 2 個、失敗 1 個`。
- 按鈕文字：`送出`、`清空`、`設定`、`收起`。
- 模式文字：`複製`、`移動`。
- 目的地：`送到：<路徑>`；沒有目標時 `送到：選擇資料夾…`。
- 所有文字使用繁體中文。
- 字型：`Segoe UI`，中文用 `Microsoft JhengHei UI`。
- 高對比與鍵盤操作列為 P1。

### 8.10 錯誤處理

- `DispatcherUnhandledException` 與 `AppDomain.UnhandledException`：寫日誌、顯示友善訊息、避免靜默崩潰。
- 每個檔案操作獨立 try/catch；單項失敗不影響其他項目。
- 來源消失：標記 `IsMissing`，顯示警告，允許移除。
- 權限不足：顯示路徑與原因。
- 使用者取消：保持狀態一致，不刪除未完成來源。
- 不靜默覆寫；不自動刪除來源。

## 9. 非目標

- 不支援 macOS／Linux。
- 不支援虛擬檔案拖出（壓縮檔內部、Outlook 附件等）。
- 不做雲端同步、帳號、遙測。
- 不做 Shell 擴充右鍵選單。
- 不做自動更新（P1 之後）。
- 不做檔案預覽或內容索引。
- 不支援瀏覽器或其他 App 內部的選取。

## 10. 交付物

- 可編譯的 Visual Studio／`dotnet` 方案。
- 可執行的 WPF 應用程式。
- 單元測試。
- `README.md`：建置、執行、已知限制。
- `CODEX_REPORT.md`：完成內容、驗證證據、偏差與未完成項目。

## 11. 實作順序

1. 建立 solution、WPF 專案、manifest、測試專案。
2. 資料模型與服務介面；`StagingStore`、`SettingsService`。
3. 浮動架 UI 與收合／展開狀態。
4. 拖入與清單管理。
5. 拖出。
6. 托盤、熱鍵、單一實例。
7. 檔案總管選取 peek。
8. 送到目前資料夾與複製／移動。
9. 測試、README、`CODEX_REPORT.md`。
