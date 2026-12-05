# FileBox 實作報告

- 日期：2026-12-05
- 狀態：v0.2.1 collapsed layout 修正完成；v0.2.0 S1＋S3、prompt blocker 與既有 P0 功能保持通過
- 平台：Windows 10/11 x64
- 目標框架：`net10.0-windows`
- 建置環境：.NET SDK 10.0.401

## 建置與測試

### 建置

```powershell
dotnet build -c Debug
```

結果：成功，0 warnings、0 errors。

### 測試

```powershell
dotnet test --filter "FullyQualifiedName!~ProductionDpiPlacementTests"
```

結果：140 tests、140 passed、0 failed、0 skipped。

完整 suite 共 142 tests；目前使用者執行中的 `FileBox-v0.2.0-win-x64.exe`（PID 11708）使兩個 production EXE tests 依設計停止。完整執行的結果為 140 passed、2 precondition failures，錯誤訊息明確列出 PID，沒有殺使用者 process。關閉既有 FileBox 後預期為 142/142 passed；本輪不代替使用者終止它。

v0.2.1 新增 2 個 test cases：

- 1 個 collapsed WPF layout 實尺寸／自然尺寸測試。
- 1 個 `FileBox-*` 重新命名 release process 偵測測試。

v0.2.0 的 19 個 test cases：

- 6 個 S1 目的地生命週期與無效路徑測試。
- 3 個 S3「開啟目的地」測試。
- 1 個 assembly／file metadata 版本測試。
- 4 個首次啟動 SendTo prompt／null-owner 測試。
- 3 個 service owner filtering／visible owner／production adapter overload 測試。
- 2 個 production-test existing-instance precondition 測試。

前一個 v0.1.0 第四輪修正已新增 14 個 cases（2 個真正 `ShelfWindow` activation tests、12 個 DPI／多螢幕 matrix cases），仍全部保留。

測試不是 no-op，包含：

- 真實 `IFileOperation` 檔案與資料夾樹 copy/move，路徑含中文、空白、emoji。
- WPF 視窗實際建立、量測、DPI 邊界檢查與 XAML／繫結 smoke test。
- 100%、125%、150%、200% DPI 與多螢幕／混合 DPI 的展開及收合幾何回歸。
- 真正 `ShelfWindow` 的 `PreviewMouseDown → Activated`、pointer capture 保留與 stale capture 清除。
- 真實 Named Pipe 第二實例通知。
- transfer journal 建檔順序、中斷後隔離還原、保留產物、成功與失敗清理。
- 取消覆寫且 restore 失敗時的回報。
- 傳送期間改模式／`KeepAfterCopy` 的快照語意。
- 無真正前景 Explorer 時不得採用其他 Shell window。
- 全屏 suppression 解除後可重新顯示、拖放結果與收合策略。
- 非同步命令 exception 本地攔截。
- 日誌不記錄來源檔或建置路徑。
- Windows `CommandLineToArgvW` 引號規則、`--add`、`--manifest`。
- Named Pipe `add` 轉發與舊 `show` 相容。
- SendTo 捷徑的 target／arguments／working directory／移除範圍。
- 自動 peek 與背景 Explorer polling 已移除的回歸檢查。
- DSH 第三輪 activation stale-capture、recovery enumeration／orphan backup、未知 `--` path 判定。
- production `--manifest` 啟動與 UIA 清單驗證。
- S1 的 Auto／ManualOnce／Locked 狀態、失敗／取消／無效路徑邊界。
- S3 使用實際成功目的地、全部失敗與目的地刪除邊界。
- collapsed `44×104` layout 的文字、badge 與 expanded／collapsed transition。

## v0.2.1：Collapsed shelf 文字裁切修正

狀態：完成。

### 根因

- Root Grid 的 12 DIP margin 同時套用到 expanded 與 collapsed；`44×104` collapsed window 實際只剩約 `20×80` 給 pill。
- `CollapsedPanel` 固定 `Width=32`，舊 collapsed Grid 使用 `* / Auto / *` rows，旋轉後文字在可用高度不足時被 star rows 壓縮。
- 舊 UI test 實測 panel height 只有 `80` DIP，但自然內容需求為 title `38.29` + badge row `32` + hint `20`，合計約 `90.29` DIP，因此會裁切。

### 修正

- Root Grid 移除統一 margin。
- ExpandedPanel 與 DropOverlay 各自加回 `Margin=12`，保留原本 expanded 視覺與內容寬度。
- CollapsedPanel 改用 `Margin=6,4`，維持可見 pill `Width=32`。
- Collapsed content Grid 改為三個 `Auto` rows 並垂直置中，不再讓 star rows 壓縮旋轉文字。
- Collapsed 外框仍為 `44×104` DIP；placement、hover、點擊展開與 tooltip 未改。

檔案：

- `src/FileBox/Views/ShelfWindow.xaml:71`
- `src/FileBox/Views/ShelfWindow.xaml:72-94`
- `src/FileBox/Views/ShelfWindow.xaml:138`
- `src/FileBox/Views/ShelfWindow.xaml:543`

### UI regression test

- 新增 `CollapsedShelf_RotatedTextAndBadgeFitWithinWindow`。
- 測試先驗證舊 layout 確實失敗：panel `80` DIP，需求 `90.29` DIP。
- 修正後量測：
  - WPF window：`44×104` DIP。
  - Collapsed panel：`32×96` DIP。
  - `FileBox` transformed/natural height：`38.29/38.29` DIP。
  - Badge row：`32` DIP。
  - `拖入` transformed/natural height：`20/20` DIP。
  - 目前 125% DPI HWND：`55×130` physical pixels；DPI 120。
- 測試也執行 collapsed → expanded → collapsed，兩個狀態都能正常 layout。

檔案：`tests/FileBox.Tests/UiSmokeTests.cs:226`、`:754`、`:795`、`:808`。

### 版本

- `Version=0.2.1`
- `FileVersion=0.2.1.0`
- `AssemblyVersion=0.2.1.0`
- `InformationalVersion=0.2.1`

