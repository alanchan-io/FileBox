# DSH 第五輪審查任務：第四輪 Minor／Nit 修正複審

## 角色

你是獨立的審查代理（DSH）。Codex 已修正你第四輪的 m1、m5、n1。請獨立驗證，不要直接相信 `CODEX_REPORT.md`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

- `REVIEW_4.md`：你第四輪的報告。
- `CODEX_REPORT.md`：Codex 第四輪修正自述。
- `CODEX_FIX_TASK_4.md`：本輪修正要求。
- `FEATURE_A_SENDTO.md`、`DESIGN.md`、`REVIEW_CHECKLIST.md`。

## 必須驗證

### m1：WPF/UI-level activation 測試

- 確認新增的是真正 `ShelfWindow`／WPF window 層級測試，不是只測 `DestinationResolver`。
- 是否重現「先 capture A → pointer 不移動／不重新進入架子 → 前景變 B → 送出」。
- 斷言是否為 B 或 picker，不得為 A。
- 是否另測 pointer-down 在 activation 前發生時，`UserInteractionStarted` 捕捉當下前景，activation 不清掉本次 capture。
- 新增測試是否真能抓到回歸（必要時做 mutation／暫時移除修正的檢查，但不要修改程式碼；可用閱讀與測試設計判斷）。
- 不要恢復背景 selection polling。

### m5：DPI／多螢幕矩陣與 production 驗證

- 確認新增的 12 個 matrix cases 覆蓋 100%、150%、200%、多螢幕、負座標、不同工作區、混合 DPI、clamping。
- 確認這些是 calculator／near-production，沒有冒充 production HWND。
- production 125% HWND 與 `--manifest` 是否仍通過。
- 100%／150%／200% production HWND、實體多螢幕、真實 Explorer SendTo GUI 是否如實標示未驗證；若 Codex 聲稱已驗證，要有證據。
- 不要把「環境無法驗證」誤判為 code defect。

### n1：production test 移除 title fallback

- 確認只以 `AutomationId="FileBoxShelfWindow"` 判定 shelf，不再以 `FileBox 暫存架` 字串匹配。
- 找不到時是否有 process／class／automationId／title 診斷。
- 保留 title 只作診斷，不作判定。

### 回歸

- 功能 A：`--add`、`--manifest`、單一實例、SendTo 安裝／移除、無自動彈出。
- 拖入／拖出、複製／移動、熱鍵、托盤、設定。
- build 0 warnings／0 errors；test 數量與結果（Codex 聲稱 121/121）。
- 新增測試不是 no-op。
- 既有 production `--add`／`--manifest`／125% DPI 測試未退化。

## 輸出

建立 `REVIEW_5.md`（不要覆蓋舊報告）：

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
- 不要修改 `REVIEW.md`／`REVIEW_2.md`／`REVIEW_3.md`／`REVIEW_4.md`。
- 唯一允許寫入的是 `REVIEW_5.md`。
- 不要只重複 Codex 報告。

## 回報

- 結論。
- Blocker／Major／Minor 數量。
- 最嚴重的 3–5 個問題。
- `REVIEW_5.md` 路徑。
- 未驗證項目。

如果結論是 `PASS` 或只剩不影響功能的未驗證 GUI／硬體項目，Coordinator 會進入建議階段。
