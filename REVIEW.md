# FileBox 審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）
- 結論：**CHANGES REQUIRED**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- test：`dotnet test` 共 32 tests、32 passed、0 failed、0 skipped。
- `CODEX_REPORT.md` 的 32 tests 與 0 warnings／0 errors 與實際一致。
- 測試不是全部 no-op：`TransferServiceTests` 使用 fake operation 驗證核心邏輯，`ShellFileTransferIntegrationTests` 使用真實 `ShellFileTransferOperation` 對 Unicode／空白／emoji 檔案與資料夾樹做 copy/move；`UiSmokeTests` 實際建立 WPF 視窗；`SingleInstanceServiceTests` 使用真實 Named Pipe。
- 仍有多個 P0／P1 行為沒有測試覆蓋，見下方 findings 與「未驗證」。

## 發現

### [Blocker] B1：125% DPI 下浮動架幾近完全出界，展開控制項無法操作

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:215-224`（`CalculateWindowPosition`），以及 `:143-147`、`:157-166` 套用 `Left`／`Top`。
- 重現步驟：
  1. 在 125% 縮放（DPI 120）的 1536×960 桌面啟動 FileBox。
  2. 按 `Ctrl+Alt+Space` 顯示浮動架。
  3. 以 Per-Monitor aware 方式讀取視窗實際矩形。
- 預期：展開視窗完整落在工作區右緣；收合 peek 也可見。
- 實際：展開視窗的實體矩形是 `(1408,394)-(1911,807)`，螢幕右緣是 1536；只有 128 px 可見，寬度 503 px 的視窗大部分在螢幕外。依程式公式，收合時 `Left = 1536 - 44 - 8 = 1484` DIPs，換算實體約 1855，**整個 collapsed peek 完全在螢幕外**。
- 影響：FR-03／FR-04 的核心 UI 在常見的 125% 縮放下不可用；使用者看不到 peek，也無法點到多數展開控制項（包含送出、設定、收合）。
- 原因：`CalculateWindowPosition()` 用 `SystemParameters.WorkArea` 得到以實體像素計的工作區（此環境 Right=1536），再直接把結果當成 WPF 的 DIP `Left`／`Width` 使用；視窗在 DPI 120 下被再放大 1.25 倍。
- 建議修法：把工作區轉成目前視窗的 DIP，例如用 `PresentationSource.FromVisual(this)?.CompositionTarget.TransformFromDevice`、或 `Screen.FromHandle(hwnd).WorkingArea` 配合 `GetDpiForWindow`；同時處理 `DpiChanged`／監視器切換，並在 100%、125%、150%、多螢幕上做測試。這個問題應優先於其他 UI 修正。

### [Major] M1：「送到目前資料夾」在部分情境會送到錯誤的 Explorer 資料夾

- 檔案：`src/FileBox/Services/DestinationResolver.cs:21-32`、`src/FileBox/Services/ExplorerSelectionService.cs:45-76`、`src/FileBox/Interop/ShellApplication.cs:57-73`。
- 重現步驟：
  1. 在設定關閉「自動顯示」；開啟兩個 Explorer 視窗 A、B，分別在不同資料夾。
  2. 讓 B 是最近使用中的視窗，然後用熱鍵／托盤開啟 FileBox 架子。
  3. 放入項目，不手動選目的地，按「送出」。
- 預期：送到 B（目前資料夾）或開啟資料夾選擇器。
- 實際：架子成為前景後，`ReadForegroundSelection()` 回傳 null；`ReadFreshLastExplorerContext()` 在沒有 cache 時呼叫 `_shell.GetExplorerContext(nint.Zero, false)`，`ShellApplication.ReadContext()` 會回傳 `Shell.Windows()` 中**第一個** Explorer 視窗，不一定是 B，也不是前景視窗。
- 影響：複製／移動可能落到錯誤資料夾；移動模式下使用者會以為檔案去了 B，實際在 A。
- 建議修法：在開啟架子前（Explorer 仍在前景時）捕捉前景 Explorer context；或要求 `GetForegroundWindow` 是 `CabinetWClass`／`ExploreWClass` 才使用，否則開資料夾選擇器。不要用 `windowHandle == 0` 的第一個視窗當「目前資料夾」。

### [Major] M2：覆寫備份沒有啟動復原機制，程序中斷會讓原目的地消失於隱藏備份

- 檔案：`src/FileBox/Services/TransferService.cs:167-171`（先把 destination `MovePath` 成 backup），`src/FileBox/Services/TransferService.cs:347-363`（備份命名）。
- 重現步驟：
  1. 目的地已有同名檔案；選擇「覆寫」。
  2. 在 `MovePath(destinationPath, backupPath)` 後、Shell 操作完成前終止 FileBox（工作管理員、斷電、當機）。
  3. 重新啟動 FileBox。
- 預期：舊目的地仍可在原位置，或啟動時偵測 orphan backup 並提示／還原。
- 實際：舊檔被移到 `.name.filebox-backup-<guid>`；程式沒有任何啟動掃描或 journal；重啟後原位置是空的，使用者只會看到目的地「不見了」。
- 影響：資料可用性風險；雖然資料仍在隱藏備份，但一般使用者不會知道去哪裡找。與「安全第一、不得靜默覆寫」的設計目標不符。
- 建議修法：在移動備份前先寫入可辨識的 transfer journal；啟動時掃描 orphan `.filebox-backup-*`／`.filebox-failed-*`／`.filebox-partial-*`，提供還原／保留提示；或使用有交易語意的替換流程。

### [Major] M3：取消失敗時沒有回報「原目的地未還原」

- 檔案：`src/FileBox/Services/TransferService.cs:181-207`。
- 重現步驟：
  1. 目的地已有同名檔案，選擇覆寫並開始傳送。
  2. 讓 Shell 操作丟出 `OperationCanceledException`，且讓 `RestoreBackupAsync` 因目的地仍被占用／部分輸出無法搬移而失敗。
  3. 觀察回傳結果。
- 預期：結果應顯示「原目的地未還原」與備份位置。
- 實際：取消分支呼叫 `RestoreBackupAsync` 但**丟棄回傳值**，只回傳 `"操作已取消。"`；若還原失敗，原目的地仍在隱藏備份，使用者完全不知道。
- 影響：使用者會誤以為取消沒有改變目的地，實際上原檔不在原位。
- 建議修法：`var rollbackError = await RestoreBackupAsync(...)`，把非 null 訊息附加到 `TransferResult.Error`；partial output 的路徑也要回報。

### [Major] M4：傳送期間使用者在設定改模式，結果會用新模式的語意處理

- 檔案：`src/FileBox/ViewModels/ShelfViewModel.cs:442-450`（傳送開始時傳入 `Mode`）、`:477-533`（結果卻使用目前的 `Mode` 計算顯示與是否移除）、`:598-611`（`OnSettingsChanged` 會更新 `_mode`）；`src/FileBox/ViewModels/ShelfViewModel.cs:63-64`（SettingsCommand 無 CanExecute 限制）。
- 重現步驟：
  1. 選擇多個項目，使用 Copy 模式開始一個大檔／慢速傳送。
  2. 傳送期間從托盤開啟設定，把預設模式改成 Move。
  3. 等傳送完成。
- 預期：結果依開始傳送時的 Copy 模式處理，成功的複製項目依 `KeepAfterCopy` 保留。
- 實際：`ApplyTransferResults()` 使用目前的 `Mode`（已變成 Move），所以成功的複製項目會被當成移動成功而從架子移除，`TransferResultViewModel` 也會顯示「移動成功」。
- 影響：架子清單被錯誤移除或保留，狀態文字與實際操作不符；不會直接刪除來源，但會造成使用者誤判。
- 建議修法：`SendAsync()` 開始時 capture `var transferMode = Mode; var keepAfterCopy = _settings.Current.KeepAfterCopy;`，整個流程與結果都用快照；或傳送期間禁止開啟設定。

### [Minor] m1：全屏抑制會把選取簽章鎖住，退出全屏後不會重新顯示

- 檔案：`src/FileBox/Services/TriggerService.cs:145-177`。
- 重現：在 Explorer 有選取時進入全屏程式；`EvaluateSelection()` 先更新 `_lastSignature`，再因 `IsFullScreenOrQuiet()` 返回。退出全屏後選取沒變，下一次評估因 signature 相同而直接 return。
- 預期：全屏結束後恢復 peek。
- 實際：要等選取改變或重設簽章才會再顯示。
- 影響：FR-12（P1）功能不完整；不影響 P0 基本操作。
- 建議：全屏狀態改變時重設 `_lastSignature`，或不要在 full-screen 時更新 signature。

### [Minor] m2：DragLeave 沒有收合架子，只關閉高亮

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:364-369`。
- 重現：把檔案拖到架子上方，但不放開就離開架子。
- 預期：依 DESIGN 8.3「DragLeave：取消高亮；若架子為空則收合」。
- 實際：只設 `IsDropHighlighted=false` 與隱藏 overlay；沒有啟動 collapse timer／`SetExpanded(false)`，架子可能維持展開。
- 影響：拖曳取消後 UI 可能停在錯誤狀態。
- 建議：在 `OnDragLeave` 依 `_viewModel.HasItems`／`_peekActive` 呼叫 `SetExpanded(false)` 或啟動 collapse timer。

