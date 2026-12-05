# DSH 第七輪審查任務：首次啟動 SendTo prompt Blocker 修正

## 角色

你是獨立的審查代理（DSH）。Codex 已修正 release blocker：乾淨首次啟動時，shelf 隱藏導致 `MessageBox.Show(null owner, ...)` 拋 `ArgumentNullException`。請獨立驗證，不要直接相信 `CODEX_REPORT.md`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

- `REVIEW_6.md`：上一輪 PASS。
- `CODEX_FIX_TASK_5.md`：本輪 Blocker 修正要求。
- `CODEX_REPORT.md`：Codex 自述。
- `CHANGELOG.md`、`README.md`。

## 必須驗證

### B1：null owner MessageBox

- 確認 `PromptForSendToOnceAsync` 不再直接把 `null` 傳給 `MessageBox.Show(Window owner, ...)`。
- 確認 shelf 隱藏／`null` 時使用無 owner overload；shelf 可見時使用 owner overload。
- 檢查 `SendToFirstRunPromptService`、`UserDialogService`、`WpfUserDialogBackend` 的分支是否正確。
- 檢查同一個首次啟動路徑是否還有其他 `WindowInteropHelper(null)`／`MessageBox.Show(null owner)` 風險。
- 是否仍保持「不自動顯示 shelf」的產品行為。

### 回歸測試

- Codex 聲稱新增 4 個不開 modal 的測試；確認它們真的覆蓋：
  1. shelf 隱藏／null owner 不會拋 `ArgumentNullException`。
  2. shelf 可見時 owner 正確。
  3. `SendToPromptShown=false`、`IsInstalled=false` 會进入提示。
  4. `SendToPromptShown=true` 不會重複提示。
- 測試不是 no-op；是否能抓到原本 `MessageBox.Show(null, ...)` 的回歸。
- 若測試只用 fake，確認 fake 不會掩蓋真正的 WPF overload 問題；必要時檢查 production adapter 的分支。

### 其他回歸

- build 0 warnings／0 errors；test 數量與結果（Codex 聲稱 135/135）。
- 既有 131 tests、production `--add`／`--manifest`／125% DPI 測試不得退化。
- v0.2.0 S1／S3、功能 A、拖入／拖出、複製／移動、熱鍵、托盤、設定不得退化。
- 版本 metadata 仍為 0.2.0；`CHANGELOG.md`／`README.md` 是否如實描述。
- 沒有擴大功能範圍、沒有恢復自動 peek／背景 polling。

## 輸出

建立 `REVIEW_7.md`（不要覆蓋舊報告）：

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
- 不要修改 `REVIEW.md`～`REVIEW_6.md`。
- 唯一允許寫入的是 `REVIEW_7.md`。
- 不要只重複 Codex 報告。

## 回報

- 結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題。
- `REVIEW_7.md` 路徑。
- 未驗證項目。

如果結論是 `PASS` 或只剩不影響功能的未驗證 GUI／profile 項目，Coordinator 會重新打包 v0.2.0。
