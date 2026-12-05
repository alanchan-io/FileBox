# FileBox 第四輪審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）
- 結論：**PASS WITH MINOR**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- test：`dotnet test` 共 107 tests、107 passed、0 failed、0 skipped，與 `CODEX_REPORT.md` 一致。
- 測試不是 no-op：包含真實 `IFileOperation`、WPF 視窗、Named Pipe、transfer journal、CommandLineToArgvW、WScript stale SendTo、production `--add`／`--manifest` 與 production DPI。
- 第三輪 m1–m5／n1–n2 的程式碼與測試都已存在；仍有下列 test-only／unverified 缺口。

## 第三輪 m1–m5／n1–n2 驗證

### m1：activation／interaction capture

- 已實作：
  - `ShelfWindow.UserActivated` event（`Views/ShelfWindow.xaml.cs:67`）。
  - `OnWindowPreviewMouseDown()` 在視窗尚未 active 時，先設定 `_captureRequestedForPointerSequence`，並在 activation 前觸發 `UserInteractionStarted`（`ShelfWindow.xaml.cs:478-487`）。
  - `OnActivated()` 若本次 pointer sequence 已 capture，就不呼叫 `UserActivated`；否則由 App 清除舊 capture（`ShelfWindow.xaml.cs:807-831`、`App.xaml.cs:216-221`）。
  - `OnDeactivated()` 清除 interaction capture（`ShelfWindow.xaml.cs:822-831`）。
- 預期行為：pointer 留在架上、以鍵盤切到 Explorer B 後按送出，不會沿用 A；取不到 B 時開 picker。
- 目前測試：`DestinationResolverTests` 的 `ActivationClear_AfterCaptureA_WithoutCurrentExplorer_UsesPicker` 與 `CaptureA_ThenForegroundB_ResolvesToB` 通過；但**沒有 ShelfWindow / WPF 層級的 pointer-down-before-activation 測試**。這是下面 m1 finding。
- 沒有恢復背景 selection polling；`FeatureARegressionTests` 與 assembly 檢查確認 `TriggerService`／`ExplorerPeekDecisionEngine`／`AutoShow` 不存在。

### m2：列舉失敗保留 journal

- `TransferRecoveryCandidate.EnumerationComplete` 已加入（`Models/TransferJournal.cs:37-45`）。
- `DiscoverCandidate()` 的 directory enumeration 失敗時設定 `enumerationComplete=false`（`Services/TransferRecoveryService.cs:200-249`）。
- `Scan()` 遇到 `!discovery.EnumerationComplete` 時只 `retained++`，不呼叫 `CanSafelyDiscardStaleJournal()`（`TransferRecoveryService.cs:30-58`）。
- `EnumerationFailure_RetainsTerminalJournal` 以注入的 `IOException` 模擬列舉失敗，確認 journal 保留（`tests/FileBox.Tests/TransferRecoveryTests.cs:202-228`）。
- **通過。**

### m3：orphan backup restore

- `TransferRecoveryCandidate.CanRestore` 改由 `BackupArtifacts.Count > 0` 決定（`Models/TransferJournal.cs:44-46`）。
- `Restore()` 透過 `FindRestorableBackup()` 優先使用 journal BackupPath；若無效／不存在，改用 candidate 掃描到的 backup artifact，選最新可用的檔案（`TransferRecoveryService.cs:96-108`、`:261-281`）。
- `OrphanBackup_IsRestorableFromScannedArtifacts` 建立 `BackupPath=null`、目錄有 `.filebox-backup-*` 的 journal，確認可還原且 journal 清除（`TransferRecoveryTests.cs:230-263`）。
- **通過。**

### m4：未知 `--` token

