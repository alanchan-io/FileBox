# FileBox 實作指示

本文件是交給 Codex 的實作規格。請先完整閱讀 `DESIGN.md`，再開始。

## 1. 任務目標

在 `C:\Users\alanc\Desktop\FileBox` 建立一個可編譯、可執行的 Windows WPF 桌面應用程式，完成 `DESIGN.md` 中所有 P0 功能。P1 項目時間許可再做。

完成後，應用程式必須能：

- 啟動後常駐系統托盤。
- 用 `Ctrl+Alt+Space` 顯示／隱藏浮動暫存架。
- 在檔案總管選取檔案／資料夾時顯示邊緣 peek（可關閉）。
- 接受拖入多個檔案／資料夾，只記路徑。
- 從架子拖出到檔案總管。
- 在目標資料夾按「送出」，以複製或移動方式傳送。
- 設定可持久化。

## 2. 環境

- Windows 10/11 x64。
- .NET SDK 10.0.401 已安裝。
- Git 已安裝，但**不要**建立 commit，除非明確被要求。
- 不需要管理員權限。
- 執行時不得連網。

## 3. 專案結構（建議）

```
FileBox/
  FileBox.sln
  src/
    FileBox/
      FileBox.csproj
      App.xaml
      App.xaml.cs
      app.manifest
      Models/
        ShelfItem.cs
        TransferMode.cs
        TransferResult.cs
      Services/
        IStagingStore.cs
        StagingStore.cs
        ISettingsService.cs
        SettingsService.cs
        IExplorerSelectionService.cs
        ExplorerSelectionService.cs
        ITransferService.cs
        TransferService.cs
        IDestinationResolver.cs
        DestinationResolver.cs
        IHotkeyService.cs
        HotkeyService.cs
        ISingleInstanceService.cs
        SingleInstanceService.cs
        ITrayService.cs
        TrayService.cs
        ILogService.cs
        FileLogService.cs
      ViewModels/
        ShelfViewModel.cs
        SettingsViewModel.cs
      Views/
        ShelfWindow.xaml
        ShelfWindow.xaml.cs
        SettingsWindow.xaml
        SettingsWindow.xaml.cs
      Interop/
        NativeMethods.cs
        ShellApplication.cs
      Resources/
        Strings.zh-Hant.resx（或集中字串類別）
  tests/
    FileBox.Tests/
      FileBox.Tests.csproj
      StagingStoreTests.cs
      SettingsServiceTests.cs
      TransferPathTests.cs
  README.md
  CODEX_REPORT.md
```

可以依實際情況調整結構，但必須保持分層清楚。

## 4. 相依套件

必要：

- `H.NotifyIcon.Wpf`（托盤）
- `System.Text.Json`（內建）
- `System.Windows.Forms`（`FolderBrowserDialog`、`Screen`，透過 `<UseWindowsForms>true</UseWindowsForms>`）

建議：

- `Vanara.Windows.Shell`（`IFileOperation`、Shell 圖示）
- `CommunityToolkit.Mvvm`（可選；不用也可以）

測試：

- `xunit`
- `xunit.runner.visualstudio`
- `Microsoft.NET.Test.Sdk`

若 `Vanara.Windows.Shell` 的 API 造成無法編譯，可退回 `Microsoft.VisualBasic.FileIO.FileSystem`，但必須在 `CODEX_REPORT.md` 記錄原因與影響。

## 5. 建置與執行指令

在專案根目錄執行：

```powershell
dotnet restore
dotnet build -c Debug
dotnet test
dotnet run --project src/FileBox
```

如果 `dotnet run` 會卡住終端，改用：

```powershell
dotnet build -c Debug
.\src\FileBox\bin\Debug\net10.0-windows\FileBox.exe
```

## 6. 實作步驟

### 步驟 1：專案骨架

- 建立 `FileBox.sln`、`src/FileBox/FileBox.csproj`、`tests/FileBox.Tests/FileBox.Tests.csproj`。
- `FileBox.csproj`：
  - `<TargetFramework>net10.0-windows</TargetFramework>`
  - `<UseWPF>true</UseWPF>`
  - `<UseWindowsForms>true</UseWindowsForms>`
  - `<Nullable>enable</Nullable>`
  - `<ImplicitUsings>enable</ImplicitUsings>`
  - `<ApplicationManifest>app.manifest</ApplicationManifest>`
  - `<Platforms>x64</Platforms>`
- `app.manifest`：
  - `requestedExecutionLevel level="asInvoker"`
  - `dpiAwareness` 設為 `PerMonitorV2`
  - `longPathAware` 設為 `true`
- 建立 `App.xaml`／`App.xaml.cs`；`ShutdownMode=OnExplicitShutdown`，避免關閉視窗就結束程式。

### 步驟 2：模型與服務

- 依照 `DESIGN.md` 建立 `ShelfItem`、`TransferMode`、`TransferResult`。
- `StagingStore`：
  - `AddPaths(IEnumerable<string> paths)`；
  - 正規化、去重、上限 50；
  - `Remove`、`Clear`、`Items`；
  - 事件 `Changed`。
- `SettingsService`：
  - 載入／儲存 JSON；
  - 預設值；
  - 原子寫入；
  - 損壞時備份並回預設。
- 服務以介面隔離，方便測試。

### 步驟 3：浮動架 UI

