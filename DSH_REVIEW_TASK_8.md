# DSH 第八輪審查任務：第七輪 Minor 測試覆蓋補強

## 角色

你是獨立的審查代理（DSH）。Codex 已補第七輪 Minor：App owner 選擇、`SendToFirstRunPromptService` 可見 owner、`WpfUserDialogBackend` 的 overload routing。請獨立驗證，不要直接相信 `CODEX_REPORT.md`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

- `REVIEW_7.md`：上一輪 PASS WITH MINOR。
- `CODEX_FIX_TASK_6.md`：本輪要求。
- `CODEX_REPORT.md`：Codex 自述。
- `CHANGELOG.md`、`README.md`。

## 必須驗證

### M1：App owner 選擇

- `App.SelectSendToPromptOwner` 是否存在，且 `PromptForSendToOnce` 是否真的使用它。
- 測試是否覆蓋：
  - `shelf == null` → `null`。
  - shelf 存在但 `IsVisible == false` → `null`。
  - shelf 存在且 `IsVisible == true` → 同一個 instance。
- 測試是否不是 no-op；若把方法改回直接傳 `_shelfWindow`，測試是否會失敗。

### M2：`SendToFirstRunPromptService` 可見 owner

- 是否補了可見 owner 測試，且斷言傳給 `IUserDialogService.Show` 的 owner 是同一個 instance。
- 既有 null owner、已安裝跳過、Yes 安裝、只提示一次測試是否仍存在。

### M3：production adapter

- `WpfUserDialogBackend` 是否可在不開 modal 下測試（例如 internal `IMessageBoxApi`）。
- 測試是否驗證：
  - 無 owner overload → 無 owner API。
  - 有 owner overload → owner API，且 owner 正確。
- production 是否仍使用真正的 WPF `MessageBox`；不要為了測試改變使用者行為。
- 若用 source-level guard 代替，檢查它是否真的能抓到 `MessageBox.Show(null` 回歸，並如實說明限制。

### 回歸

- build 0 warnings／0 errors；test 數量與結果（Codex 聲稱 138/138）。
- 既有 135 tests、production `--add`／`--manifest`／125% DPI、S1／S3、功能 A 不得退化。
- 版本 metadata、CHANGELOG、README 仍為 0.2.0。
- 沒有擴大功能範圍、沒有恢復自動 peek／背景 polling。

## 輸出

建立 `REVIEW_8.md`（不要覆蓋舊報告）：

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
- 不要修改 `REVIEW.md`～`REVIEW_7.md`。
- 唯一允許寫入的是 `REVIEW_8.md`。
- 不要只重複 Codex 報告。

## 回報

- 結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題。
- `REVIEW_8.md` 路徑。
- 未驗證項目。

如果結論是 `PASS`，Coordinator 會重新打包 v0.2.0。