- `CommandLineParser.Parse()` 增加可注入 `pathExists`（`Services/CommandLineParser.cs:8-23`）。
- `--add` 後以 `--` 開頭的 token：若 `pathExists` 為 true 則當路徑；不存在則回傳「未知參數或無效路徑」（`CommandLineParser.cs:49-59`）。
- `--` 終止符後全部視為 path（`CommandLineParser.cs:36-47`）。
- 測試覆蓋：
  - 存在 `--weird.txt`／`--another-folder`（`CommandLineParserTests.cs:36-47`）。
  - 不存在 `--unknown` 失敗（`:49-58`）。
  - `--` 終止符（`:60-71`）。
- **通過。**

### m5：production 驗證

- `ProductionExecutable_KeepsExpandedAndCollapsedWindowInsideWorkArea` 以真正 `FileBox.exe --add`、PMv2 量測 expanded／collapsed；通過（`tests/FileBox.Tests/ProductionDpiPlacementTests.cs:20-138`）。
- `ProductionExecutable_LoadsManifestAndShowsItems` 以真正 `FileBox.exe --manifest` 啟動，UIA 讀到 `DESIGN.md`、`README.md`、`2 個項目`、`已加入 2 個項目`；通過（`:140-216`）。
- 100%／150%／多螢幕仍只有 `ShelfPlacementCalculatorTests` 與 near-production placement 測試，沒有變更系統縮放／monitor 的 production 實測。
- 真實 Explorer「右鍵 → 傳送到 → FileBox」GUI 仍未執行；只有 WScript／temp SendTo／pipe 分層測試。
- 這是**驗證缺口**，不是由此推導出的 code defect。

### n1：定位 log

- `GetPlacement()` 現在使用 `monitorWorkArea ?? fallbackWorkArea` 作為 log 的工作區（`Views/ShelfWindow.xaml.cs:264-272`）。
- monitor 成功時 `source=monitor`；fallback 時 `source=physical-fallback(monitor-info-unavailable)`。
- **通過。**

### n2：視窗辨識

- `ShelfWindow.xaml` 設定 `AutomationProperties.AutomationId="FileBoxShelfWindow"`（`Views/ShelfWindow.xaml:29`）。
- production test 先以 process + AutomationId 尋找，再以標題 fallback；失敗時列出 visible window 的 class／automationId／title（`ProductionDpiPlacementTests.cs:228-293`）。
- **通過。**

## 發現

### [Minor] m1：activation capture 已有程式碼，但缺少真正重現「pointer 不動、foreground 變 B」的 UI-level 測試

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:467-487`、`:807-831`、`src/FileBox/App.xaml.cs:216-221`。
- 重現：
  1. 在 A 開啟架子，`ShowShelf` capture A。
  2. 滑鼠停在架子上，不移動，使用鍵盤切到 Explorer B。
  3. 按架上「送出」。
- 預期：送到 B，或因取不到真正前景而開 picker，不得用 A。
- 實際（程式路徑）：`OnWindowPreviewMouseDown` 在 activation 前捕捉目前前景；`OnActivated` 只清除未對應本次 pointer sequence 的舊 capture；取不到前景時 `ResolveDestination` 開 picker。程式邏輯看起來符合要求。
- 但 `DestinationResolverTests` 只測試 resolver 層的 capture／foreground，沒有實測 WPF `PreviewMouseDown → Activated` 的事件順序；**沒有測試能防止這個 activation 邏輯回歸**。
- 影響：目前 code inspection 過關，但這正是第三輪 m1 的核心競態；若日後改動 activation 或 XAML 事件，可能再次沿用 A。
- 建議：增加一個以 `ShelfWindow` 或 production window 執行的 UI test：不移動 mouse、先 capture A、設定／切換 foreground B、觸發 pointer-down/activation，確認 `ResolveDestination` 得到 B 或 picker，而不是 A。

### [Minor] m5：100%／150%／多螢幕與真實 SendTo GUI 仍未驗證

- 檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs:20-216`、`ShelfPlacementCalculatorTests.cs`、`SendToShortcutServiceTests.cs`。
- 目前 production 實測只有目前 125% monitor；100%／150%／多螢幕只在 calculator 層。
- 真實 Explorer SendTo GUI 仍未執行；只有 WScript stale／repair、temp SendTo、pipe `add` 測試。
- 這不表示有 code defect；但 `CODEX_REPORT.md` 已如實標示未驗證。若聲稱「全部 production 驗證」會超出證據。
- 建議：補 production 100%／150%／多螢幕，以及在可操作環境完成一次真實右鍵 SendTo。