### [Minor] m3：托盤左鍵只顯示，不會切換顯示／隱藏

- 檔案：`src/FileBox/App.xaml.cs:170`（`ShowShelfRequested` 一律呼叫 `ShowShelf`）、`src/FileBox/Services/TrayService.cs:75-76`。
- 重現：架子已顯示時按托盤圖示左鍵。
- 預期：DESIGN 8.7「左鍵點擊切換架子」。
- 實際：只是再次 `ShowExpanded()`，不會隱藏。
- 影響：次要 UX 不一致；托盤仍可用。
- 建議：Tray 左鍵改呼叫 `ToggleFromHotkey()` 或等價 toggle。

### [Minor] m4：忙碌中滑鼠離開不會啟動收合計時器，忙碌結束後可能一直展開

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:295-304`。
- 重現：傳送中把滑鼠移出架子；傳送完成後不再移入／移出。
- 預期：忙碌結束後依一般規則收合。
- 實際：`OnWindowMouseLeave` 因 `IsBusy` 直接 return，沒有在 `IsBusy=false` 時補啟動 timer。
- 影響：架子可能停在展開狀態；次要 UX。
- 建議：在 `IsBusy` 變成 false 時，若滑鼠不在視窗內就啟動 collapse timer。

### [Minor] m5：取消拖出仍會顯示「已拖出」

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:454-460`。
- 重現：開始拖出後按 Esc／拖到無效位置取消。
- 預期：顯示取消或保持原狀態。
- 實際：`DragDrop.DoDragDrop` 的回傳值被忽略，仍顯示「已拖出；若已在檔案總管移動，可手動清除清單。」
- 影響：誤導使用者以為檔案已被目標接受。
- 建議：依 `DoDragDrop` 回傳的 effects 判斷，只有非 None 時顯示成功提示。