檔案：`src/FileBox/FileBox.csproj:15-18`；`CHANGELOG.md:5`。

## EXE release-candidate smoke（DSH 審查對象）

既有 `artifacts/publish/v0.2.0/FileBox.exe` 不包含 v0.2.1 collapsed 修正；DSH 不應直接用它判定最終 source。另已從目前 source 建立 workspace-only review artifact：

```text
artifacts/publish/v0.2.1-review/FileBox.exe
```

- FileVersion：`0.2.1.0`
- ProductVersion：`0.2.1+1b39098f2bafa5cd1cd06578b93088b6c61c4105`
- Size：`77,750,733` bytes
- SHA256：`60374587984A72B104E9FDE073BC41CDBD7D59EB9CCB455FEF6210B8580B95C6`
- Authenticode：`NotSigned`（本版未做程式碼簽章）。
- 目前使用者正執行 `C:\Users\alanc\Downloads\Programs\FileBox-v0.2.0-win-x64.exe`（PID 11708），single-instance mutex 會讓 v0.2.1 review EXE 立刻成為 secondary；依限制沒有終止使用者 process，因此沒有宣稱 v0.2.1 review EXE 已完成實際 program smoke。
- v0.2.1 collapsed layout 已用真正 WPF ShelfWindow 與 HWND 量測；詳細尺寸見上一節。
- 關閉既有 FileBox 後，DSH 應啟動此 v0.2.1 EXE，確認 collapsed pill 文字、badge 與 expanded／collapsed 切換。
- 此 artifact 位於 `artifacts/publish`，不是 `artifacts/releases`、GitHub Release 或正式 tag。

## DSH 第七／八輪 Minor：owner service、production adapter 與 test isolation

狀態：已修正測試缺口；產品行為不變。

### 第八輪 M1：owner 過濾移入 service

- `SendToFirstRunPromptService.PromptIfNeeded(Window? shelf)` 現在自行執行 `shelf?.IsVisible == true ? shelf : null`。
- `App.PromptForSendToOnce` 直接傳入 `_shelfWindow`，不再自行做 ternary，也沒有可直接繞過的 public owner 參數。
- 新測試涵蓋：
  - shelf null：dialog owner 為 null。
  - shelf hidden：dialog owner 為 null。
  - shelf visible：dialog owner 是同一 Window instance。
- 若 App 把 hidden shelf 直接交給 service，service 仍會過濾；若移除 service 過濾，hidden 測試會失敗。

檔案：`src/FileBox/Services/SendToFirstRunPromptService.cs:21`、`:23`；`src/FileBox/App.xaml.cs:542`；`tests/FileBox.Tests/SendToFirstRunPromptServiceTests.cs:9`；`tests/FileBox.Tests/UiSmokeTests.cs:277`、`:316`。

### SendTo prompt 的可見 owner

- `SendToFirstRunPromptService_VisibleOwner_PassesSameOwnerToDialog` 使用真正可見 WPF Window。
- 驗證 `PromptIfNeeded(visibleShelf)` 傳給 `IUserDialogService.Show` 的是同一個 instance，不是 null。
- 既有 null owner、只提示一次、已安裝跳過、Yes 安裝測試全部保留。

檔案：`tests/FileBox.Tests/UiSmokeTests.cs:316`。

### Production WPF adapter

- `WpfUserDialogBackend` 新增 internal `IMessageBoxApi` 注入 seam；production default 仍建立真正的 `WpfMessageBoxApi`。
- `WpfMessageBoxApi` 是唯一直接呼叫 WPF `MessageBox.Show` 的 production 實作。
- 新測試用 fake API 驗證：
  - 無 owner overload 只呼叫無 owner API。
  - owner overload 只呼叫 owner API，owner instance 正確。
- 測試不開啟 modal，也不改變使用者看到的 MessageBox 參數。

檔案：`src/FileBox/Services/WpfUserDialogBackend.cs:5`、`:14`、`:52`、`:70`；`tests/FileBox.Tests/UiSmokeTests.cs:358`。

### 第八輪 M2：production test 的 existing-instance precondition

- 兩個 production EXE tests 在啟動前呼叫 `ProductionTestGuard.EnsureNoExistingFileBoxInstance()`。
- Guard 掃描 live processes 中以 `FileBox` 開頭的 process name，包含 `FileBox-v0.2.0-win-x64` 這類 release 重新命名檔；不操作無關 process，也**不會終止**任何 FileBox。
- 若已有 instance，失敗訊息格式為：
  `FileBox is already running (PID 1357, 2468); close it before running production tests.`
- PID 會去重、排序；precondition 通過後才啟動測試用 FileBox。
- 兩個 guard message tests 驗證多 PID 清楚診斷與空集合不報錯；既有 production `--add`／`--manifest`／125% DPI tests 保留。
- 本輪實際環境的使用者 release process `FileBox-v0.2.0-win-x64`（PID 11708）已被正確辨識；production filter 顯示 `FileBox is already running (PID 11708); close it before running production tests.`，沒有誤啟動 secondary，也沒有終止使用者 process。

檔案：`tests/FileBox.Tests/ProductionTestGuard.cs:8`、`:32`、`:46`；`tests/FileBox.Tests/ProductionTestGuardTests.cs:8`、`:25`；`tests/FileBox.Tests/ProductionDpiPlacementTests.cs:23`、`:144`。

### 未驗證

- 真正 WPF `MessageBox` 仍是 modal，automated test 不直接顯示它；production mapping 由 internal API seam 與 service owner filtering 分層鎖定。
- current-profile no-args production EXE prompt 已實測；隔離乾淨 profile 仍因無法安全覆寫真實 `%APPDATA%` 而未執行。
- production tests 的現有衝突已由使用者 release PID 11708 實測；因不能終止它，兩個 production tests 要等使用者關閉 FileBox 後才能取得 142/142 全綠。

## Release Blocker B1：首次啟動 SendTo prompt 的 null owner

狀態：已修正；current-profile no-args prompt smoke 已通過，隔離 clean-profile 仍未執行。

### 根因

