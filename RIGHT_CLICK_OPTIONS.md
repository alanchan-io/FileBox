# FileBox 右鍵加入暫存架：方案與成本

- 日期：2026年12月5日
- 前提：以現有 FileBox MVP 為基礎，Windows 10/11 x64，一位熟悉 Windows／COM 的開發者。
- 貨幣：HKD，粗略估算；假設 HKD 2,500–4,500／人日。
- 未包含：程式碼簽章證書年費、長期維護、ARM64 額外建置（除非另有註明）。

## 0. 共同基礎（所有方案都要做）

- 移除「選取後自動彈出」行為。
- 新增命令列入口：`FileBox.exe --add <path...>` 或 `--manifest <json>`。
- 單一實例轉發：FileBox 已執行時，把新路徑加入現有架子並顯示。
- 保留熱鍵與托盤作為替代入口。
- 估計：**1–1.5 人日**（HKD 2,500–6,750）。

## 1. 方案總表

| 方案 | 右鍵位置 | 多選 | Shell 整合增量 | 含共同基礎總計 | 粗略外包成本（HKD） | 難度／風險 |
|---|---|---|---|---|---|---|
| A. SendTo 捷徑 | 右鍵 → 傳送到 → FileBox | 可以（命令列參數） | 0.5–1 日 | 1.5–2.5 日 | 4,000–11,000 | 低 |
| B. 註冊式 verb（簡單） | 右鍵頂層；Win11 可能在「顯示更多選項」 | 需測試 `MultiSelectModel`；有命令列長度限制 | 1.5–3 日 | 2.5–4.5 日 | 6,000–20,000 | 中低 |
| C. Out-of-proc COM `IExecuteCommand` + `DelegateExecute` | 右鍵頂層（傳統選單） | 可以（`IObjectWithSelection`） | 4–7 日 | 5–8.5 日 | 13,000–38,000 | 中 |
| D. 傳統 `IContextMenu` Shell extension | 右鍵頂層；Win11 在「顯示更多選項」 | 可以 | 5–8 日 | 6–9.5 日 | 15,000–43,000（開發）；30,000–70,000（含交付） | 中高；Explorer 崩潰風險 |
| E. Win11 `IExplorerCommand` Shell extension | 右鍵頂層（新式選單） | 可以 | 8–15 日 | 9–16.5 日 | 23,000–75,000（開發）；45,000–110,000+（含交付） | 高 |
| F. 其他：托盤／熱鍵／剪貼簿／拖到邊緣 | 不是右鍵 | 可以 | 0.5–1 日 | 1.5–2.5 日 | 4,000–11,000 | 低 |

> 「含交付」包括安裝程式、解除安裝、簽章流程、Windows 10/11 實測與基本文件；仍可能因簽章憑證、企業環境或 ARM64 而增加。

## 2. 各方案說明

### A. SendTo 捷徑（最推薦的第一步）

做法：

- 在 `%APPDATA%\Microsoft\Windows\SendTo` 建立 `FileBox.lnk`，指向 `FileBox.exe --add`。
- 使用者在檔案總管選取多個項目 → 右鍵 → 傳送到 → FileBox。
- Windows 會把選取路徑作為命令列參數傳給 FileBox；FileBox 加入架子並顯示。

優點：

- 不需要 Shell extension、COM 註冊或管理員權限。
- 安裝／解除安裝最簡單，穩定。
- 多選可用；命令列長度對一般使用足夠。
- 開發與維護成本最低。

缺點：

- 多一層「傳送到」子選單，不是右鍵第一層。
- 大量選取可能受命令列長度限制；可用暫存 manifest 檔緩解。
- 部分使用者不知道「傳送到」在哪裡。

成本：總計 1.5–2.5 人日，HKD 4,000–11,000。

### B. 註冊式 verb（簡單命令列）

做法：

- 在 `HKCU\Software\Classes\*\shell\FileBox` 與 `Directory\shell\FileBox` 註冊命令。
- 用 `MultiSelectModel=Player` 或等價設定處理多選；命令列傳入路徑。
- 可直接出現在右鍵第一層（傳統選單）。

優點：

- 比 Shell extension 簡單；不需要 in-proc DLL。
- 安裝可寫 HKCU，不需要管理員。
- 成本中等。

缺點：

- Windows 11 可能仍收在「顯示更多選項」。
- 多選傳遞、引號、Unicode、命令列長度要仔細測試。
- 若用 `%1` 逐檔呼叫，會啟動多次；需要 `--add` 的批次／單一實例合併。
- 註冊表清理與版本升級要處理。

成本：總計 2.5–4.5 人日，HKD 6,000–20,000。

### C. Out-of-proc COM `IExecuteCommand` + `DelegateExecute`

做法：

