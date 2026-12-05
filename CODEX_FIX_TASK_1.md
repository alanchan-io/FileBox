# Codex 修正任務 1：處理 DSH 審查發現

## 背景

DSH 已完成對 FileBox MVP 的獨立審查，結論是 **CHANGES REQUIRED**：

- Blocker：1
- Major：4
- Minor：13
- Nit：3

完整報告在 `C:\Users\alanc\Desktop\FileBox\REVIEW.md`。請先完整閱讀，不要只依這份摘要。

## 任務

在同一個工作目錄修正 DSH 的發現，完成後重新 build/test，更新 `CODEX_REPORT.md`，回報證據。

**不要**修改 `REVIEW.md`。**不要**建立 commit。**不要**實作「右鍵加入暫存架」；那是下一步的獨立變更，不在本次修正範圍。本次也不要改變自動彈出的產品行為。

## 必須修正（Blocker／Major）

### B1：125% DPI 下浮動架出界

- 依 `REVIEW.md` B1 的檔案與行號修正。
- `CalculateWindowPosition()` 必須把工作區從實體像素轉成 WPF DIP；不可把 `SystemParameters.WorkArea` 的實體像素直接當 `Left`／`Top`。
- 處理 `DpiChanged`、監視器切換。
- 在 100%、125%、150% 重新量測；展開與收合都必須完整落在工作區內。
- 加回歸測試或可重現的量測腳本。

### M1：送到錯誤的 Explorer 資料夾

- 依 `REVIEW.md` M1 修正。
- 不可在沒有前景 Explorer 時使用 `Shell.Windows()` 的第一個視窗。
- 必須以真正前景的 `CabinetWClass`／`ExploreWClass` 為準；否則開資料夾選擇器。
- 在架子取得前景前捕捉 context，或使用可靠的前景來源。
- 加多視窗／關閉自動顯示的測試。

### M2：覆寫備份沒有 crash recovery

- 依 `REVIEW.md` M2 修正。
- 在移動舊目的地到 backup 前，先寫入可辨識的 transfer journal（例如 JSON）。
- 啟動時掃描 orphan `.filebox-backup-*`、`.filebox-failed-*`、`.filebox-partial-*`，提供還原／保留提示。
- 確保 journal 在成功／失敗／取消後正確清理。
- 加中斷模擬測試（可在 journal 層模擬，不必真的斷電）。

### M3：取消失敗沒有回報原目的地未還原

- 依 `REVIEW.md` M3 修正。
- `RestoreBackupAsync` 的回傳錯誤必須附加到 `TransferResult.Error`。
- partial output 的路徑也要回報。
- 加「取消 + restore 失敗」測試。

### M4：傳送期間改模式會用新語意處理結果

- 依 `REVIEW.md` M4 修正。
- `SendAsync()` 開始時 capture `transferMode` 與 `keepAfterCopy` 快照；整個流程、結果顯示、是否移除都用快照。
- 或禁止傳送期間開啟設定；但快照較建議。
- 加「傳送中改模式」測試。

## 應該修正（Minor）

- m1：全屏抑制 latch；退出全屏後要能恢復 peek。
- m2：`DragLeave` 在架子為空時收合。
- m3：托盤左鍵要 toggle 顯示／隱藏。
- m4：忙碌結束且滑鼠不在視窗時，補啟動收合 timer。
- m5：拖出取消時不要顯示「已拖出」；依 `DoDragDrop` 回傳 effects 判斷。
- m6：顯示架子時刷新失效來源狀態，不要只在拖入／送出後更新。
- m7：把慢速網路／大量路徑的同步存在檢查移出 UI thread，或限制同步檢查；至少避免一次檢查 50 個 UNC 路徑造成可見凍結。
- m8：開機啟動值要與目前 `Environment.ProcessPath` 比對，不一致時更新。
- m9：補 B1、M1–M4、m1–m5 的回歸測試；不要只加 happy path。
- m10：`AsyncRelayCommand` 的 async void 例外要有本地 catch，回報操作名稱。
- m11：`AppDomain.UnhandledException` 在安全時顯示最小提示；至少不要只寫 log。
- m12：日誌 stack trace 不要保留完整建置路徑，或明確記錄這個例外。
- m13：`ShelfEdge`／`ShelfTop` 要么接到 `ShelfWindow` 並可運作，要么從 settings 移除；不要留下沒有作用又會誤導的欄位。

## 可順手修正（Nit）

- n1：用 `WasCanceled`／enum 取代中文字串判斷。
- n2：`RestoreBackupAsync` 不要假 async；改成同步或真正 async。
- n3：移除未使用的 `ShelfItem.WithMissing`，或實際使用。

## 驗證要求

1. `dotnet build -c Debug` 成功，0 warnings／0 errors。
2. `dotnet test` 全部通過；新增測試要能抓到原本的 B1／M1–M4。
3. 在 100%、125%、150% DPI 量測浮動架位置；把數據寫入 `CODEX_REPORT.md`。
4. 更新 `CODEX_REPORT.md`：
   - 新增「DSH 修正」章節，逐項對應 B1／M1–M4／m1–m13／n1–n3。
   - 說明哪些已修、哪些延後及原因。
   - 更新熱鍵說明：DSH 實測 `Ctrl+Alt+Space` 可切換，與你原本的 1409 觀察不同；請記錄實際狀況。
5. 回報時附上：
   - 狀態。
   - build/test 結果。
   - 每個 Blocker／Major 的修正摘要與檔案。
   - 仍未修正的項目與原因。
   - 給 DSH 複審的重點。

## 限制

- 不要修改工作目錄以外的檔案。
- 不要建立 commit／push。
- 不要加入網路、遙測、global hook。
- 不要靜默覆寫或提前刪除來源。
- 不要修改 `REVIEW.md`。
- 不要實作右鍵選單或改動自動彈出行為。
