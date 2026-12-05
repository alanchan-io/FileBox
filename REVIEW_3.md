# FileBox 第三輪審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）
- 結論：**PASS WITH MINOR**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- test：`dotnet test` 共 103 tests、103 passed、0 failed、0 skipped，與 `CODEX_REPORT.md` 一致。
- 測試不是 no-op：包含真實 `IFileOperation`、WPF 視窗、Named Pipe、transfer journal、CommandLineToArgvW、WScript stale SendTo 與 production DPI 測試。
- 新增測試有效覆蓋第二輪主要問題；但仍有 production GUI／DPI 變化的驗證缺口，見「未驗證」。

## B1 實測：已修正；第二輪的 1536×960 是 DPI-unaware virtual work area

第二輪把 `1536×960` 當成實際螢幕，並不正確。這次以 **production `FileBox.exe`** 與 **Per-Monitor V2** probe 重新量測。

### 實際 monitor／DPI

- probe thread：`SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)`；production FileBox window 的 `GetWindowDpiAwarenessContext` 也確認為 PMv2。
- `GetMonitorInfo` 的 `rcMonitor`：`0,0,1920,1200`。
- `GetMonitorInfo` 的 `rcWork`：`0,0,1920,1200`。
- `GetDpiForWindow(FileBox HWND)`：`120`。
- `GetDpiForMonitor`（PMv2 probe）：`120`。
- process DPI awareness：`2`（Per-Monitor）；window context：PMv2。
- `SystemParameters.WorkArea` 的 WPF DIP 等值：`1536×960`（1920/1.25、1200/1.25）。

**結論：第二輪的 `1536×960` 是 DPI-unaware probe 的 virtual work area，不是實際螢幕。實際工作區是 1920×1200。**

### production HWND 實測（125%、DPI 120）

| 狀態 | physical HWND rect | WPF DIP 等值 | 是否在 1920×1200 工作區 |
|---|---|---|---|
| 展開（2 items） | `1407,362 – 1910,837` | `1125.6,289.6 – 1528,669.6` | 是 |
| 展開（3 items，單一實例 add 後） | `1407,330 – 1910,869` | `1125.6,264 – 1528,695.2` | 是 |
| 收合 | `1855,535 – 1910,665` | `1484,428 – 1528,532` | 是 |

- 展開右緣距工作區右緣 10 px；收合右緣也距 10 px。
- production `FileBox.exe --add` 的真實 shelf 視窗由 UIA 找到「收起暫存架」按鈕，invoke 後量到收合尺寸；不是只測 calculator。
- `ProductionDpiPlacementTests` 以真正 `FileBox.exe`、PMv2 與實際 HWND 通過。
- **B1 不再列為 Blocker／Major。** 第二輪 report 的 B1 是量測方法錯誤造成的 false positive；本次修正紀錄。

## 發現

### [Minor] m1：M1 的一般 A→B 有測試，但「pointer 已在架子上、用鍵盤切到 B」仍可能沿用 A

- 檔案：`src/FileBox/App.xaml.cs:216-219`、`src/FileBox/Views/ShelfWindow.xaml.cs:460-481`、`src/FileBox/Services/DestinationResolver.cs:52-69`。
- 重現：
  1. 在 A 開啟架子，`ShowShelf` 已 capture A。
  2. 滑鼠停留在架子上，不改滑鼠位置，使用鍵盤（例如 Alt+Tab）把前景切到 Explorer B。
  3. 按架上的「送出」。
- 預期：送到 B，或因為取不到真正前景而開資料夾選擇器。
- 實際：滑鼠沒有重新進入架子，所以不會觸發 `UserInteractionStarted`；架子啟動後 `ReadForegroundSelection()` 因 own process 返回 null，`DestinationResolver` 仍使用 `_capturedForegroundFolder` 的 A。
- 影響：正常滑鼠 A→B 流程會重新進入架子並 capture B；這是少見的鍵盤／pointer 固定情境，仍可能送到舊資料夾。
- 建議修法：在架子即將被 activated 時，若沒有「本次 interaction」的 capture，要求資料夾選擇器；或記錄 capture 的來源時間／是否曾在最近一次前景變更後進入架子。新增 pointer 不移動、foreground 變 B 的 UI-level 測試。

### [Minor] m2：復原掃描遇到目錄列舉失敗時，可能刪除不應刪的 terminal journal