- 乾淨首次啟動時 shelf 尚未顯示，`PromptForSendToOnceAsync` 把 owner 傳成 `null`。
- 原程式呼叫 `MessageBox.Show(Window owner, ...)`；WPF 在 `WindowInteropHelper` 建構時收到 null，拋出 `ArgumentNullException`（HRESULT `0x80004003`）。
- 啟動例外處理因此顯示「FileBox 無法啟動」，構成 v0.1.0 起即存在的 release blocker。

### 修正

- 新增 `IUserDialogService`／`UserDialogService`：owner 為 null 時使用無 owner overload；owner 非 null 時才使用 owner overload。
- `WpfUserDialogBackend` 是唯一直接呼叫 WPF `MessageBox.Show` 的 adapter；實際 overload 選擇已注入化，可用 fake backend 驗證而不開啟 modal。
- 首次啟動流程抽成 `SendToFirstRunPromptService`；集中處理 `SendToPromptShown`、`IsInstalled`、Yes／No、安裝、settings 持久化與安裝例外。
- shelf 隱藏時仍傳 null owner，**不會為了避開例外而強制顯示 shelf**；也不改自動彈出行為。
- 同一個首次 prompt 方法內，安裝失敗訊息使用無 owner overload，沒有同類 null-owner 問題。

檔案：

- `src/FileBox/Services/IUserDialogService.cs:5`
- `src/FileBox/Services/IUserDialogBackend.cs:5`
- `src/FileBox/Services/UserDialogService.cs:19`
- `src/FileBox/Services/WpfUserDialogBackend.cs:5`
- `src/FileBox/Services/SendToFirstRunPromptService.cs:21`
- `src/FileBox/App.xaml.cs:202`、`:534`、`:542`

### 回歸測試

- `UserDialogService_UsesCorrectOverloadForNullAndVisibleOwner`：null owner 走無 owner backend、不拋 `ArgumentNullException`；可見 Window 走 owner overload。
- `PromptIfNeeded_UnpromptedAndMissing_ShowsNoOwnerPromptOnlyOnce`：`SendToPromptShown=false`、`IsInstalled=false` 時提示一次，持久化後不重複；owner 保持 null。
- `PromptIfNeeded_AlreadyInstalled_SkipsPromptAndPersistsShown`：已安裝時不提示。
- `PromptIfNeeded_UserAccepts_InstallsShortcut`：Yes 仍會安裝並更新狀態。
- 所有測試使用注入 prompt／backend，不會卡在 modal MessageBox。

檔案：`tests/FileBox.Tests/UiSmokeTests.cs:226`；`tests/FileBox.Tests/SendToFirstRunPromptServiceTests.cs:9`、`:42`、`:68`。

### Production clean-start smoke

- current profile 的 no-args production EXE 已實際啟動並顯示首次 SendTo prompt，未再出現 null-owner crash；因為沒有回答 prompt，所以沒有寫入提示狀態或安裝捷徑。
- 真正「無 settings、無 SendTo」的隔離 clean-profile smoke 仍未執行。`Environment.GetFolderPath(ApplicationData)` 實測不受 child process 的 `APPDATA` 環境變數覆寫（仍指向 `C:\Users\alanc\AppData\Roaming`），直接隔離會需要 VM／另一個 Windows profile。

## v0.2.0：S1 修改版＋S3

### 版本

狀態：完成。

- `Version=0.2.0`、`FileVersion=0.2.0.0`、`AssemblyVersion=0.2.0.0`、`InformationalVersion=0.2.0`。
- `CHANGELOG.md` 已新增 v0.2.0 的新功能、修正與已知限制。
- `README.md` 已更新目的地狀態、開啟目的地與測試覆蓋說明。
- 未建立 tag、commit、push 或 GitHub Release。

檔案：`src/FileBox/FileBox.csproj:15-18`；`CHANGELOG.md:5`；`README.md:34-40`。

### S1：Auto／ManualOnce／Locked 目的地狀態

狀態：完成。

- 新增 `DestinationSelectionState`：`Auto`、`ManualOnce`、`Locked`。
- 初始狀態為 Auto；從「變更」手動選擇資料夾後固定進入 ManualOnce。
- UI 文字：
  - Auto：`送到：自動偵測目前資料夾`
  - ManualOnce：`送到：本次：<路徑>`
  - Locked：`送到：已鎖定：<路徑>`
- 「變更」按鈕開啟選單，包含「跟隨目前資料夾」、「選擇資料夾…」與可勾選的「保持鎖定」。
- ManualOnce 在至少一個項目成功且本次不是使用者取消時回到 Auto。
- 全部失敗、全部取消、部分成功後取消時保留 ManualOnce，方便直接重試。
- Locked 成功後保持 Locked；只有「跟隨目前資料夾」或取消勾選才回到非鎖定狀態。
- ManualOnce／Locked 送出前會在背景驗證目的地資料夾；不存在或無法存取時顯示紅色原因並停止，不呼叫 picker 或舊 cache 當作 fallback。
- `DestinationResolver` 的 foreground／activation capture 流程未重寫，也未恢復背景 selection polling 或自動 peek。

檔案：

- `src/FileBox/Models/DestinationSelectionState.cs:3`
- `src/FileBox/ViewModels/ShelfViewModel.cs:164`、`:182`、`:498`、`:560`、`:655`、`:815`
- `src/FileBox/Views/ShelfWindow.xaml:379`
- `src/FileBox/Views/ShelfWindow.xaml.cs:523`

測試：

- ManualOnce 成功後回 Auto，下一次送出實際使用目前資料夾。
- Locked 連續送到 B；跟隨目前資料夾後改送到 C。
- 全部失敗、全部取消、部分成功後取消都保留 ManualOnce。
- 手動目的地被刪除時 transfer 與 resolver fallback 均為 0 次，並顯示重新選擇原因。

檔案：`tests/FileBox.Tests/ShelfDestinationStateTests.cs:10`、`:56`、`:96`、`:120`、`:143`、`:168`。

### S3：開啟最近一次成功傳送的目的地

狀態：完成。