- 建立 `ShelfWindow`：
  - 無邊框、透明、置頂、不顯示在工作列、`ShowActivated=False`。
  - 圓角、半透明背景、陰影。
  - 收合狀態：邊緣小條，顯示數量。
  - 展開狀態：清單、模式切換、目的地、送出、清空、設定。
  - 滑鼠進入展開、離開延遲收合。
- 用 `SetWindowPos` 顯示在不搶焦點的位置。
- 視窗位置預設主要螢幕右緣垂直居中；記住位置（P1 多螢幕完整支援）。
- 所有 UI 文字繁體中文。

### 步驟 4：拖入與清單

- `AllowDrop=true`。
- `DragEnter`／`DragOver`／`DragLeave`／`Drop`。
- 只接受 `DataFormats.FileDrop`。
- 驗證檔案／資料夾存在；無效項目提示。
- 加入後更新清單與數量。
- 清單項目顯示圖示、名稱、大小（資料夾不顯示大小）。
- 每項有移除按鈕；雙擊用 `explorer.exe /select,` 顯示所在位置。
- 空狀態文字。

### 步驟 5：拖出

- 清單項目支援拖曳開始。
- 建立 `DataObject`：
  - `FileDrop`；
  - `"Preferred DropEffect"`（4-byte DWORD）。
- `DragDrop.DoDragDrop`。
- 拖出後不自動移除項目。
- 多選時拖曳所有選取項目。

### 步驟 6：托盤、熱鍵、單一實例

- `TaskbarIcon` 托盤圖示；可用程式繪製簡單圖示，或使用 `System.Drawing.SystemIcons.Application`。
- 右鍵選單與左鍵切換。
- `RegisterHotKey` + `WM_HOTKEY`。
- 單一實例 Mutex + Named Pipe。
- 退出時清理資源。

### 步驟 7：檔案總管選取 peek

- 實作 `ExplorerSelectionService`，使用 `Shell.Application` COM。
- `DispatcherTimer` 500ms；只在檔案總管是前景時查詢。
- 選取簽章比對；延遲 300ms 顯示 peek。
- 選取清空且架子為空時收合。
- 全屏抑制。
- 設定關閉時不輪詢。
- 所有 COM 呼叫包 try/catch；例外不得讓程式崩潰。

### 步驟 8：送到目前資料夾

- `DestinationResolver`：目前檔案總管資料夾或 `FolderBrowserDialog`。
- `TransferService`：
  - 逐項檢查來源、目的地、衝突、子資料夾。
  - 複製／移動。
  - 背景 STA 執行；逐項結果。
  - 移動成功移除；複製成功依設定保留；失敗保留。
  - 顯示摘要。
- 進度：使用 Shell 進度對話框或自訂簡單進度；不得凍結 UI。

### 步驟 9：設定視窗

- 自動顯示開關。
- 預設模式（複製／移動）。
- 複製後保留。
- 開機啟動。
- 熱鍵顯示（P1 可改）。
- 儲存後即時生效。

### 步驟 10：測試與文件

- 單元測試：
  - `StagingStore` 去重、上限、移除、清空。
  - `SettingsService` 預設、損壞復原、往返。
  - 路徑衝突／子資料夾檢查。
- `README.md`：建置、執行、使用方式、已知限制。
- `CODEX_REPORT.md`：
  - 完成的功能清單（對應 FR ID）。
  - 建置與測試命令及結果。
  - 手動驗證步驟與結果。
  - 未完成或偏差（例如 IFileOperation 退回 VB FileIO）。
  - 已知問題。

## 7. 限制與禁止事項

- 不要使用全域滑鼠／鍵盤 hook。
- 不要加入網路請求、遙測、自動更新。
- 不要要求管理員權限。
- 不要在成功前刪除來源檔案。
- 不要靜默覆寫目的地。
- 不要修改 `C:\Users\alanc\Desktop\FileBox` 以外的檔案。
- 不要建立 git commit、不要 push。
- 不要把所有程式碼塞進單一檔案；保持服務與 UI 分離。
- 不要用簡體中文 UI 字串。
- 不要讓例外導致程式無聲退出；至少寫日誌並顯示訊息。

## 8. 完成定義（Definition of Done）

以下全部成立才算完成：

1. `dotnet build -c Debug` 成功，0 errors。
2. `dotnet test` 全部通過。
3. 應用程式可啟動，托盤圖示出現。
4. `Ctrl+Alt+Space` 可顯示／隱藏架子。
5. 從檔案總管拖入 2 個檔案與 1 個資料夾，清單正確顯示 3 項。
6. 重複拖入同一批，不重複增加。
7. 從架子拖出到另一個資料夾，檔案出現。
8. 在目標資料夾按「送出」，複製模式成功，來源保留；移動模式成功，來源消失。
9. 目的地有同名檔案時，會詢問而非靜默覆寫。
10. 選取檔案時 peek 出現；關閉自動顯示後不再出現。
11. 設定重啟後保留。
12. 重複啟動只保留一個托盤圖示。
13. `CODEX_REPORT.md` 已填寫，包含建置／測試證據與偏差。

## 9. 回報格式

完成後，請在最終回報中包含：

- 狀態：完成／部分完成／受阻。
- 建置結果（命令與輸出摘要）。
- 測試結果（數量與通過數）。
- 手動驗證清單（逐項打勾或說明）。
- 主要檔案清單。
- 偏差與未完成項目。
- 建議下一步。

請務必先讀 `DESIGN.md` 與本文件，再開始寫程式。