- 檔案：`src/FileBox/Services/TransferRecoveryService.cs:193-233`（`DiscoverCandidate` 的 `Directory.EnumerateFileSystemEntries` 失敗會吞掉 exception，只保留 journal 明示路徑）、`:57-85`（`CanSafelyDiscardStaleJournal` 對 Completed／Failed／Canceled 回 true）。
- 重現：
  1. 建立一個 Completed／Failed journal，但其 destination 目錄存在、列舉因 ACL／IO 失敗。
  2. 啟動掃描。
- 預期：列舉失敗時不要清理 journal，保留 recovery metadata。
- 實際：`DiscoverCandidate` 回傳沒有 artifact；`Scan` 看到 terminal phase 且目錄存在，就刪除 journal。備份／failed artifact 可能仍在，但不會再提示。
- 影響：在權限或暫時 IO 問題下遺失 recovery prompt；artifact 本身未被刪除。
- 建議修法：讓 `DiscoverCandidate` 回傳「列舉是否完整」；不完整時 `Scan` 保留 journal，不要呼叫 `CanSafelyDiscardStaleJournal`。

### [Minor] m3：`Restore()` 只使用 journal 的 BackupPath，沒有使用掃描出的 `candidate.BackupArtifacts`

- 檔案：`src/FileBox/Services/TransferRecoveryService.cs:87-100`；`src/FileBox/Models/TransferJournal.cs:37-45`。
- 重現：
  1. 建立 pending journal，journal 的 `BackupPath` 為 null，但 destination 目錄有符合 `.name.filebox-backup-*` 的 artifact。
  2. `Discover()` 找到 `BackupExists=true`，UI 的「還原備份」按鈕可用。
  3. 按還原。
- 預期：使用掃描出的 backup artifact 還原，或至少不要讓按鈕可用。
- 實際：`Restore()` 只看 `journal.BackupPath`，因 null 直接回「找不到可還原的備份」；UI 已提供看似可用的按鈕。
- 影響：orphan backup 的復原路徑不完整；資料仍保留，但使用者看到 restore 失敗。
- 建議：`Restore` 在 `journal.BackupPath` 不存在時使用 `candidate.BackupArtifacts`，或把 `CanRestore` 改成與 journal 路徑一致。補 orphan backup 測試。

### [Minor] m4：`--add` 後的未知 `--foo` 會被當成路徑，而不是參數錯誤

- 檔案：`src/FileBox/Services/CommandLineParser.cs:31-53`、`:115-119`。
- 重現：`FileBox.exe --add --unknown`。
- 預期：可讀的「未知參數」錯誤，或至少不要當成有效路徑。
- 實際：`IsKnownOption` 只認 `--add`／`--manifest`；`--unknown` 被加入 paths，最後由 `StagingStore` 標為無效路徑。
- 影響：低；不崩潰，但錯誤訊息較不明確。
- 建議：`--add` 後遇到非路徑、以 `--` 開頭且不是 `--` 終止符的 token，回報參數錯誤。

### [Minor] m5：production 級 DPI 100%／150%／多螢幕與實際 SendTo GUI 尚未驗證

- 檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs`、`ShelfPlacementCalculatorTests.cs`、`SendToShortcutServiceTests.cs`。
- 目前：
  - 125% 有 production HWND 實測；100%／150% 只有 calculator 測試；多螢幕沒有 production 測試。
  - SendTo 有 WScript／temp SendTo 測試，但沒有在真實 Explorer「右鍵 → 傳送到 → FileBox」完成一次。
  - `--manifest` 只有 parser 測試，沒有以 production exe 啟動 manifest。
- 影響：測試全綠不等於所有實際 GUI／縮放／監聽器／Shell SendTo 都已被證實。
- 建議：補 production 100%／150%／多螢幕 HWND 測試，以及在可接受環境做一次實際 SendTo 與 manifest 啟動。

### [Nit] n1：ShelfWindow 的定位 log 印的是 fallback work area，不是實際 monitor work area

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:261-265`。
- 實際 monitor 路徑成功時，log 仍印 `fallbackWorkArea`；在 125% 會看到 `工作區=1536×960` 但 target 是 1920 座標，容易誤導下一次審查。
- 建議：印出 `monitorWorkArea ?? fallbackWorkArea`，並標示來源。

### [Nit] n2：ProductionDpiPlacementTests 以硬編碼中文視窗標題尋找 shelf

