# Codex 修正任務 5：Blocker — 首次啟動 SendTo 提示在 shelf 隱藏時崩潰

## 背景

v0.2.0 打包前的 release smoke test 發現一個 **Blocker**，不是 build/test 失敗：

- 在乾淨的首次啟動（沒有 `settings.json`、`SendToPromptShown=false`、沒有命令列參數）時，`PromptForSendToOnceAsync` 會呼叫：
  ```csharp
  System.Windows.MessageBox.Show(
      _shelfWindow?.IsVisible == true ? _shelfWindow : null,
      ...);
  ```
- 當 shelf 尚未顯示時，owner 是 `null`；WPF 的 `MessageBox.Show(Window owner, ...)` 會建立 `WindowInteropHelper(null)`，拋出 `ArgumentNullException`（HRESULT 0x80004003）。
- 實際 log：
  ```
  [ERROR] 啟動 FileBox；ArgumentNullException；HRESULT=0x80004003；
  System.ArgumentNullException.Throw | ... WindowInteropHelper..ctor |
  System.Windows.MessageBox.Show | FileBox.App+<PromptForSendToOnceAsync>...
  ```
- 同一個問題存在于已發佈的 v0.1.0；不是 v0.2.0 新引入。
- 這是 release blocker：首次使用者一開程式就看到「FileBox 無法啟動」。

## 任務

### B1：修正 null owner 的 MessageBox

- 檔案：`src/FileBox/App.xaml.cs:547-554`。
- 要求：
  - 當 `_shelfWindow` 不可見／為 null 時，使用**沒有 owner 的** `MessageBox.Show(string, string, button, image, defaultResult)` overload。
  - 當 shelf 可見時，才使用 `MessageBox.Show(Window owner, ...)`。
  - 不要為了避開崩潰而強制顯示 shelf；首次啟動仍應保持原本「不自動彈出」的行為。
  - 檢查同一個方法內其他 `MessageBox.Show` 呼叫，確保沒有同類 null owner 問題。
- 建議把這個分支抽成可測試的小方法／服務，例如：
  ```csharp
  internal static MessageBoxResult ShowSendToFirstRunPrompt(Window? owner)
  {
      // owner is null -> no-owner overload
      // owner != null -> owner overload
  }
  ```
  或注入 `ISendToPromptService`，讓 App 不直接依賴 MessageBox。

### 回歸測試

- 新增測試，至少涵蓋：
  1. shelf 隱藏／null owner 時，首次提示路徑不會拋 `ArgumentNullException`。
  2. shelf 可見時，仍使用 owner overload（或等價行為）。
  3. `SendToPromptShown=false`、`IsInstalled=false` 時會进入提示；`SendToPromptShown=true` 時不會重複提示。
- 測試不應真的卡在 modal MessageBox；可用注入的 prompt service／UI adapter，或可關閉的測試對話框。
- 新增測試要能抓到原本的 null-owner 回歸，不是 no-op。

### 驗證

- `dotnet build -c Debug` 0 warnings／0 errors。
- `dotnet test` 全部通過；既有 131 tests 不得退化。
- 以 production `FileBox.exe` 在可行範圍內做一次「沒有 settings.json／沒有參數」的啟動 smoke；若不能安全隔離使用者 `%APPDATA%`，如實標示未驗證，不要造假。
- 更新 `CODEX_REPORT.md`：新增 Blocker B1 章節、根因、修正、測試、未驗證。
- 回報：狀態、build/test 數量、修正檔案／行號、如何重現與驗證、給 DSH 第七輪複審的重點。

## 限制

- 不要修改 `REVIEW*.md`。
- 不要 commit／push／發佈。
- 不要恢復自動彈出、背景 polling。
- 不要擴大 v0.2.0 功能範圍；只修這個 release blocker 與其測試。