- 註冊右鍵 verb，使用 `DelegateExecute` 指向 FileBox 的 COM class。
- FileBox 以 out-of-proc COM server 實作 `IExecuteCommand` 與 `IObjectWithSelection`，取得 `IShellItemArray`。
- 將選取路徑加入架子，或寫入 manifest 後喚醒既有實例。

優點：

- 可直接在右鍵第一層（傳統選單）。
- 多選可靠，不需要 in-proc DLL，不會把 .NET runtime 載入 Explorer。
- 比完整 Shell extension 安全。

缺點：

- COM 註冊、local server 生命週期、權限與安裝／卸載較複雜。
- Windows 11 新式右鍵選單仍可能要另做 `IExplorerCommand` 才會出現在第一層。
- 需要處理 COM 安全與程序啟動延遲。

成本：總計 5–8.5 人日，HKD 13,000–38,000。

### D. 傳統 `IContextMenu` Shell extension

做法：

- 以 C++（建議）或 Rust 寫 in-proc COM DLL。
- 實作 `IShellExtInit` + `IContextMenu`，註冊到 `*\shellex\ContextMenuHandlers` 與 `Directory\shellex\ContextMenuHandlers`。
- 從 `IDataObject` 的 `CF_HDROP` 取得多選路徑。

優點：

- 成熟 API，直接出現在傳統右鍵第一層。
- 多選支援完整。
- Windows 10 體驗好。

缺點：

- Windows 11 預設收在「顯示更多選項」，除非另做新式選單整合。
- in-proc DLL 在 Explorer 內執行；寫錯可能令 Explorer 崩潰。
- 需要 COM 註冊、位元數（x64／ARM64）、簽章、安裝／卸載。
- 不建議用 .NET 寫 in-proc shell extension（runtime 載入與版本衝突風險）。

成本：開發 6–9.5 人日；含交付約 30,000–70,000 HKD。

### E. Windows 11 `IExplorerCommand` Shell extension

做法：

- 以 C++／Rust 寫 in-proc COM DLL，實作 `IExplorerCommand`。
- 以 MSIX sparse package 或正確的 `ExplorerCommandHandler` 註冊，讓它出現在 Windows 11 新式右鍵選單。
- 用 `IShellItemArray` 取得多選；把路徑交給 FileBox。

優點：

- 最貼近使用者期望：右鍵第一層、Win11 新式選單。
- 多選與圖示／標題可完整控制。
- 商業產品的完成度最高。

缺點：

- 成本與風險最高；Windows 11 的註冊模型、MSIX、簽章與 Explorer 相容性都要處理。
- in-proc DLL 崩潰風險；需要嚴格測試。
- 需要 x64／ARM64 建置、安裝程式、解除安裝與長期維護。
- Windows 更新可能改變選單行為。

成本：開發 9–16.5 人日；含交付約 45,000–110,000+ HKD。

### F. 其他替代方案

- 托盤選單「加入剪貼簿中的檔案」：0.5–1 日。
- 全域熱鍵「把目前 Explorer 選取加入架子」：0.5–1 日（現有 selection service 可重用）。
- 把檔案拖到螢幕邊緣的熱區：0.5–1 日。
- 監聽 Ctrl+C 的 `CF_HDROP`：0.5–1 日。

这些不是右鍵方案，但可作為低成本替代或補充。

## 3. 隱藏成本

- 程式碼簽章憑證：OV 約 HKD 3,000–8,000／年；EV 約 HKD 8,000–15,000／年（粗略）。
- 安裝程式／解除安裝：2–4 人日。
- Windows 10／11 實機測試：1–3 人日。
- ARM64 建置與測試：+1–3 人日。
- 每年 Windows 改版維護：1–3 人日。
- Shell extension 的防毒／SmartScreen 誤報與使用者支援：比 SendTo 高。

## 4. 建議

1. **下一步先做 A（SendTo）+ 共同基礎**：1.5–2.5 人日，成本最低、風險最低，已能滿足「選取後右鍵加入暫存架」。
2. 如果使用者覺得「傳送到」太深，再做 **C（out-of-proc COM）**：5–8.5 人日，直接右鍵第一層，且不需要 in-proc DLL。
3. 只有當產品驗證成功、要商業化，才做 **E（IExplorerCommand）**：3–5 週含交付，換取 Win11 新式選單的完整體驗。
4. **不建議**用 .NET 寫 in-proc shell extension；若要做 D／E，請用 C++ 或 Rust。
5. 不論選哪個方案，都保留熱鍵與托盤作為備用入口。

## 5. 快速決策

- 只想盡快可用、成本最低：**A**。
- 要右鍵第一層、但不想 in-proc DLL：**C**。
- 要 Windows 11 新式右鍵選單、可接受較高成本：**E**。
- Windows 10 為主、可接受「顯示更多選項」：**D**。
