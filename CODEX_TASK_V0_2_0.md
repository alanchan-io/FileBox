# Codex 任務：FileBox v0.2.0 — S1 修改版 + S3

## 背景

DSH 第五輪審查：**PASS**（121/121 tests）。
DSH 建議審查結論：下一版只做 **S1 修改版 + S3**；S5 可延後，S2／S4／S6／S9／S10 延後，S7／S8 不做。

完整建議：`SUGGESTIONS.md`、`SUGGESTION_REVIEW.md`。

## 版本

- 版本：`0.2.0`；tag 由 Copilot 在發佈時建立（本任務不要發佈、不要 commit）。
- 更新 `src/FileBox/FileBox.csproj` 的 `<Version>`、`<FileVersion>`、`<AssemblyVersion>`、`<InformationalVersion>`。
- 更新 `CHANGELOG.md` 的 v0.2.0 段落（功能 + 修正 + 已知限制）。

## 任務 S1：目的地狀態修正（MODIFY，最高優先）

### 問題

目前 `ShelfViewModel` 只要按過一次「變更」選資料夾，`_destinationPickedManually` 就會一直是 `true`：

- 之後每次「送出」都送到同一個資料夾，即使使用者已導航到別處。
- UI 只顯示 `送到：<路徑>`，沒有「已鎖定」或「回到自動」提示。

### 要求

1. 目的地狀態明確化，至少三種：
   - `Auto`：跟隨目前前景 Explorer 資料夾。
   - `ManualOnce`：本次手動選 B；送出成功後回到 `Auto`。
   - `Locked`：使用者明確勾選「保持鎖定」；持續送到 B，直到「回到自動」。
2. 手動選擇預設是 **ManualOnce**，不是永久鎖定。
3. 目的地列文字：
   - `送到：自動偵測目前資料夾`
   - `送到：本次：<路徑>`
   - `送到：已鎖定：<路徑>`
4. 「變更」選單至少包含：
   - `跟隨目前資料夾`（清除手動／鎖定，回到 Auto）
   - `選擇資料夾…`
   - `保持鎖定`（只在手動選過資料夾後可用；勾選後 ManualOnce → Locked）
5. 送出成功後：
   - ManualOnce → Auto。
   - Locked → 保持 Locked。
   - 若全部失敗或使用者取消：不要清除 ManualOnce（讓使用者可以重試），但 UI 要顯示目前狀態。
6. 目的地不存在：
   - 顯示原因，要求重新選擇；不得靜默 fallback 到別的路徑。
7. 不要在這一版做「最近目的地」清單；DSH 建議延後。
8. 不恢復自動 peek／背景 selection polling。

### 建議實作位置

- `src/FileBox/ViewModels/ShelfViewModel.cs`：`_destinationFolder`、`_destinationPickedManually`、`DestinationText`、`ChooseDestination`、`SendAsync`。
- `src/FileBox/Views/ShelfWindow.xaml`：目的地列與「變更」選單。
- `src/FileBox/Models/`：如需 `DestinationSelectionState` enum，保持小型、可測試。
- 既有 `DestinationResolver` 的 foreground／capture 流程不要重寫；S1 只改「手動選擇的生命週期與 UI 狀態」。

### 測試

- 手動選 B → 送出成功 → 下一次目的地回到 Auto。
- 手動選 B → 勾「保持鎖定」→ 送出成功 → 下一次仍是 B；按「回到自動」後恢復 Auto。
- 手動選 B → 取消／全部失敗 → 仍顯示本次 B，可重試。
- 目的地被刪除 → 顯示錯誤，不送到其他資料夾。
- UI 文字三態正確。
- 既有 A→B capture、activation、production `--manifest` 測試不得退化。

## 任務 S3：傳送後「開啟目的地」（DO）

### 要求

1. 記住**最近一次實際成功傳送**的目的地，不要用 `_destinationFolder` 的目前值代替。
2. 結果區加「開啟目的地」按鈕：
   - 只在最近一次傳送有至少一個成功項目，且資料夾仍存在時可用。
   - 按下以 `explorer.exe <path>` 開啟；不自動開啟、不搶焦點。
   - 目的地不存在／網路路徑不可用：按鈕不可用或顯示原因，不崩潰。
3. 不影響逐項結果、失敗項目保留、S1 的目的地狀態。

### 測試

- 成功送出 → 開啟目的地 command 被呼叫一次，路徑正確。
- 全部失敗 → 按鈕不可用。
- 成功後目的地被刪除 → 按鈕不可用／顯示原因。
- 不用真實 Explorer GUI；注入 launcher／service 測試。

## 限制

- 不要修改 `REVIEW*.md`、`SUGGESTIONS.md`、`SUGGESTION_REVIEW.md`。
- 不要建立 commit／push、不要發佈 GitHub Release。
- 不要恢復自動彈出、背景 selection polling、global keyboard hook。
- 不要做 S2／S4／S5／S7／S8。
- 不要靜默覆寫、不提前刪除來源。
- 不要為了讓測試通過而修改產品行為。

## 驗證

1. `dotnet build -c Debug` 0 warnings／0 errors。
2. `dotnet test` 全部通過；新增測試要能抓到 S1 的「ManualOnce 永久鎖定」回歸與 S3 的「開錯目的地」回歸。
3. 既有 121 tests、production `--add`／`--manifest`／125% DPI 測試不得退化。
4. 更新 `CODEX_REPORT.md`：新增 v0.2.0／S1／S3 章節，列已修、未驗證、限制。
5. 回報：狀態、build/test 數量、每個需求的檔案／行號、未驗證項目、給 DSH 第六輪複審的重點。