- 傳送開始時清除前一批成功目的地，避免「最近一次」被舊結果誤導。
- 本次結果至少有一個成功項目時，保存本次實際使用的 destination；不使用後續 `_destinationFolder` 狀態值。
- 結果區新增「開啟目的地」按鈕；全部失敗、目的地不存在、無法存取或目前忙碌時不可執行。
- 目的地可用性在背景檢查，避免在 UI thread 直接探測慢速／不可用網路路徑。
- 預設 launcher 使用 `explorer.exe` 加一個 `ArgumentList` 路徑，不自動開啟、不在傳送完成時主動搶焦點。
- 開啟失敗有本機 log 與繁中狀態訊息，不崩潰。

檔案：

- `src/FileBox/Services/IExplorerLauncher.cs:5`
- `src/FileBox/Services/ExplorerLauncher.cs:5`
- `src/FileBox/ViewModels/ShelfViewModel.cs:517`、`:687`、`:721`
- `src/FileBox/Views/ShelfWindow.xaml:484`

測試：

- 成功送到 B 後改選 C，開啟目的地仍呼叫 launcher 的 B，且只呼叫一次。
- 全部失敗時 command disabled，不呼叫 launcher。
- 成功後刪除目的地並刷新，command disabled；即使直接呼叫內部流程也不會啟動 Explorer。

檔案：`tests/FileBox.Tests/ShelfDestinationStateTests.cs:194`、`:220`、`:248`。

## DSH 第四輪修正

### 第四輪 m1：UI-level activation／pointer-fixed 測試

狀態：已修正測試缺口；未修改產品行為。

- 新增 `WpfUiTestHost`，在單一 STA 測試執行緒維持真正的 WPF `Application` 與 theme resources，供多個 UI tests 共用。
- `UiSmokeTests.ShelfWindow_PointerDownBeforeActivation_CapturesForegroundBForSend`：
  1. 先 capture folder A。
  2. 不移動 pointer，將假 `IExplorerSelectionService` 的 foreground 改成 folder B。
  3. 對真正 `ShelfWindow` 發出 `PreviewMouseDown`，再實際呼叫 `Window.Activate()`。
  4. 執行 `SendCommand` 並經真實 `DestinationResolver`。
  5. 確認 transfer 目的地為 B、不是 A，picker 未被呼叫，且本次 pointer capture 未被 activation 清除。
- `UiSmokeTests.ShelfWindow_ActivationWithoutPointerCapture_ClearsStaleDestination`：capture A 後不經 pointer-down 直接 activation，確認 `UserActivated` 清除 stale capture；目前 foreground 不可讀時使用 picker，不得回到 A。
- 此測試是 WPF event-level 測試，`PreviewMouseDown` 以 `RaiseEvent` 注入，activation 使用真正 `Window.Activate()`；不是人工滑鼠操作，也不是只測 `DestinationResolver`。
- 沒有恢復自動 peek、background selection polling 或 global hook。

檔案：`tests/FileBox.Tests/UiSmokeTests.cs:210`、`:354`；`tests/FileBox.Tests/WpfUiTestHost.cs:7`。

### 第四輪 m5：100%／150%／200% 與多螢幕 matrix

狀態：可注入 placement matrix 已補；production HWND 與真實 SendTo GUI 有明確未驗證限制。

- 新增 12 個 100%、150%、200% placement cases，涵蓋：
  - 1920×1080、2560×1440、3840×2160 工作區。
  - 左側負 X 工作區。
  - 上方負 X／負 Y 工作區。
  - 右側不同工作區與混合桌面 DPI。
  - 每個環境都驗證 expanded 與 collapsed 的 physical rect 完整落在對應 work area。
- 上述 12 cases 是 calculator／near-production 測試，不冒充 production HWND 量測。
- 保留 production `FileBox.exe --add` 的 125% PMv2 實測，本輪重跑結果：

| 狀態 | DPI | monitor work area | HWND physical rect |
|---|---:|---|---|
| 展開 | 120（125%） | `0,0,1920,1200` | `1407,362,1910,837` |
| 收合 | 120（125%） | `0,0,1920,1200` | `1855,535,1910,665` |

- 保留 production `FileBox.exe --manifest` test；本輪重跑 UIA 讀到 `DESIGN.md`、`README.md`、`2 個項目`、`已加入 2 個項目`。
- 目前環境 probe：`screens=1`、DPI 120（125%）、`DISPLAY1` work area `0,0,1920,1200`。因此沒有實際 production HWND 的 100%／150%／200% 或多螢幕證據。
- 真實 Explorer「右鍵 → 傳送到 → FileBox」仍未驗證。實際執行需在使用者 profile 的真實 `%APPDATA%\Microsoft\Windows\SendTo` 建立捷徑，超出本任務允許的工作目錄修改範圍；WScript、temp SendTo、stale repair、remove scope 與 Named Pipe 分層測試保留且通過。

檔案：`tests/FileBox.Tests/ShelfPlacementCalculatorTests.cs:25`、`:87`；`tests/FileBox.Tests/ProductionDpiPlacementTests.cs`；`tests/FileBox.Tests/SendToShortcutServiceTests.cs`。

### 第四輪 n1：production test 的 shelf 辨識

狀態：已修正。

- `WaitForShelfWindow()` 現在只以 process ID + `AutomationId=FileBoxShelfWindow` 判定 shelf。
- 已移除 `FileBox 暫存架` 中文 title equality fallback。
- title 仍保留在候選視窗 diagnostics；診斷同時輸出 process、HWND、class、automationId、title，因此 AutomationId 遺失時能直接定位原因。

檔案：`tests/FileBox.Tests/ProductionDpiPlacementTests.cs:267`、`:272`。

## DSH 第三輪修正

### 第三輪 m1：pointer 固定時的 stale destination

狀態：已修正。

- `ShelfWindow` 新增 activation event。
- 架子 activated 時若沒有本次 pointer-down capture，App 清除舊 capture。
- pointer-down 發生在 activation 前時，先捕捉真正 foreground；若已捕捉則不在隨後 activation 清除本次 capture。
- `ResolveDestination()` 仍先讀當下 foreground Explorer；沒有本次 capture 時開 picker，不沿用 A。
- 保留 `ClearedCapture_WithoutCurrentExplorer_OpensPicker` 與 `CaptureA_ThenForegroundB_ResolvesToB` service-level 回歸。
- 沒有背景 selection polling。

