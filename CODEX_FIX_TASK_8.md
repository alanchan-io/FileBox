# Codex 修正任務 8：Collapsed 暫存架文字被裁切

## 背景

使用者回報：收合狀態的 FileBox 暫存架外觀錯誤。截圖顯示右側細長 pill 內：

- `FileBox` 文字被上下裁切；
- `拖入` 文字被裁切；
- 只剩中間的藍色 `1` 計數 badge 比較完整。

這是 **UI regression / layout bug**，不是使用者操作錯誤。請先看目前 XAML。

## 根因（已定位，請獨立確認）

`src/FileBox/Views/ShelfWindow.xaml`：

- root `<Grid Margin="12">` 對 collapsed 和 expanded 都加了 12 DIP margin。
- collapsed window 是 `44 x 104` DIP；扣掉左右／上下各 12 後，實際可用內容只有約 `20 x 80`。
- `CollapsedPanel` 固定 `Width="32"`，因此水平方向已經超出可用寬度；垂直方向也不足。
- collapsed 內容 Grid 使用 `RowDefinition Height="*" / Auto / *`；在約 80 DIP 高內，兩個 star row 各分到約 24–30 DIP，但旋轉後的 `FileBox` 文字需要約 40+ DIP 高，所以被裁切。
- `拖入` 同樣在 star row 內被裁切。

## 要求

### 修正 layout

- 讓 collapsed panel 的內容完整顯示，不被 window / parent 裁切。
- 優先保持 collapsed 外框尺寸 `44 x 104` DIP 不變，避免影響 placement 測試；若必須改尺寸，請同步更新 `ShelfPlacementCalculatorTests` 與 production 預期，並說明原因。
- 建議做法：
  1. root Grid 不再統一 `Margin="12"`；把 margin 移到 `ExpandedPanel`（保持 expanded 視覺不變）。
  2. `CollapsedPanel` 使用較小 margin（例如 2–4 DIP），讓 `Width="32"` 的 pill 有足夠空間。
  3. collapsed 內容 Grid 的 rows 改為 `Auto`（或等價），並置中；不要用會壓縮旋轉文字的 `*` rows。
  4. 必要時微調 `CollapsedHeight` 或 badge margin，但不要讓 pill 突然變得很大。
- 保持 expanded panel 的現有 layout、shadow、corner radius 與內容寬度不變。
- 不要改動 collapsed 的互動（點擊展開、hover、tooltip）。

### 回歸測試

- 新增 WPF/UI-level 測試，讓 collapsed shelf 實際 layout，斷言：
  - `CollapsedTitle` / `CollapsedHint` 的實際高度至少等於其未受限制的 desired height（或等價的「沒有被裁切」檢查）。
  - `CollapsedPanel` 的實際寬高足以容納 `Width=32` 的 pill。
  - collapsed 與 expanded 切換後，兩者都正常。
- 測試要能在舊 layout 下失敗，不是 no-op。
- 既有 UI smoke、placement、production 125% 測試不得退化。

### 版本與文件

- 這是 bug fix：版本 bump 到 `0.2.1`（`Version=0.2.1`、`FileVersion=0.2.1.0`、`AssemblyVersion=0.2.1.0`）。
- 更新 `CHANGELOG.md` v0.2.1 段落（修正 collapsed 文字裁切）。
- 更新 `CODEX_REPORT.md`。

## 驗證

1. `dotnet build -c Debug` 0 warnings／0 errors。
2. `dotnet test` 全部通過；既有 140 tests 不得退化。
3. 以 review build 實際啟動，collapsed 狀態下 `FileBox`、`拖入`、計數 badge 都完整可見。
4. 回報：狀態、build/test 數量、修正檔案／行號、測試如何抓到舊 layout、實際 collapsed 尺寸、給 DSH 第十輪複審的重點。

## 限制

- 不要修改 `REVIEW*.md`。
- 不要 commit／push／發佈。
- 不要擴大功能範圍；不要改 expanded 的產品行為。
- 不要為了 layout 測試而 hardcode 只適用單一 DPI 的 pixel 值。
