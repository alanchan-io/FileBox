# Codex 修正任務 6：DSH 第七輪 Minor — App owner 選擇與 production adapter 測試

## 背景

DSH 第七輪：**PASS WITH MINOR**。

- Blocker：0
- Major：0
- Minor：1
- Nit：0

Minor B1：現有測試證明 `UserDialogService` 的 null/owner adapter 選擇，但沒有覆蓋 **App 的 owner 選擇** 與 **production `WpfUserDialogBackend`**。若日後有人把 `App.PromptForSendToOnce` 改回直接 `MessageBox.Show(null, ...)`，或把 `WpfUserDialogBackend` 的無 owner overload 改成 owner overload，現有 135 tests 不會失敗。

完整報告：`C:\Users\alanc\Desktop\FileBox\REVIEW_7.md`。

## 任務

只補測試與最小可測試性重構，不改變產品行為。

### M1：App owner 選擇

- 將 `App.PromptForSendToOnce` 的：
  ```csharp
  _shelfWindow?.IsVisible == true ? _shelfWindow : null
  ```
  抽成一個 internal static 小方法，例如：
  ```csharp
  internal static Window? SelectSendToPromptOwner(Window? shelf)
      => shelf?.IsVisible == true ? shelf : null;
  ```
- 新增測試：
  - `shelf == null` → `null`。
  - shelf 存在但 `IsVisible == false` → `null`。
  - shelf 存在且 `IsVisible == true` → 同一個 instance。
- App 呼叫端必須使用這個方法；不要為了測試而改變實際 owner 行為。

### M2：`SendToFirstRunPromptService` 的可見 owner

- 補一個測試：shelf 可見時，`PromptIfNeeded(owner)` 傳給 `IUserDialogService.Show` 的 owner 是同一個 instance，且不是 null。
- 保留既有 null owner、已安裝跳過、Yes 安裝、只提示一次測試。

### M3：production adapter

- 讓 `WpfUserDialogBackend` 可在不開 modal 的情況下測試，例如注入一個 internal `IMessageBoxApi`（或等價 abstraction）。
- 測試：
  - 無 owner overload 呼叫的是無 owner API。
  - 有 owner overload 呼叫的是 owner API，且 owner 正確。
- production 仍使用真正的 WPF `MessageBox`；不要改變使用者看到的行為。
- 若你認為 M3 會過度改動 production，改用 DSH 建議的 source-level guard test（檢查 production 沒有 `MessageBox.Show(null` 形式），但要說明限制。

## 驗證

1. `dotnet build -c Debug` 0 warnings／0 errors。
2. `dotnet test` 全部通過；既有 135 tests 不得退化。
3. 新增測試要能抓到：
   - App 改回直接 `MessageBox.Show(null, ...)`；
   - production adapter 的 overload 交換。
4. 更新 `CODEX_REPORT.md`：DSH 第七輪 Minor 章節、測試、未驗證。
5. 回報：狀態、build/test 數量、檔案／行號、測試如何抓到回歸、給 DSH 第八輪複審的重點。

## 限制

- 不要修改 `REVIEW*.md`。
- 不要 commit／push／發佈。
- 不要擴大功能範圍；不要恢復自動彈出／背景 polling。