### [Minor] m6：來源失效只會在拖入／送出後重新整理

- 檔案：`src/FileBox/Views/ShelfWindow.xaml.cs:382-387`（Drop 後 `RefreshMissingStates()`）；`src/FileBox/ViewModels/ShelfViewModel.cs:457-464`（傳送 finally 才 `UpdateMissingStates()`）。
- 重現：架子已有檔案，從外部刪除後只顯示架子，不操作。
- 預期：FR-06「來源被刪除後標記失效」。
- 實際：沒有定時或在顯示時刷新，仍顯示一般圖示與大小；失效圖示要等下一次操作。
- 影響：清單狀態可能過期；不崩潰。
- 建議：在 `ShowExpanded`／`ShowPeek` 或低頻 timer 呼叫 `UpdateMissingStates()`，或監看 FileSystemWatcher。

### [Minor] m7：大量／網路路徑的同步存在檢查在 UI thread

- 檔案：`src/FileBox/Services/TransferService.cs:31-47`；`src/FileBox/Services/TransferPathRules.cs:39-72`；`src/FileBox/Services/StagingStore.cs:69-77`。
- 重現：將 50 個位於慢速網路磁碟的路徑拖入，或開始送出。
- 預期：UI 操作不凍結。
- 實際：`TransferPathRules.Evaluate()` 的 `Directory.Exists()`／`File.Exists()`、`StagingStore.AddPaths()` 的檢查都在 UI thread 同步執行；慢速網路可能造成可見凍結。
- 影響：符合「大量檔案／網路逾時」的風險；未實測慢速網路。
- 建議：把 path validation 與 `UpdateMissingStates` 移到背景工作，或限制同步檢查數量；測試慢速 UNC path。

### [Minor] m8：開機啟動只檢查值非空，沒有確認執行檔路徑

- 檔案：`src/FileBox/Services/StartupService.cs:10-15`；`src/FileBox/App.xaml.cs:378-385`。
- 重現：HKCU Run 已有舊的 FileBox 路徑值；目前 exe 已移到新位置。
- 預期：重新同步成目前 `Environment.ProcessPath`。
- 實際：`IsEnabled()` 只檢查 value 非空，`SynchronizeStartupRegistration()` 因此認為已啟用，不更新路徑；開機啟動可能指向舊 exe。
- 影響：P1 開機啟動可能失效；不影響本次執行。
- 建議：比對 Registry 值與目前執行檔路徑，不一致時重寫。

