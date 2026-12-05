# FileBox 第十輪審查報告

- 審查者：DSH
- 日期：2026-12-05
- 審查版本／commit：工作目錄（`C:\Users\alanc\Desktop\FileBox`，非 Git repository）；版本 metadata 為 `0.2.1`
- 結論：**PASS**

## 建置與測試

- build：`dotnet build -c Debug` 成功，0 warnings、0 errors。
- test：`dotnet test` 共 142 tests、142 passed、0 failed、0 skipped。
- 既有 140 tests 全部保留；production `--add`、`--manifest`、125% PMv2、v0.2.0 S1／S3、功能 A、copy/move、drag data、SendTo、單一實例回歸仍通過。
- 版本 metadata：`Version=0.2.1`、`FileVersion=0.2.1.0`、`AssemblyVersion=0.2.1.0`；`ProductVersionTests` 通過。
- `CHANGELOG.md` 有 v0.2.1 修正段落；沒有擴大功能，沒有恢復自動 peek／背景 polling。

## Collapsed layout 驗證

### XAML 與尺寸

- Root Grid 已移除統一 margin（`ShelfWindow.xaml:71`）。
- `CollapsedPanel`：
  - `Width=32`、`Margin=6,4`、`VerticalAlignment=Stretch`（`:72-76`）。
  - 外框仍為 `44×104` DIP；可見 pill 為 32 DIP 寬，實際 panel 高度 96 DIP。
- `CollapsedContentGrid` 使用三個 `Auto` rows，垂直置中（`:89-95`）；不再用 star rows 壓縮旋轉文字。
- `ExpandedPanel` 保留 `Margin=12`（`:136-142`）；`DropOverlay` 也保留 `Margin=12`（`:541-548`）。
- Collapsed 內容自然高度：title `38.29` + badge row `32` + hint `20` = `90.29` DIP；panel 內部可用高度 94 DIP（96 減 border），足夠。
- Collapsed window 仍為 `44×104` DIP；125% physical HWND 為 `55×130`。

### WPF 實尺寸 test

`CollapsedShelf_RotatedTextAndBadgeFitWithinWindow` 為真正 `ShelfWindow` 的 WPF layout test，不是 no-op；輸出：

```text
collapsed: window=44x104; panel=32x96;
title=38.29/38.29; badge=32; hint=20/20;
hwnd=55x130; dpi=120
```

- 若 root margin 仍是舊的 12 DIP，panel 只剩約 80 DIP，`AssertCollapsedContentFits` 的 `naturalTitle + badge + naturalHint` 需求約 90.29 DIP 會失敗；可抓到舊裁切。
- `title transformed/natural` 與 `hint transformed/natural` 相等，沒有被裁切。
- 測試也執行 collapsed → expanded → collapsed；第二次 collapsed 仍通過。

### Production review EXE smoke

- `artifacts/publish/v0.2.1-review/FileBox.exe` 存在：
  - FileVersion `0.2.1.0`
  - ProductVersion `0.2.1+1b39098f2bafa5cd1cd06578b93088b6c61c4105`
  - Size `77,750,733` bytes
  - SHA256 `60374587984A72B104E9FDE073BC41CDBD7D59EB9CCB455FEF6210B8580B95C6`
  - 不是正式 release artifact。
- 本輪以該 review EXE `--add DESIGN.md README.md` 實際啟動：
  - expanded physical HWND：`1407,362,1910,837`（503×475）。
  - collapsed physical HWND：`1855,535,1910,665`（55×130）。
- UIA collapsed bounds：
  - `FileBox`：`1874,544,17×47`，完整在 window 內。
  - badge 文字 `2`：`1878,603,9×17`，完整。
  - `拖入`：`1875,631,15×25`，完整。
- UIA 在 collapsed 樹只看到 title、badge 數字與 hint；沒有截斷，也沒有零尺寸。
- Expanded UIA 仍看到 `FileBox 暫存架`、`收起暫存架`、清單與結果區；沒有看到 expanded 寬度退化（實際 503 physical）。

## 發現

**無 Blocker、Major、Minor 或 Nit code findings。**

- Collapsed panel 實際為 32×96 DIP，三 Auto rows，title／badge／hint 都在 panel 內。
- Collapsed window 仍為 44×104 DIP；125% 為 55×130 physical。
- 舊的 80 DIP panel 裁切會被 WPF natural-size assertion 抓到。
- Expanded panel／DropOverlay 的 12 DIP margin 保留；expanded actual UIA 未見退化。
- 142/142 tests pass；production `--add`／`--manifest`／125% 與 v0.2.0 功能未退化；版本 0.2.1 正確。

## 已驗證通過項目

- build 0 warnings／0 errors；test 142/142。
- Collapsed `32×96` panel、三 Auto rows、`FileBox`／badge／`拖入` 完整可見。
- Collapsed `44×104` DIP、125% `55×130` physical。
- Old 80 DIP panel regression test 有效。
- Expanded panel、DropOverlay margin 12 與 expanded UIA 未退化。
- production `--add`、`--manifest`、125% DPI、S1／S3、功能 A、copy/move、drag data、SendTo、單一實例。
- 版本 metadata、CHANGELOG、README 如實；沒有功能擴大／自動 peek 回歸。

## 未驗證／無法驗證

- **DropOverlay 的實際拖入視覺**：XAML margin 12 已檢查，但本輪沒有真的拖入檔案做 overlay screenshot；屬 GUI 驗證缺口。
- **真正 WPF `MessageBox` modal／owner 視覺行為**：automated tests 使用 fake API；沒有真的開啟 modal。
- **乾淨 profile 的 production 無參數首次啟動 smoke**：current-profile process 保持執行；無法安全隔離真實 `%APPDATA%` 的 clean profile，仍如實標示未驗證。
- **100%／150%／200% 與實體多螢幕 production HWND、真實 Explorer SendTo GUI、完整拖放／熱鍵／托盤／設定 GUI、CPU／記憶體／啟動時間 NFR**：未驗證。
- **S1 真實選單、S3 真正 `explorer.exe` 開啟結果**：GUI／profile 驗證缺口。

## 建議下一步

1. v0.2.1 沒有阻擋性的 code finding；可進入打包。
2. 若有人力，補一次 DropOverlay 實際拖入 screenshot 與 clean-profile 無參數首次啟動 smoke；這是視覺／profile 證據，不是目前 code defect。
3. 保留 100%／150%／200%／多螢幕、真實 SendTo、S1／S3 GUI 的未驗證標示。
