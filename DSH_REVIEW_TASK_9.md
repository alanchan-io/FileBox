# DSH 第九輪審查任務：第八輪兩個 Minor 修正

## 角色

你是獨立的審查代理（DSH）。Codex 已修正第八輪的 call-site 與 test isolation 兩個 Minor。請獨立驗證，不要直接相信 `CODEX_REPORT.md`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

- `REVIEW_8.md`：上一輪 PASS WITH MINOR。
- `CODEX_FIX_TASK_7.md`：本輪要求。
- `CODEX_REPORT.md`：Codex 自述。
- `CHANGELOG.md`、`README.md`。

## 必須驗證

### M1：owner 過濾移入 service

- `SendToFirstRunPromptService.PromptIfNeeded` 是否接受 `Window? shelf` 並在 service 內過濾：
  - null → owner null。
  - hidden → owner null。
  - visible → 同一個 instance。
- `App.PromptForSendToOnce()` 是否直接傳 `_shelfWindow`，沒有再自己做 ternary，也沒有 bypass service 的路徑。
- 新增 tests 是否覆蓋 null／hidden／visible，且能抓到「hidden shelf 被當 owner」的回歸。
- 若 `SelectSendToPromptOwner` 仍存在，確認它是否已成為 dead code；若是，應移除或說明保留原因。

### M2：production test isolation

- `ProductionDpiPlacementTests` 啟動 production exe 前，是否偵測既有 `FileBox` process。
- 有既有 instance 時，是否給出清楚 PID／訊息，而不是「No visible top-level process windows」的假失敗。
- 是否沒有殺掉使用者既有 process。
- 在無衝突時，production `--add`／`--manifest`／125% DPI tests 是否仍通過。
- 若使用 test-only instance identity，確認 production 預設行為未改變。

### 回歸

- build 0 warnings／0 errors；test 數量與結果（Codex 聲稱 140/140）。
- 既有 138 tests、S1／S3、功能 A、copy/move、drag data、SendTo、單一實例不得退化。
- 版本 metadata、CHANGELOG、README 仍為 0.2.0。
- review EXE 重新 publish 後，`--add` 與無參數 smoke 是否有證據；clean-profile `%APPDATA%` 隔離限制是否如實標示。
- 沒有擴大功能、沒有恢復自動 peek／背景 polling。

## 輸出

建立 `REVIEW_9.md`（不要覆蓋舊報告）：

- 結論：`PASS` / `PASS WITH MINOR` / `CHANGES REQUIRED`。
- build/test。
- findings：Blocker／Major／Minor／Nit。
- 每個 finding 的檔案／行號、重現、預期、實際、影響、建議。
- 已驗證通過項目。
- 未驗證項目與原因。
- 建議下一步。

## 禁止

- 不要修改程式碼。
- 不要建立 commit／push。
- 不要修改 `REVIEW.md`～`REVIEW_8.md`。
- 唯一允許寫入的是 `REVIEW_9.md`。
- 不要只重複 Codex 報告。

## 回報

- 結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題。
- `REVIEW_9.md` 路徑。
- 未驗證項目。

如果結論是 `PASS`，Coordinator 會重新打包 v0.2.0。