### 第三輪 m2：recovery 目錄列舉失敗

狀態：已修正。

- `TransferRecoveryCandidate` 新增 `EnumerationComplete`。
- `TransferRecoveryService.DiscoverCandidate` 在 ACL／IO 列舉失敗時回傳不完整。
- `Scan()` 遇到不完整列舉一律保留 journal，不執行 terminal-phase stale cleanup。
- 新增 Failed journal + 模擬 IOException 列舉的測試，確認 journal 留存。

### 第三輪 m3：orphan backup restore

狀態：已修正。

- `CanRestore` 現在直接由實際 `BackupArtifacts` 決定。
- `Restore()` 優先使用 journal BackupPath；若 null／不存在，改用 candidate 掃描到的最新有效 backup artifact。
- 新增 journal BackupPath=null、但目錄內有 `.filebox-backup-*` 的 production-level service 測試，確認可還原且 journal 清除。

### 第三輪 m4：未知 `--` token

狀態：已修正。

- Parser 增加可注入 `pathExists`。
- `--add` 後以 `--` 開頭的 token：若實際為存在路徑，仍加入；若不存在，回報「未知參數或無效路徑」。
- `--` 終止符後的所有 token 視為 path，不額外解析。
- 已補存在 `--weird.txt`、不存在 `--unknown`、`--` 終止符三種測試。

### 第三輪 m5：production 驗證

狀態：部分可驗證項目已補齊。

- production `FileBox.exe --manifest` 已實際啟動；UIA 驗證 `DESIGN.md`、`README.md`、`2 個項目`、`已加入 2 個項目`。
- production `FileBox.exe --add` 仍由 PMv2 test 驗證 expanded／collapsed HWND。
- 100%／150% 與正 origin 多 monitor 仍以 production placement calculator 測試；目前機器只有一個 100% 以外的 125% monitor，沒有變更系統縮放或顯示設定。
- 真實 Explorer「右鍵 → 傳送到 → FileBox」GUI 仍未執行；保留 WScript stale／repair、temp SendTo、pipe add 分層測試。

### 第三輪 n1：placement log

狀態：已修正。

- log 現在印出實際使用的工作區 `monitorWorkArea ?? fallbackWorkArea`。
- monitor 成功時 source=`monitor`；fallback 時 source=`physical-fallback(monitor-info-unavailable)`。

### 第三輪 n2：production test 找視窗

狀態：已修正。

- ShelfWindow 設定固定 `AutomationId=FileBoxShelfWindow`。
- production test 優先以 process + AutomationId 找視窗，再以標題 fallback。
- 找不到時 diagnostic 會列出所有 visible process window 的 class／automationId／title。

## DSH 第二輪修正

### 第二輪 B1：production DPI

狀態：已修正並以 production exe 驗證。

- 移除 `SystemParameters.WorkArea` 再乘 DPI 的 fallback。
- 第一次顯示前先 `WindowInteropHelper.EnsureHandle()`，在有效 HWND 上查 monitor，不再先放到 `-10000`。
- 使用 `MonitorFromWindow`、`GetMonitorInfo`、`GetDpiForWindow`；fallback 改用 `Screen.WorkingArea` 的 physical bounds，不再二次縮放。
- `DpiChanged` 與 `DisplaySettingsChanged` 仍會重新定位。
- 新增 production process 測試：實際啟動 `FileBox.exe --add`，等待 expanded 動畫完成後用 UIA 按「收起暫存架」，再等待 collapsed 尺寸穩定。

量測前明確將 probe thread 設為 `DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2`：

| 狀態 | 實際 work area | HWND physical rect | WPF DIP 等效 |
|---|---|---|---|
| 展開 | `0,0,1920,1200` | `1407,362,1910,837` | `1125.6,289.6,1528,669.6` |
| 收合 | `0,0,1920,1200` | `1855,535,1910,665` | `1484,428,1528,532` |

兩者在 PMv2 physical work area 內；換成 WPF DIP 後也都在 `SystemParameters.WorkArea` 的 `1536×960` 內。DSH 第二輪的 `1536×960` 是 DPI-unaware probe 的 virtual work area，直接與 physical HWND rect 比較會產生比例混用；同一 thread 切到 PMv2 後 monitor 為 `1920×1200`。這個差異已由 production-level test 鎖定。

### 第二輪 M1：目的地凍結

狀態：已修正。

- `ShowShelf()` 每次呼叫都重新 capture，不再只在 hidden／collapsed 時 capture。
- `ShelfWindow` 新增 interaction started／ended 事件；滑鼠進入架子時 capture，離開或失去 activated 時清除。
- `ResolveDestination()` 先讀當下真正 foreground Explorer，再使用「本次互動」的 capture；兩者都沒有就開 picker。
- 送出解析完成後立即 `ClearActivationCapture()`，避免下一批重用舊 A。
- 新增「capture A → foreground B → Resolve 得 B」與 clear 後 foreground 為空 → picker 測試。
- 沒有恢復任何背景 polling。

### 第二輪 M2：stale SendTo 捷徑

狀態：已修正。

- `IShortcutWriter` 增加 readback；`WScriptShortcutWriter.Read()` 讀回 TargetPath／Arguments／WorkingDirectory。
- `SendToShortcutService.IsInstalled()` 只有在 target 等於目前 `Environment.ProcessPath` 且 arguments 等於 `--add` 時才回 true。
- stale target／參數錯誤／讀取失敗都讓 install menu 可用，`Install()` 可覆寫修復。
- `SendToShortcutService.Install()` 與 WScript writer 失敗時都會刪除半成品 `.lnk`。
- 新增以 WScript 建立舊 target、確認 stale、再 Install 修復的測試。

### 第二輪 M3：復原提示 X

狀態：已修正。

