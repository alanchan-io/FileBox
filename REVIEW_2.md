# FileBox 第二輪審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）
- 結論：**CHANGES REQUIRED**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- test：`dotnet test` 共 89 tests、89 passed、0 failed、0 skipped，與 `CODEX_REPORT.md` 一致。
- 測試確實有內容，不是全部 no-op：包含真實 `IFileOperation`、WPF 視窗、Named Pipe、journal、CommandLineToArgvW 與 WScript 捷徑測試。
- 但 B1 的 production 行為仍與測試結果不一致（見 B1）；部分新行為只有 service 層測試，沒有 production 程序或 Explorer GUI 證據。

## 發現

### [Blocker] B1：DPI 定位仍未修正；125% 縮放下展開只露出約 129 px，collapsed 完全在螢幕外

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:202-242`（`GetPlacement`），特別是 `:227-238` 的 fallback；`:106-193` 的 `SetExpanded`。
- 重現步驟：
  1. 以目前的 `FileBox.exe --add C:\Users\alanc\Desktop\FileBox\DESIGN.md C:\Users\alanc\Desktop\FileBox\README.md` 啟動。
  2. 桌面為 1536×960、DPI 120（125%）；以 Per-Monitor aware 方式讀取 production HWND。
  3. 分別量測展開與收合。
- 預期：展開與收合都完整落在目前監視器工作區。
- 實際：
  - 展開：實體矩形 `(1407,362)-(1910,837)`，寬 503；螢幕右緣只有 1536，**可見寬度只有 129 px**。
  - 收合：實體矩形 `(1855,535)-(1910,665)`，寬 55；**整個 collapsed shelf 完全在螢幕外**。
- 原因（程式碼證據）：`GetPlacement()` 的 fallback 把 `SystemParameters.WorkArea` 直接乘上 `fallbackScale`（`:232-238`）。在此環境 `SystemParameters.WorkArea` 是 1536×960 的像素工作區，乘 1.25 變成 1920×1200；算出 `1855` 的收合位置與 `1407` 的展開位置，正好等於實測值。這表示 production 路徑進入了 fallback，新的 monitor/DPI 路徑沒有保護到實際啟動情境。
- 影響：第二輪 B1 仍使核心 UI 在常見 125% 縮放不可用；使用者看不到 collapsed peek，也無法點到大部分展開控制項。這不是可接受的「P1 DPI 小問題」。
- 建議修法：不要用已 scaled 的 `SystemParameters.WorkArea` 再乘 DPI；fallback 應直接使用 DIP 工作區或 `MonitorFromPoint`／`GetMonitorInfo`。另外 `Show()` 前先確保 HWND 存在，或先以有效座標建立視窗再取得 monitor，避免 `-10000` 初始位置讓 monitor 查詢失敗。請用 **production `FileBox.exe` 在 125%** 的實際 HWND 回歸測試，而不是只測 calculator。
- 註：`ShelfPlacementCalculator` 與 `UiSmokeTests` 都通過，但 `UiSmokeTests` 的 process/DPI 情境沒有重現 production app 的 fallback；因此現有 89 tests 沒有抓到這個 Blocker。

### [Major] M1：目的地只在架子開啟時 capture 一次；使用者在架子保持展開時導航到別的資料夾，送出仍會送到舊資料夾

- 檔案：`src/FileBox/App.xaml.cs:250-266`（`ShowShelf` 只在 `!IsVisible || !IsExpanded` 時呼叫 `CaptureForegroundBeforeShelf`）、`src/FileBox/Services/DestinationResolver.cs:18-57`（capture 後 `_activationCaptureComplete=true`，`ResolveDestination` 優先使用 `_capturedForegroundFolder`）、`src/FileBox/Services/DestinationResolver.cs:37-41`（`ClearActivationCapture`）。
- 重現步驟：
  1. 在 Explorer 的資料夾 A 按熱鍵／托盤開啟架子（capture A）。
  2. 不收起架子，切到 Explorer 的資料夾 B。
  3. 在架子上按「送出」，沒有手動選目的地。
- 預期：送到 B，或因為架子取走前景而開資料夾選擇器。
- 實際：`CaptureForegroundBeforeShelf` 只在第一次展開時呼叫；之後架子一直展開，`ShowShelf` 的條件不成立；`ClearActivationCapture()` **在整個程式碼中沒有任何呼叫端**（grep 確認）。`ResolveDestination` 因此一直用 A。
- 影響：核心工作流「先把檔案放架子，再自由去找目的地」被破壞；檔案可能被複製／移動到錯誤資料夾。UI 雖然顯示 `送到：A`，但使用者預期「目前資料夾」。
- 建議修法：在 Send 前按需取得真正目前 Explorer（或明確要求資料夾選擇器）；每次 `ShowShelf`（包括已展開時的 SendTo/`--add`）重新 capture；把 `ClearActivationCapture` 接到 hide／send 後，或移除這個死 API。新增「capture A → foreground 變 B → Resolve 仍用 B」的回歸測試。
- 與第一輪 M1 的差別：程式已不再用 `Shell.Windows()` 第一個視窗，但改成 **capture 凍結**；錯誤類型改變，功能仍未正確。

### [Major] M2：SendTo 只檢查 `FileBox.lnk` 是否存在，不檢查 target／arguments；舊捷徑會讓「傳送到 FileBox」啟動舊 exe

- 檔案：`src/FileBox/Services/SendToShortcutService.cs:29-32`（`IsInstalled()` 只回傳 `File.Exists(ShortcutPath)`）、`src/FileBox/App.xaml.cs:514-518`（prompt 依 `IsInstalled` 跳過）、`src/FileBox/Services/TrayService.cs:127-137`（install menu 依 installed 停用）。
- 重現步驟：
  1. 在 `%APPDATA%\Microsoft\Windows\SendTo\FileBox.lnk` 放一個 target 指向舊版 `FileBox.exe` 的捷徑。
  2. 啟動目前版本 FileBox。
  3. 觀察托盤「安裝右鍵選單」是否可用，並從 Explorer 使用「傳送到 → FileBox」。
- 預期：偵測 target 不是目前 `Environment.ProcessPath`，允許修復／重裝，並在目前版本開啟。
- 實際：`IsInstalled()` 只看到檔案存在，回傳 true；install menu 被停用、首次 prompt 被跳過；Explorer 的 SendTo 會啟動舊 exe。
- 影響：功能 A 的核心入口可能執行舊版本；使用者無法從 UI 直接修復，除非先手動移除捷徑。
- 建議修法：`IsInstalled()` 用 WScript.Shell 讀回 TargetPath／Arguments，和目前 exe／`--add` 比對；不一致時視為需要修復並允許 Install 覆寫。新增 stale shortcut 測試。

### [Major] M3：復原提示按視窗 X 會刪除 journal，之後不再提示，備份仍藏在 `.filebox-backup-*`

- 檔案：`src/FileBox/App.xaml.cs:359-375`（`window.ShowDialog() != true` 就 `AcknowledgeKeep(candidates)`）、`src/FileBox/Views/RecoveryWindow.xaml.cs`（沒有 `Closing` 保護）、`src/FileBox/Views/RecoveryWindow.xaml`（只有按鈕，沒有關閉處理）。
- 重現步驟：
  1. 製造一個 pending journal，且目的地舊檔已移到 `.filebox-backup-*`。
  2. 啟動 FileBox，出現「FileBox 復原提示」。
  3. 直接按視窗右上角 X 關閉，而不是按「保留目前狀態」。
- 預期：X 應保留 journal，下一次啟動仍可選擇還原。
- 實際：`ShowDialog()` 回傳 null，`!= true` 成立，呼叫 `AcknowledgeKeep(candidates)` 刪除 journal；備份仍留在隱藏路徑，但程式不會再提示。
- 影響：使用者在最需要復原時按常見的 X，會失去復原入口；不是刪除備份本身，但 recovery state 被丟棄。
- 建議修法：只有按下「保留目前狀態」才 `AcknowledgeKeep`；X 或 Esc 應保留 journal，或顯示確認。新增 RecoveryWindow close 測試。

### [Minor] m1：B1 沒有 production-level 測試；目前測試在另一個 DPI 情境通過

- 檔案：`tests/FileBox.Tests/ShelfPlacementCalculatorTests.cs:15-53`、`tests/FileBox.Tests/UiSmokeTests.cs:73-104`。
- 重現：test suite 89 全綠，但實際 `FileBox.exe` 在 125% 的 HWND 是 off-screen（B1）。
- 預期：實際 production 啟動（或至少使用 production DPI awareness）量測展開／收合。
- 實際：calculator 測試只注入數字；`UiSmokeTests` 的 testhost 情境沒有重現 app 的 fallback。
- 影響：B1 可以在 89 tests 全綠下再次出貨。
- 建議：增加一個以實際 `ShelfWindow` 啟動、使用目前 monitor／DPI 的 HWND 測試；不要只測 `ShelfPlacementCalculator`。

### [Minor] m2：M1 沒有「capture A 後前景變 B」的回歸測試

- 檔案：`tests/FileBox.Tests/DestinationResolverTests.cs:9-67`。
- 重現：現有測試只在 `CaptureForegroundBeforeShelf` 後立即 `ResolveDestination`；沒有先改前景 context。
- 預期：驗證架子保持展開、使用者導航到 B 後，Resolve 仍取 B 或開 picker。
- 實際：測試會通過 A，因為 resolver 直接使用第一次 capture；這正是 M1 的錯誤。
- 影響：M1 不會被現有 tests 抓到。
- 建議：在 `CaptureForegroundBeforeShelf()` 後修改 fake 的 `ForegroundContext`／fresh context，再 `ResolveDestination()`，期望 B 或 picker。

### [Minor] m3：SendTo 沒有 stale shortcut target 的測試

- 檔案：`tests/FileBox.Tests/SendToShortcutServiceTests.cs:9-92`。
- 重現：建立一個 target 指向舊 exe 的 `FileBox.lnk`，再啟動目前版本。
- 預期：`IsInstalled()` 回 false 或 `Install()` 可修復；install menu 可用。
- 實際：目前測試只驗證「剛 Install 後 IsInstalled 為 true」，沒有驗證舊 target。
- 影響：M2 不會被測試抓到，使用者的 SendTo 可能一直啟動舊版。
- 建議：用 WScript 建立舊 target，再讀回 target／arguments 驗證 stale 判斷。

### [Minor] m4：`--add` 會把任何以 `--` 開頭的相對路徑當成選項

- 檔案：`src/FileBox/Services/CommandLineParser.cs:95-100`。
- 重現：`FileBox.exe --add --weird.txt`（目前目錄下有合法檔名 `--weird.txt`）。
- 預期：`--weird.txt` 是路徑。
- 實際：`IsOption()` 把它當成下一個選項，`--add` 少於一個路徑而失敗。
- 影響：SendTo 傳的是絕對路徑，通常不受影響；但命令列 API 不完整。
- 建議：只把精確的已知選項當 option；或支援 `--` 分隔符。

### [Minor] m5：WScript 建立捷徑失敗時可能留下半成品 `.lnk`，`IsInstalled` 會誤判已安裝

- 檔案：`src/FileBox/Services/WScriptShortcutWriter.cs:33-43`、`src/FileBox/Services/SendToShortcutService.cs:29-32`。
- 重現：`shortcutDispatch.Save()` 因磁碟／權限失敗，但先前已建立檔案。
- 預期：失敗時刪除部分 `.lnk`，或 Install 回報失敗且 IsInstalled false。
- 實際：沒有 cleanup；下一次 `IsInstalled()` 可能看到檔案而停用安裝。
- 影響：與 M2 類似的卡死狀態。
- 建議：在 Write catch 刪除 target／temp，或 IsInstalled 驗證內容。

### [Minor] m6：recovery journal 只會清理 `Prepared` stale journal；Completed／Failed 且無 artifact 的 journal 會累積

- 檔案：`src/FileBox/Services/TransferRecoveryService.cs:14-34`、`:36-52`。
- 重現：journal 為 `Completed`／`Failed`，artifact 已被手動清除，journal 仍在 `%LOCALAPPDATA%\FileBox\transfers`。
- 預期：無 artifact 且 phase 已結束的 journal 可安全刪除。
- 實際：`CanSafelyDiscardStaleJournal` 只處理 `Prepared`；其他 phase 若無 artifact 不會加入 candidates，也不會刪除。
- 影響：journal 目錄長期累積；不會立即損害資料。
- 建議：對 Completed／Failed／Canceled 且無 artifact 的 journal 做安全清理，並回報清理結果。

### [Nit] n1：`RecoveryWindow.RestoreRequested` 沒有被使用

- 檔案：`src/FileBox/Views/RecoveryWindow.xaml.cs:18-30`。
- `RestoreRequested` 只寫不讀；App 只用 `ShowDialog()==true`。可移除或改由 App 使用，避免兩套狀態。

### [Nit] n2：`TransferService` 失敗訊息可能重複列出同一個 failedOutputPath

- 檔案：`src/FileBox/Services/TransferService.cs:344-415`。
- `rollbackMessage` 可能已包含「另存於 ...」，之後 `failedOutputPath` 又 append 一次；`Distinct` 對不同字串無效。
- 建議：統一由 `errorParts` 組一次路徑，或只在 `rollbackMessage` 不含時加入。

## 已修正／已驗證的項目

- **M2 正常覆寫流程**：journal 在目的地變更前建立；成功／失敗／取消的 journal 清理與 backup／failed／partial 隔離有測試；`TransferRecoveryTests` 覆蓋中斷後還原。
- **M3 取消 restore 失敗**：`CanceledOverwrite_RestoreFailureReportsBackupPath` 通過；錯誤含備份路徑，journal 保留。`RestoreBackupAsync` 已改成同步 helper。
- **M4 模式快照**：`ShelfViewModelModeSnapshotTests` 覆蓋傳送中把 Copy 改 Move 與關閉 `KeepAfterCopy`；結果仍依開始傳送時的 Copy + Keep 處理。
- **m1**：`TriggerService`／`ExplorerPeekDecisionEngine` 已移除，`AppSettings.AutoShow` 與 Settings UI 的自動顯示已移除；舊 `autoShow` JSON 由 serializer 忽略，且測試覆蓋。沒有背景 Explorer 選取 polling。
- **m2**：`DragLeave` 依 pointer 位置與空架子策略收合；`ShelfInteractionPolicyTests` 覆蓋。
- **m3**：托盤左鍵走獨立的 `ToggleShelfRequested`，App `ToggleShelf` 使用 `ShouldHideOnToggle`；右鍵「顯示暫存架」仍固定顯示。
- **m4**：`IsBusy` 結束且滑鼠在窗外時會排程收合；policy 有測試。
- **m5**：`DoDragDrop` 回傳 `None` 時顯示「已取消拖出」；policy 有測試。
- **m6**：`ShowExpanded` 會呼叫 `RefreshMissingStatesAsync`；`StagingStore.UpdateMissingStatesAsync` 在背景執行。
- **m7**：`StagingStore.AddPathsAsync`、`UpdateMissingStatesAsync`、`TransferService` path evaluation／backup／restore 使用 `Task.Run`，沒有在 UI thread 同步檢查大量 UNC 路徑。
- **m8**：`StartupService.IsEnabled()` 比對目前 `Environment.ProcessPath`；`HasRegistration()` 清除舊值；測試覆蓋 96/125/150 計算與 startup path。
- **m10**：`AsyncRelayCommand` 會本地 catch 並回報 operation 名稱。
- **m11**：`AppDomain.UnhandledException` 會嘗試在 Dispatcher 顯示最小致命提示。
- **m12**：`FileLogService` 只組合 method names，不寫 PDB 路徑或 `Exception.Message`。
- **m13**：`ShelfEdge`／`ShelfTop` 欄位已移除，舊 JSON 由 serializer 忽略。
- **n1**：`TransferResult.WasCanceled` 已加入，不再比對中文錯誤字串。
- **n2**：restore 流程已改同步 helper；不再有 `async` 空方法。
- **n3**：`ShelfItem.WithMissing` 已移除。

## 功能 A／命令列／SendTo 驗證

### 已通過

- `--add` 實際啟動兩個檔案：架子展開、清單為 2 項（以視窗高度 380 DIP 核對）。
- 第一個實例已在執行時，第二個 `--add` 程序退出，程序總數維持 1；架子清單增加；前景沒有被搶走。
- 使用 `ProcessStartInfo.Arguments` 傳入含空格的 `"C:\Program Files\nodejs\node.exe"`，實際成功加入（清單 4 項）。這驗證了 Windows quoting 與應用程式參數解析的實際路徑。
- `--manifest`、引號、中文、emoji 的 parser 規則有 `CommandLineParserTests`，包含 `CommandLineToArgvW`；manifest 格式錯誤、空陣列、非字串項目有測試。
- Named Pipe `show` 與 `add` 有 `SingleInstanceServiceTests`；`add` 使用 JSON，舊 `show` 保持相容。
- `SendToShortcutServiceTests` 驗證 Install 的 target／arguments／working directory，以及 Remove 只刪 `FileBox.lnk`；`WScriptShortcutWriter` 有真實 WScript 建立與讀回測試。
- `FeatureARegressionTests` 驗證 `AutoShow`／`TriggerService` 已移除、舊 JSON 忽略、外部 Add 與 drop 共用去重／上限。
- 靜態檢查：沒有網路、遙測、全域 hook；manifest 仍是 `asInvoker`、PerMonitorV2、longPathAware。

### 未驗證／無法驗證

- **Explorer 右鍵「傳送到 → FileBox」實際點擊**：GUI automation 在此環境不可用；只有 shortcut 內容、pipe 加入與 parser 分層測試。
- **真實 `%APPDATA%\SendTo` 安裝**：依任務限制未修改使用者環境；只在 temp SendTo／測試目錄與 WScript 讀回驗證。
- **`--manifest` 實際 app 啟動**：只有 parser 測試，沒有以 production exe 執行 manifest。
- **Emoji／引號檔案路徑的實際 app 啟動**：引號＋空格已實測；emoji 只測 parser，沒有 production 加入。
- **沒有選取右鍵時不自動彈出**：程式碼與 regression test 顯示沒有 TriggerService／背景 polling；沒有 production Explorer GUI 實測。
- **托盤圖示視覺、托盤選單安裝／移除按鈕實際點擊**：未驗證。
- **B1 100%／150% 與多螢幕**：只實測 125% production HWND；100/150 只有 calculator 測試。
- **M1 實際導航後送出**：由程式路徑證實 stale capture；沒有 GUI 操作實測。
- **M3 復原視窗實際 X 關閉**：由程式碼路徑證實；沒有 GUI 實測。
- **熱鍵、拖入／拖出、複製／移動 UI 回歸**：本輪沒有以 GUI 全流程重測；相關 service／UI smoke 測試仍在。

## 建議下一步

1. 修正 B1 的 production fallback：不要在 125% 把 `SystemParameters.WorkArea` 再乘 DPI；用目前 monitor 的 physical work area + DIP，並以 production HWND 在 125% 驗證展開與收合。這是目前唯一 Blocker。
2. 修正 M1：架子保持展開時，目的地不能凍結在第一次 capture；送出前要取得真正目前 Explorer，或開資料夾選擇器。補 capture A → foreground B 的測試。
3. 修正 M2：SendTo 的 `IsInstalled` 要讀回 target／arguments；舊 target 要可修復，不能只因 `.lnk` 存在就停用安裝。
4. 修正 M3：RecoveryWindow 的 X 不應刪除 journal；只有明確「保留目前狀態」才 AcknowledgeKeep。
5. 補 production-level 測試：actual `FileBox.exe` DPI、actual SendTo shortcut target staleness、RecoveryWindow close；再回頭驗證 B1／M1／M2／M3。
6. 在可用的 GUI 環境補 Explorer 右鍵 SendTo、無自動 peek、熱鍵／托盤／拖放回歸。
