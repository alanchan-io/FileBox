# FileBox 版本規則

## 1. 格式

`MAJOR.MINOR.PATCH`，每個數字 0–9；每到 10 就進一位。

- 第一個打包版本：`0.1.0`（建議；包含 MVP + 功能 A）。
- 新增功能：`MINOR + 1`，`PATCH = 0`。
- 修正問題：`PATCH + 1`。
- `PATCH` 到 10：`MINOR + 1`，`PATCH = 0`。
- `MINOR` 到 10：`MAJOR + 1`，`MINOR = 0`，`PATCH = 0`。

這是使用者指定的十進位進位規則，不是嚴格 SemVer；版本只用來表示先後與變更類型。

## 2. 例子

| 目前版本 | 變更 | 新版本 |
|---|---|---|
| 0.1.0 | 第一個打包版本 | 0.1.0 |
| 0.1.0 | 新增功能 | 0.2.0 |
| 0.2.0 | 修正一個問題 | 0.2.1 |
| 0.2.1 | 再修正 | 0.2.2 |
| … | … | … |
| 0.2.9 | 再修正（PATCH 進位） | 0.3.0 |
| 0.9.0 | 新增功能（MINOR 進位） | 1.0.0 |
| 1.0.0 | 修正 | 1.0.1 |

## 3. 什麼算「新增功能」？

- 新增使用者可見的能力或入口。
- 例如：右鍵 SendTo、最近目的地、虛擬檔案拖出、多語系。
- 純內部重構、測試、文件，不算功能；如果同時有修正，按修正處理。

## 4. 什麼算「修正問題」？

- 修 bug、錯誤訊息、效能、無障礙、安全、文件錯誤。
- 不改變產品行為的小改動。
- 若同一個版本同時有功能和修正，按「功能」進位（MINOR + 1），因為功能變更較大。

## 5. 版本要改哪裏？

至少更新：

- `src/FileBox/FileBox.csproj` 的 `<Version>`、`<FileVersion>`、`<AssemblyVersion>`。
- 若有 `Directory.Build.props`，以它為單一來源。
- `CHANGELOG.md` 新增該版本段落。
- GitHub Release tag：`vX.Y.Z`。

建議建立 `tools/bump-version.ps1`：

```powershell
param(
    [Parameter(Mandatory=$true)]
    [ValidateSet("feature","fix")]
    [string]$Kind
)
# 讀取目前版本、按規則進位、更新 csproj / Directory.Build.props
# 輸出 new version 與 tag
```

在第一次打包前由 Codex 或 Copilot 建立；之後每次發佈都先跑這個腳本，不要手動亂改。

## 6. 規則

- 同一個版本號不得重複使用。
- 已發佈的 GitHub Release 不得刪除或覆寫；只新增新版本。
- 舊版本的 EXE 要保留在 `artifacts/releases/vX.Y.Z/`。
- 版本號必須與 GitHub tag、Release 標題、EXE 檔名一致。
- 如果 build 失敗，不要 bump 版本；修正後再 bump。