- `RecoveryWindow` 改為 `Close`／`Keep`／`Restore` 三態。
- 只有「保留目前狀態」設定 `Keep` 並回傳 DialogResult true。
- X／Esc 保持 `Close`；App 遇到 `Close` 直接返回，不呼叫 `AcknowledgeKeep`。
- 移除 dead `RestoreRequested` property，改使用 `Choice`。
- UI smoke 實際關閉 RecoveryWindow 並確認 Choice=Close、policy 不會 acknowledge；只有 Keep 會 acknowledge。

### 第二輪 Minor／Nit

| ID | 狀態 | 修正 |
|---|---|---|
| m1 | 已修 | `ProductionDpiPlacementTests` 啟動真正 FileBox.exe，以 PMv2 量 expanded／collapsed。 |
| m2 | 已修 | 新增 capture A → foreground B 測試。 |
| m3 | 已修 | 新增 WScript stale target 與 repair 測試。 |
| m4 | 已修 | `--add` 只把精確 `--add`／`--manifest` 當選項；`--weird.txt` 可作相對路徑，支援 `--` 終止符。 |
| m5 | 已修 | WScript／Service 失敗都會清除 partial `.lnk`；IsInstalled 做內容驗證。 |
| m6 | 已修 | Completed／CompletedWithBackup／Failed／Canceled 無 artifact journal 會安全清理；Scan 回傳 cleaned count，App 寫 local log。 |
| n1 | 已修 | 移除 `RestoreRequested`，改用 RecoveryDialogChoice。 |
| n2 | 已修 | failedOutputPath 只由 errorParts append 一次；restore error 不再重複列出，並有路徑只出現一次的測試。 |

## 功能 A：SendTo 右鍵加入暫存架

### 自動彈出移除

狀態：完成。

- 刪除 `TriggerService` 與 `ExplorerPeekDecisionEngine`。
- 不再為 Explorer 選取建立 background timer／polling。
- 移除 `AutoShow` 設定欄位、SettingsViewModel 屬性與設定 UI。
- 舊 `settings.json` 的 `autoShow` 會由 JSON 載入器忽略，不影響其他設定。
- Explorer COM 只在需要解析「送到目前資料夾」時按需呼叫。
- 熱鍵、托盤、SendTo、拖入與命令列仍是唯一加入／顯示入口。

### 命令列

狀態：完成。

- `FileBox.exe --add <path1> <path2> ...`
- `FileBox.exe --manifest <json>`
- 可同時組合 `--add` 與多個 manifest。
- 參數在建立主視窗與 tray 裝配前解析；錯誤以繁體中文 MessageBox 顯示後結束，不崩潰。
- `StartupEventArgs.Args` 使用 Windows 原生命令列拆分；另有 `CommandLineToArgvW` 測試涵蓋空格、中文、emoji 與引號。
- manifest 必須是 JSON 字串陣列；格式錯誤、非字串項目、空陣列及讀取失敗均回報錯誤。
- 路徑存在與有效性、去重與 50 項上限沿用 `StagingStore`。

### 單一實例轉發

狀態：完成。

- 舊純文字 `show` 訊息保持相容。
- `--add` 使用單行 JSON：`{"type":"add","paths":[...]}`。
- 主實例收到後非同步驗證路徑、加入架子，再以 NOACTIVATE 顯示。
- 架子已開啟時不會再次顯示動畫或搶焦點，只更新清單、數量與「已加入 N 個項目」。
- 第二程序送出後退出；若無法通知主程式會顯示錯誤。
- 實際程序測試：第一程序 `--add` 顯示 2 項；第二程序 `--add` 後退出、程序數維持 1、前景不變，主架子更新為 3 項與「已加入 1 個項目」。

### SendTo 捷徑

狀態：完成。

- 托盤選單提供「安裝右鍵選單（傳送到 FileBox）」與「移除右鍵選單」。
- 路徑：`%APPDATA%\Microsoft\Windows\SendTo\FileBox.lnk`。
- Target：`Environment.ProcessPath`。
- Arguments：`--add`。
- Working directory：執行檔所在資料夾。
- 使用 `WScript.Shell` COM；COM 錯誤會顯示繁體中文錯誤。
- 移除只刪除 `FileBox.lnk`。
- 第一次正常啟動會顯示一次安裝詢問；預設不建立，只有使用者選「是」才 Install。
- 以 injectable SendTo 目錄測試，不依賴使用者真實 SendTo；另有 WScript COM 實際建立／讀回 `.lnk` 的測試。

### 功能 A 已知限制

- SendTo 是「傳送到」子選單，不是 Shell extension、`IExplorerCommand` 或 `IContextMenu`。
- 超大量選取受 Windows 命令列長度限制；使用 `--manifest` 或分批。
- 因限制不得修改工作目錄外檔案，未在使用者真實 `%APPDATA%\SendTo` 安裝捷徑做右鍵點擊；以 temp SendTo 路徑與真實 WScript 建立／讀回測試替代，仍建議 DSH 在可接受環境做一次 Explorer GUI 實測。

## DSH 修正

### B1：DPI 出界

狀態：已修正。

- 新增 `ShelfPlacementCalculator`，以監視器實體工作區加上 `GetDpiForWindow` 換算成 WPF DIP。
- `ShelfWindow` 不再把 `SystemParameters.WorkArea` 直接當成目前視窗的實體 `Left`／`Top`。
- 視窗位置與尺寸使用 `SetWindowPos` 的實體像素套用；WPF 動畫仍使用 DIP。
- 掛入 `WM_DPICHANGED` 與 `SystemEvents.DisplaySettingsChanged`，DPI／顯示設定變更後重新定位。
- 展開與收合皆限制在螢幕工作區內；視窗大於工作區時會縮到可用範圍。

量測工作區為 `1536×960`，使用正式 production placement calculator：

| 縮放 | DPI | 狀態 | 實體矩形 left,top,width,height | 右下角 | 結果 |
|---|---:|---|---|---|---|
| 100% | 96 | 展開 | `1126,220,402,520` | `1528,740` | 在工作區內 |
| 100% | 96 | 收合 | `1484,428,44,104` | `1528,532` | 在工作區內 |
| 125% | 120 | 展開 | `1023,155,503,650` | `1526,805` | 在工作區內 |
| 125% | 120 | 收合 | `1471,415,55,130` | `1526,545` | 在工作區內 |
| 150% | 144 | 展開 | `921,90,603,780` | `1524,870` | 在工作區內 |
| 150% | 144 | 收合 | `1458,402,66,156` | `1524,558` | 在工作區內 |