- 檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs:162-167`。
- 視窗標題是 product UI 字串；若未来改文案，測試會找不到 shelf 而不是清楚失敗。
- 建議：改用 process + window class／或 product exported automation name，並保留標題 fallback。

## 已驗證通過的項目

- `dotnet build -c Debug`：0 warnings、0 errors。
- `dotnet test`：103/103 pass。
- **B1**：production PMv2、1920×1200 work area、DPI 120；expanded `1407,362–1910,837`、collapsed `1855,535–1910,665`，兩者都在工作區內；production test 通過。
- **M1 一般流程**：`DestinationResolver` 先讀真正 foreground Explorer，再使用本次 interaction capture；`UserInteractionStarted`／Ended 與 `ClearActivationCapture` 已接上；`CaptureA_ThenForegroundB_ResolvesToB` 測試通過；沒有恢復背景 selection polling。
- **M2**：`IsInstalled()` 讀回 TargetPath／Arguments 並比對目前 exe 與 `--add`；stale target 測試、Install 修復、WScript partial cleanup 測試通過。
- **M3**：RecoveryWindow 三態（Close／Keep／Restore）；X／Esc 保留 journal；只有 Keep 才 `AcknowledgeKeep`；UI smoke 關閉後 Choice=Close，policy 測試通過。
- **m1**：production DPI 測試 103 tests 中通過，且本輪獨立 HWND 量測一致。
- **m2**：capture A→foreground B 測試通過。
- **m3**：stale SendTo target 測試與修復通過。
- **m4**：`--add --weird.txt`、`--` 終止符、已知 option 分隔測試通過。
- **m5**：WScript／Service partial `.lnk` 清理測試通過。
- **m6**：Completed／CompletedWithBackup／Failed／Canceled 無 artifact journal 清理測試通過；Transferring 無 artifact 保留測試通過。
- **n1**：`TransferResult.WasCanceled` 明確表示取消。
- **n2**：failedOutputPath 只列一次，`failedOutputReported` 邏輯有處理。
- **功能 A**：
  - `--add` 兩個檔案實際啟動：shelf 展開，UIA 顯示 `2 個項目`、`已加入 2 個項目`。
  - 第二個 `--add`（含 quoted space path）程序退出；程序數維持 1；shelf 更新為 3 個項目；前景在 add 前後都是同一個 HWND（未搶焦點）。
  - 單一實例 `add` 與舊 `show` 有 Named Pipe 測試。
  - `AutoShow`／`TriggerService` 已移除；沒有背景選取 polling；沒有自動 peek。
  - SendTo 捷徑 target／arguments／working directory、stale target 修復、remove 僅刪 FileBox.lnk、WScript 讀回有測試。

## 未驗證／無法驗證

- **Explorer 右鍵「傳送到 → FileBox」實際 GUI**：未在可操作的真實 Explorer 完成；只有 SendTo 捷徑內容、temp SendTo、pipe add 分層測試。
- **真實 `%APPDATA%\Microsoft\Windows\SendTo\FileBox.lnk` 安裝／移除**：依工作目錄限制未修改使用者真實 SendTo；以 temp 目錄 + WScript 測試。
- **`--manifest` production 啟動**：只有 parser 測試。
- **不自動 peek 的 production GUI**：由 `FeatureARegressionTests` 與程式碼確認沒有 TriggerService／AutoShow／背景 polling；沒有在真實 Explorer 選取檔案做 GUI 觀察。
- **M1 的 production A→B GUI**：由 service/integration tests 與程式路徑驗證；沒有實際 Explorer 導航／滑鼠操作。
- **M2 的實際 stale `%APPDATA%` 捷徑**：WScript stale 測試使用 temp；沒有實際 `%APPDATA%`。
- **M3 的實際啟動 recovery prompt**：UI smoke 與 policy 測試；沒有實際建立 pending journal 後從 Explorer/first run 操作。
- **100%／150%／多螢幕 production HWND**：只有 calculator 測試與 125% production 實測。
- **熱鍵／托盤／拖入／拖出／複製／移動的完整 GUI 回歸**：本輪沒有重跑；既有 service／UI smoke 測試仍通過。
- **CPU／記憶體／啟動時間 NFR、正常退出清理**：未以 production 儀器量測。

## 建議下一步

1. 不需要再阻擋在 B1；B1 的 production 125% 已證實正常。
2. 修 m1 邊界：pointer 固定時 foreground 變更仍需避免使用舊 A；至少要有 UI-level capture/interaction 測試。
3. 修 m2／m3：列舉失敗不要清 journal；orphan backup 的 `Restore` 要使用 `candidate.BackupArtifacts` 或讓按鈕不可用。
4. 修 m4 的未知參數錯誤即可。
5. 補 100%／150%／多螢幕 production 測試、真實 SendTo 右鍵與 `--manifest` production 啟動。
6. 完成後可進入下一階段；目前沒有 Blocker／Major。
