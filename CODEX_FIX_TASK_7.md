# Codex 修正任務 7：DSH 第八輪兩個 Minor（call-site 與 test isolation）

## 背景

DSH 第八輪：**PASS WITH MINOR**。

- Blocker：0
- Major：0
- Minor：2
- Nit：0

完整報告：`C:\Users\alanc\Desktop\FileBox\REVIEW_8.md`。

## M1：App 首次 prompt 的 call site 沒有被鎖住

### 問題

`App.SelectSendToPromptOwner` 的 null／hidden／visible 三態有 helper test，但沒有 test 走 `PromptForSendToOnce()`。若把 call site 改回直接傳 `_shelfWindow`，138 tests 仍會通過，原始 regression 可在 call site 復活。

### 要求

- 讓 owner 過濾成為 **service 內部責任**，而不是只靠 App 的 ternary：
  - 把 `SendToFirstRunPromptService.PromptIfNeeded` 的參數改為 `Window? shelf`，在 service 內做 `shelf?.IsVisible == true ? shelf : null`。
  - 或新增一個 `SendToPromptCoordinator`，由 App 傳入 `_shelfWindow`，coordinator 內過濾 owner。
- App 的 `PromptForSendToOnce()` 必須呼叫這個 service／coordinator，不要自己再做 owner ternary。
- 保留或移除 `App.SelectSendToPromptOwner` 均可；若保留，必須是 service 使用的同一條路徑，不能只是 helper test。
- 新增測試：
  - shelf null → service 傳給 dialog 的 owner 為 null。
  - shelf hidden → owner 為 null。
  - shelf visible → owner 是同一個 instance。
- 測試要能抓到「App 直接把 hidden shelf 當 owner」的回歸；若無法直接測 App，至少 service 的 API 必須強制過濾，App 沒有 bypass 的路徑。

## M2：production DPI test 被既有 FileBox instance 干擾

### 問題

若使用者已開著 FileBox，`ProductionDpiPlacementTests` 啟動的 `FileBox.exe` 會成為 secondary，立即退出；測試只等自己的 PID，最後得到「No visible top-level process windows」的假失敗。第一次完整 `dotnet test` 因此 137/138，清除殘留 process 後 138/138。

### 要求

- 在 `ProductionDpiPlacementTests` 啟動 production exe 前，檢查是否已有其他 `FileBox` process：
  - 若有，使用清楚的 failure message 說明「FileBox is already running (PID ...); close it before running production tests」。
  - 不要為了測試而殺掉使用者正在執行的 FileBox。
- 或在可行範圍內加 test-only instance identity，讓 test process 不與使用者 instance 衝突；若這樣做，production 預設行為不能改變。
- 新增／調整測試，確保 precondition 的診斷清楚；不要把環境問題誤判成 product regression。
- 保留 production `--add`／`--manifest`／125% DPI 測試本身，不要降低覆蓋。

## 驗證

1. `dotnet build -c Debug` 0 warnings／0 errors。
2. `dotnet test` 全部通過；既有 138 tests 不得退化。
3. 新增 M1 測試要能抓到 call-site／hidden owner 回歸；M2 的 precondition 要能給出清楚訊息。
4. 更新 `CODEX_REPORT.md`：DSH 第八輪 Minor 章節、測試、未驗證。
5. 回報：狀態、build/test 數量、檔案／行號、測試如何抓到回歸、給 DSH 第九輪複審的重點。

## 限制

- 不要修改 `REVIEW*.md`。
- 不要 commit／push／發佈。
- 不要擴大功能範圍；不要恢復自動彈出／背景 polling。
- 不要為了 test 殺掉使用者既有 process。