目前測試機實際縮放為 125%（工作區 `1920×1200`），另有真實 HWND 量測：

- 展開：`(1407,362)-(1910,837)`。
- 收合：`(1855,535)-(1910,665)`。
- 兩者都完整落在 `(0,0)-(1920,1200)` 工作區內。

100%／150% 因測試機固定為 125%，是以 production calculator 注入 96／144 DPI 量測；未宣稱為實際切換作業系統縮放後的截圖。

### M1：送到錯誤的 Explorer 資料夾

狀態：已修正。

- `ShellApplication.GetExplorerContext(nint.Zero, ...)` 現在直接拒絕，不再回傳 `Shell.Windows()` 的第一個項目。
- `DestinationResolver` 在架子由隱藏或 collapsed 展開前，先捕捉真正前景的 `CabinetWClass`／`ExploreWClass`。
- 本次捕捉若沒有前景 Explorer，送出時直接開資料夾選擇器，不使用舊 cache。
- 自動監看收到新的前景 context 時才解除 activation capture。
- 多視窗、錯誤 cache、零 HWND 與 invalid preferred folder 均有測試。

### M2：覆寫 crash recovery

狀態：已修正。

- 每筆傳送在碰觸目的地前建立 atomic JSON journal。
- journal 記錄 source／destination／backup／failed／partial 與 phase。
- 成功、失敗或取消後，無殘留產物時刪除 journal；有備份或部分輸出時保留 journal。
- 啟動時在背景載入 pending journal，並掃描該目的地中的 `.filebox-backup-*`、`.filebox-failed-*`、`.filebox-partial-*`。
- 使用自訂「FileBox 復原提示」視窗提供「還原備份」與「保留目前狀態」，不自動刪除任何檔案。
- 還原時若目前目的地已存在，先另存 `.filebox-failed-*`，再放回舊備份。
- 測試模擬 journal 已建立、目的地已搬到 backup 後中止，重新啟動可發現並還原。

### M3：取消失敗未回報

狀態：已修正。

- `RestoreBackupAsync` 已移除，改為同步回復步驟，由背景作業呼叫。
- 取消或失敗時會保留 restore 回傳的錯誤，附加到 `TransferResult.Error`。
- 還原失敗會明確列出備份路徑；partial output 被隔離時也會列出實際路徑。
- 已新增「取消 + 目的地檔案被鎖住導致 restore 失敗」測試，確認來源與備份保留且 journal 留存。

### M4：傳送期間改模式

狀態：已修正。

- `SendAsync()` 開始時 capture `transferMode` 與 `keepAfterCopy`。
- 結果文字、逐項顯示、是否移除全部使用快照。
- 測試在 operation 等待期間把設定從 Copy 改 Move，並關閉 KeepAfterCopy；最終仍以 Copy + Keep 處理。

### Minor findings

| ID | 狀態 | 修正 |
|---|---|---|
| m1 | 已被功能 A 取代 | 自動 peek 與背景 polling 完整移除，不再有全屏 latch。 |
| m2 | 已修 | `DragLeave` 判斷 pointer 是否真的離開；空架子會收合。 |
| m3 | 已修 | 托盤左鍵改用獨立 toggle event；右鍵「顯示暫存架」仍固定顯示。 |
| m4 | 已修 | `IsBusy` 結束且滑鼠在窗外時補啟動 800ms 收合 timer。 |
| m5 | 已修 | 依 `DoDragDrop` 回傳 effects 顯示成功或「已取消拖出」。 |
| m6 | 已修 | `ShowExpanded`／`ShowPeek` 時背景刷新來源失效狀態。 |
| m7 | 已修 | 拖入、失效檢查、transfer path evaluation、backup／restore 改到背景；UI thread 不再同步檢查多個 UNC 路徑。 |
| m8 | 已修 | `IsEnabled()` 比對目前 `Environment.ProcessPath`；舊登錄路徑會重寫，停用時會清掉舊值。 |
| m9 | 已修 | 新增 B1、M1–M4、m1–m5 和相關安全路徑回歸測試。 |
| m10 | 已修 | `AsyncRelayCommand` 本地 catch、operation 名稱與錯誤回報。 |
| m11 | 已修 | `AppDomain.UnhandledException` 在 UI Dispatcher 可用時顯示最小致命錯誤提示。 |
| m12 | 已修 | 日誌只組合 stack method names，不使用含 PDB 路徑的 `StackTrace` 字串。 |
| m13 | 已修 | 移除沒有作用的 `ShelfEdge`／`ShelfTop` 設定欄位；舊 JSON 多出的欄位由 JSON 載入器忽略。 |

### Nit findings

| ID | 狀態 | 修正 |
|---|---|---|
| n1 | 已修 | `TransferResult.WasCanceled` 明確表示取消，不再比對中文錯誤字串。 |
| n2 | 已修 | restore 流程改為同步 helper，由背景工作執行。 |
| n3 | 已修 | 移除未使用的 `ShelfItem.WithMissing`。 |

## 熱鍵說明

DSH 複審時已實際用 `Ctrl+Alt+Space` 顯示與隱藏架子，且未搶走原本 Orca 前景。先前 worker 曾在另一次環境測試得到 Win32 1409；最終 exact Win32 probe 顯示組合鍵可用。結論是 1409 為當時其他程式暫時占用，而非重複註冊或 API 用法錯誤。FileBox 現在遇到占用仍會顯示托盤通知，並保留托盤入口。

## P0 功能對照