### [Minor] m9：核心行為缺少回歸測試

- 檔案：`tests/FileBox.Tests/`。
- 缺少：
  - `ShelfWindow` 125%／150% DPI 位置（B1）。
  - `TriggerService` 前景判斷、500ms 延遲、全屏 latch（m1）。
  - `DestinationResolver` 多 Explorer 視窗／AutoShow off（M1）。
  - `ShelfViewModel` 傳送期間模式變更（M4）。
  - `TransferService` overwrite + cancel restore failure（M3）與 crash recovery（M2）。
  - `ShelfWindow` DragLeave、拖出取消、忙碌 mouseleave（m2／m4／m5）。
- 影響：本報告的 B1／M1／M2／M3／M4 都不會被現有 32 tests 抓到。
- 建議：優先補上述失敗測試，再重新驗證；不要只增加 happy path。

### [Minor] m10：AsyncRelayCommand 的 async void 沒有本地 catch

- 檔案：`src/FileBox/ViewModels/AsyncRelayCommand.cs:24-42`、`:68-86`。
- 重現：`ClearAsync`／`ShowLocationAsync` 若在例外路徑外拋出（例如 UI 互動失敗）。
- 預期：顯示與該操作相關的錯誤。
- 實際：例外交給全域 `DispatcherUnhandledException`，只顯示通用「FileBox 發生未預期錯誤」。
- 影響：診斷性較差；不會 silent exit。
- 建議：在 command 內 catch 並回報操作名稱，或讓 ViewModel 包裝。

### [Minor] m11：AppDomain 未處理例外只寫 log，沒有友善提示

- 檔案：`src/FileBox/App.xaml.cs:433-439`。
- 預期：DESIGN 8.10「顯示友善訊息」。
- 實際：`DispatcherUnhandledException` 有 MessageBox；`AppDomain.UnhandledException` 只 log，程序可能直接結束。
- 影響：背景執行緒致命錯誤時沒有使用者可見訊息。
- 建議：在可安全顯示 UI 時顯示最小提示；至少記錄並由服務層避免致命例外。

### [Minor] m12：日誌的 stack trace 可能包含建置路徑

- 檔案：`src/FileBox/Services/FileLogService.cs:27-38`。
- 預期：README 說記錄檔預設不寫入完整路徑。
- 實際：`exception.StackTrace` 在含 PDB 的 build 可能包含 `C:\...\FileBox\...` 的來源檔路徑；不是使用者檔案路徑，但仍是完整路徑。
- 影響：隱私／一致性小問題。
- 建議：只保留 stack method names，或明說來源路徑會出現。

### [Minor] m13：Settings 的 `ShelfEdge`／`ShelfTop` 沒有實際套用

- 檔案：`src/FileBox/Models/AppSettings.cs:13-15`、`src/FileBox/Services/SettingsService.cs:115-132`、`src/FileBox/Views/ShelfWindow.xaml.cs:215-224`。
- 預期：DESIGN 8.8 有這些欄位；P1 記憶位置。
- 實際：`CalculateWindowPosition()` 固定右緣中央，沒有讀 `ShelfEdge`／`ShelfTop`；設定中也沒有 UI。
- 影響：P1 功能未完成；非本次 P0。
- 建議：若下一階段保留這兩個欄位，請接到 `ShelfWindow` 並加測試；否則從 settings 移除以免誤導。

### [Nit] n1：以錯誤字串判斷取消

- 檔案：`src/FileBox/Services/TransferService.cs:131-135`。
- `if (result.Error == "操作已取消。")` 依賴中文文案；未來改文案就失去取消偵測。
- 建議：在 `TransferResult` 增加 `WasCanceled`／`WasSkipped` 或 enum。

### [Nit] n2：`RestoreBackupAsync` 宣告 async 但沒有 await

- 檔案：`src/FileBox/Services/TransferService.cs:294-316`。
- 沒有非同步工作，卻回傳 `Task`；容易誤導呼叫端。
- 建議：改成同步 `string? RestoreBackup(...)`，或真正使用非同步 I/O。

### [Nit] n3：`ShelfItem.WithMissing` 未被使用

- 檔案：`src/FileBox/Models/ShelfItem.cs:15-25`。
- 看起來是設計階段的 helper，實際沒有任何呼叫；可移除或使用。

## 已驗證通過的項目