### [Nit] n1：production DPI 測試仍保留中文標題 fallback

- 檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs:264-280`。
- n2 已改為優先 AutomationId，這是正確的；但找不到 AutomationId 時仍會用 `FileBox 暫存架` 字串，未來改文案時可能以 title 誤配或延後診斷。
- 目前有 diagnostic 列出 automationId／title，影響低；可考慮移除 title 匹配，只留 AutomationId + diagnostic。

## 已驗證通過的項目

- build：0 warnings、0 errors。
- test：107/107 pass。
- **m1**：activation／pointer capture 程式與 `DestinationResolver` 的 activation clear、capture A→foreground B 測試通過；無背景 polling；尚有 UI-level 測試缺口。
- **m2**：enumeration failure 的 `EnumerationComplete=false` 與 journal 保留測試通過。
- **m3**：orphan backup `BackupPath=null` 可由掃描 artifact 還原，測試通過。
- **m4**：存在的 `--weird.txt`、不存在的 `--unknown`、`--` 終止符三種測試通過。
- **m5**：production `--add`／`--manifest` 測試通過；100/150/multi／真實 SendTo 未驗證。
- **n1**：定位 log 使用實際 monitor work area，fallback 有來源標示。
- **n2**：production test 優先 AutomationId，失敗有 diagnostics。
- **功能 A**：
  - `--add` production test 通過。
  - `--manifest` production test 通過（UIA 2 items、status）。
  - Named Pipe single-instance add／activate 測試通過。
  - SendTo target／arguments／working directory、stale target 修復、remove 範圍、partial cleanup 測試通過。
  - `AutoShow`／`TriggerService` 移除、舊 JSON 忽略、無自動 peek 回歸測試通過。
- **回歸**：
  - 真實 `IFileOperation` 的 copy/move 檔案與 directory tree（含中文、空白、emoji）測試通過。
  - drag data 的 FileDrop／preferred effect、empty path rejection 測試通過。
  - copy/move、拖入、拖出、熱鍵、托盤、設定的 service／UI smoke 測試仍通過；完整 GUI 未重跑。

## 未驗證／無法驗證

- **m1 的真實 WPF activation 競態**：沒有 UI-level 測試；本輪以程式路徑與 service tests 驗證，沒有實際 mouse／keyboard 操作。
- **100%／150%／多螢幕 production HWND**：只有 125% production 與 calculator/near-production。
- **真實 Explorer 右鍵「傳送到 → FileBox」**：沒有可操作的 Explorer GUI 實測；只有 WScript／temp SendTo／pipe。
- **真實 `%APPDATA%\Microsoft\Windows\SendTo\FileBox.lnk` 安裝／移除**：未修改使用者實際 SendTo。
- **無自動 peek 的 production GUI 觀察**：由程式碼與 regression tests 確認沒有 TriggerService／AutoShow／背景 polling；沒有實際 Explorer 選取觀察。
- **拖入／拖出、熱鍵、托盤、設定的完整 GUI 回歸**：service／UI smoke 測試通過，未重跑完整 GUI。
- **CPU／記憶體／啟動時間 NFR、正常退出清理**：未以 production 儀器量測。

## 建議下一步

1. 補 m1 的 UI-level activation／pointer-fixed 測試，讓第三輪的核心競態有回歸保護。
2. 補 production 100%／150%／多螢幕與真實 Explorer SendTo；若環境不允許，維持 `CODEX_REPORT.md` 的「未驗證」標示。
3. 可移除 production test 的中文 title fallback，只留 AutomationId + diagnostics。
4. 目前沒有 Blocker／Major；完成上述驗證後可進入下一階段。