| 需求 | 狀態 | 主要證據 |
|---|---|---|
| FR-01 托盤常駐 | 完成 | 啟動無可見主視窗；托盤選單與 toggle |
| FR-02 全域熱鍵 | 完成 | DSH 實測可切換；無 global hook |
| FR-03 浮動架 | 完成 | ToolWindow、NOACTIVATE、實體 DPI 邊界測試 |
| FR-04 Explorer peek | 已移除（功能 A） | 不再因選取自動出現；改由 SendTo／熱鍵／托盤 |
| FR-05 拖入 | 完成 | async path validation、去重、50 上限、只記路徑 |
| FR-06 清單管理 | 完成 | 顯示時刷新失效狀態、移除、清空、顯示位置 |
| FR-07 複製／移動模式 | 完成 | 設定持久化與傳送快照 |
| FR-08 拖出 | 完成 | FileDrop／Preferred DropEffect；取消回報 |
| FR-09 送到目前資料夾 | 完成 | 真前景 capture、picker fallback、journal 安全操作 |
| FR-10 設定持久化 | 完成 | atomic JSON、壞檔 .bad、無效欄位移除 |
| FR-11 單一實例 | 完成 | Mutex + Named Pipe；show 相容 |

## 檔案安全

- 移動成功必須目的地存在，且來源不再存在。
- 同名目的地必須經使用者確認才備份／替換。
- 備份移動前先建立 journal。
- 失敗與取消不刪來源。
- 部分輸出不刪除，會隔離成 `.filebox-partial-*` 並回報路徑。
- restore 失敗會保留 backup 並回報。
- 日誌不含完整來源或建置路徑。

## 主要檔案

- `src/FileBox/Services/ShelfPlacementCalculator.cs`
- `src/FileBox/Views/ShelfWindow.xaml.cs`
- `src/FileBox/Services/DestinationResolver.cs`
- `src/FileBox/Interop/ShellApplication.cs`
- `src/FileBox/Services/TransferService.cs`
- `src/FileBox/Services/TransferJournalStore.cs`
- `src/FileBox/Services/TransferRecoveryService.cs`
- `src/FileBox/Views/RecoveryWindow.xaml(.cs)`
- `src/FileBox/Models/DestinationSelectionState.cs`
- `src/FileBox/ViewModels/ShelfViewModel.cs`
- `src/FileBox/ViewModels/AsyncRelayCommand.cs`
- `src/FileBox/Services/IExplorerLauncher.cs`
- `src/FileBox/Services/ExplorerLauncher.cs`
- `src/FileBox/Services/IUserDialogService.cs`
- `src/FileBox/Services/IUserDialogBackend.cs`
- `src/FileBox/Services/UserDialogService.cs`
- `src/FileBox/Services/WpfUserDialogBackend.cs`
- `src/FileBox/Services/SendToFirstRunPromptService.cs`
- `src/FileBox/Services/CommandLineParser.cs`
- `src/FileBox/Services/SendToShortcutService.cs`
- `src/FileBox/Services/WScriptShortcutWriter.cs`
- `src/FileBox/Services/SingleInstanceService.cs`
- `src/FileBox/Resources/Theme.xaml`
- `src/FileBox/Views/ShelfWindow.xaml(.cs)`
- `CHANGELOG.md`
- `README.md`
- `tests/FileBox.Tests/`

## 未完成與限制

- 100%／150%／200% 與多螢幕是 calculator／near-production matrix，不是實體切換 OS 縮放或 production HWND；125% 單螢幕有實際 HWND 量測。
- 啟動 orphan 掃描以 pending journal 所指的目的地資料夾為範圍；不會遞迴掃描整顆磁碟。
- 多螢幕跨次啟動位置記憶仍屬 P1；目前支援所在監視器、DPI 與顯示設定變更重新定位。
- 完整鍵盤無障礙未完成；v0.2.1 self-contained review artifact 已生成，但因既有 FileBox PID 11708 佔用 single-instance，尚未放入 release archive 或完成 program smoke。
- 真實 Explorer「傳送到」GUI 點擊未完成，因為需修改工作目錄外的真實 SendTo profile；捷徑建立、COM 內容與 pipe 加入已分層實測。
- WPF activation test 以 `RaiseEvent` 模擬 pointer-down，再由 `Window.Activate()` 執行 activation；沒有人工滑鼠移入、鍵盤 Alt+Tab 或 DPI／monitor 實體切換。
- S1 的 Locked 狀態只存在於本次 FileBox 執行期間，不持久化到 settings.json。
- S3 的 launcher 以注入替身驗證；automated test 沒有實際開啟本機 Explorer 做視覺複驗，離線／慢速 UNC 的實際 timeout 也未量測。
- 首次啟動 null-owner 修正已用 injected dialog/backend、first-run coordinator 與 current-profile no-args production EXE 驗證；隔離 clean-profile smoke 因無法在不改寫使用者 `%APPDATA%` 的前提下隔離而未執行。
- Production EXE tests 若偵測既有 FileBox 會以 PID  precondition failure 停止，不會殺使用者 process；執行前需先關閉使用中的 FileBox。
- 目前完整 suite 142 tests 中 140 passed；兩個 production tests 因使用者 FileBox PID 11708 被 precondition 正確阻擋，需關閉後重跑。
- v0.2.1 只修 collapsed layout；未做最近目的地、S2、S4、S5、S7、S8，也未新增 Shell extension 或背景 Explorer polling。
- 未建立 commit／push。

## 給 DSH 複審的重點

1. Root margin 是否已正確移到 ExpandedPanel／DropOverlay，expanded 寬高、shadow、corner radius 與內部 14 DIP margin 是否維持。
2. CollapsedPanel `32×96` arrange、三個 Auto rows 與垂直置中，是否讓 rotated title、badge、hint 都不被 parent 裁切。
3. New UI test 是否以 transformed bounds vs natural desired height 驗證，且不依賴實體 pixel 或單一 DPI。
4. v0.2.1 version metadata、CHANGELOG、collapsed→expanded→collapsed 回歸是否完整。
5. 使用者關閉 FileBox PID 11708 後，DSH 應重跑完整 suite 至預期 142/142，並用 `artifacts/publish/v0.2.1-review/FileBox.exe`（SHA256 `603745…95C6`）實際確認 collapsed 外觀；目前不得殺使用者 process。