- `dotnet build -c Debug`：成功，0 warnings、0 errors。
- `dotnet test`：32/32 通過；測試不是全部 no-op，包含真實 `IFileOperation`、WPF 視窗 smoke、Named Pipe、Settings、StagingStore、衝突與路徑規則。
- `FileBox.exe` 實際啟動後程序存活，沒有可見主視窗；Process 的 `MainWindowHandle` 為 0。
- 第二次啟動：第二個程序退出，第一個程序收到通知並建立「FileBox 暫存架」視窗；log 顯示 `NotifyPrimaryAsync` 成功。
- `Ctrl+Alt+Space` 在本機實際可切換架子顯示／隱藏；顯示後前景仍是原本的 Orca，未觀察到搶焦點。
- 浮動架實際 extended style：`WS_EX_TOOLWINDOW` 已設定、`WS_EX_APPWINDOW` 已清除；`Topmost=true`、`ShowInTaskbar=false`。
- `IFileOperation` 路徑：`TransferService` 建構時注入 `ShellFileTransferOperation`，真實整合測試覆蓋檔案／資料夾樹 copy/move，含中文、空白、emoji。
- 覆寫衝突在正常成功／失敗路徑：既有測試驗證「先備份、成功取代、失敗還原」；本報告 M2／M3 是 crash／restore-failure 的缺口，不是正常路徑。
- 拖出資料契約：`FileDrop` 與 4-byte `Preferred DropEffect` 的 Copy=1／Move=2 有測試。
- 無效路徑、重複路徑、50 項上限、來源失效、路徑子資料夾防護有測試。
- 設定預設值、損壞 JSON `.bad`、原子替換、Unicode／模式往返有測試。
- 靜態檢查：無網路／遙測程式碼、無全域滑鼠／鍵盤 hook；manifest 是 `asInvoker`、PerMonitorV2、longPathAware。
- 程式碼有服務／UI 分層；沒有 `.Result`／`.Wait()` 的 UI deadlock 寫法。

## 未驗證／無法驗證

- **Explorer 選取 peek 的實際計時與畫面**：Orca computer-use 在此環境回報 `accessibility_error`（PowerShell runtime 被執行原則阻擋），且無法把 Explorer 視窗穩定帶到前景；因此只用程式碼證據檢查 `TriggerService`／`ExplorerSelectionService`，沒有 GUI 實測。
- **從 Explorer／桌面實際拖入與拖出**：UI 自動化不可用；`ShelfDragDataFactory`、`StagingStore`、`TransferService` 有分層測試，但沒有端到端拖放。
- **托盤圖示的像素外觀與右鍵選單實際點擊**：程序有 `H.NotifyIcon` host window；沒有截圖或實際點擊驗證。
- **設定視窗與衝突視窗的實際互動**：只有 UI smoke（建立、排版、關閉）與 service 測試，沒有實際操作儲存／覆寫／取消。
- **全屏抑制與多螢幕**：P1；只做程式碼閱讀，沒有全屏程式實測；DPI 125% 已實測並發現 B1。
- **CPU／記憶體／啟動時間 NFR**：沒有儀器量測。
- **正常退出後的托盤／熱鍵／Named Pipe 清理**：本次以終止程序結束，沒有從托盤「退出」實測。
- **開機啟動 Registry 實際寫入**：只有 service 層與 UI 綁定，沒有重開機測試。
- **使用者實際將檔案移動／複製到網路磁碟或大量資料夾的 UI 凍結情況**：沒有慢速網路環境可測。

## 建議下一步

1. 先修 B1 的 DPI 定位；這是目前最直接讓核心 UI 不可用的問題。修完後在 100%／125%／150% 與多螢幕重新量測視窗矩形。
2. 修 M2／M3：為覆寫建立可復原 journal，啟動時掃描 orphan backup，且所有 restore 失敗都要回報路徑與原因；補 crash/cancel 測試。
3. 修 M1：DestinationResolver 必須以真正前景 Explorer 為準；沒有前景就開資料夾選擇器，不要用第一個 Shell window。
4. 修 M4：傳送開始時 capture 模式與 `KeepAfterCopy`，結果處理不可讀取會被設定的可變狀態；或禁止傳送期間開設定。
5. 補 m1–m9 的測試，特別是 TriggerService、DestinationResolver、DPI 位置、drag leave、拖出取消、忙碌 mouseleave、crash recovery。
6. 修正後再做一次獨立 review；GUI 拖放／peek／托盤仍需要在可自動化的桌面環境補實測。
