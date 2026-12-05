# Copilot 打包與發佈任務：FileBox v0.2.1

## 角色

你是負責打包與 GitHub 發佈的代理（Copilot）。你不改產品程式碼；只負責建置、測試、封存、發佈與驗證。

## 已由使用者確認的決策

- 版本：`0.2.1`；tag：`v0.2.1`。
- Repo 已存在：`alanchan20121201-prog/FileBox`（Public）。
- 這次只新增 v0.2.1，不刪除、不覆寫 v0.1.0／v0.2.0 的 Release、tag、EXE。
- 內容：collapsed 暫存架文字被裁切的 layout 修正。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

1. `VERSIONING.md`
2. `RELEASE_PROCESS.md`
3. `CHANGELOG.md`
4. `REVIEW_10.md`（DSH 最新審查：PASS）
5. `CODEX_REPORT.md`
6. `COPILOT_RELEASE_TASK.md`

## 前置檢查

1. `gh auth status` 顯示 `alanchan20121201-prog`。
2. repo `alanchan20121201-prog/FileBox` 存在且 Public。
3. `artifacts/releases/v0.2.1/` **不存在**；若存在，立即停止，不要覆寫。
4. tag `v0.2.1` 不存在；Release `v0.2.1` 不存在；若存在，立即停止。
5. `src/FileBox/FileBox.csproj` 為 `<Version>0.2.1</Version>`、`<FileVersion>0.2.1.0</FileVersion>`、`<AssemblyVersion>0.2.1.0</AssemblyVersion>`；`CHANGELOG.md` 有 v0.2.1 段落。
6. `REVIEW_10.md` 結論為 `PASS`；若有 `CHANGES REQUIRED` 或 Blocker／Major，停止。
7. 執行 build／test 前確認沒有既有 `FileBox` process；production tests 會偵測既有 instance 並清楚失敗。不要殺使用者正在執行的 FileBox。

## 任務

### 1. Build 與 test

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release
```

- 必須 0 warnings／0 errors；完整 suite 應為 142/142。若失敗：停止，回報完整錯誤，不要 hotfix。

### 2. Publish

```powershell
dotnet publish src/FileBox/FileBox.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o "artifacts/publish/v0.2.1"
```

- 確認 `artifacts/publish/v0.2.1/FileBox.exe` 存在。
- 做 `--add` smoke：以 `--add <temp file>` 啟動，UIA 找到 `AutomationId=FileBoxShelfWindow`，程序保持運行。
- 做 collapsed visual smoke：
  1. 在 shelf 展開後，用 UIA 找到「收起暫存架」並 invoke。
  2. 量 collapsed window（預期 125% 下約 `55×130` physical）。
  3. 確認 `FileBox` title、count badge、`拖入` hint 的 UIA bounds 都非零、完整落在 window 內，沒有裁切。
  4. 正常停止程序。
- 做無參數首次啟動 smoke（避免 B1 回歸）：
  1. 備份 `%APPDATA%\FileBox\settings.json`（若存在）。
  2. 啟動 published EXE，不帶參數。
  3. 若有 SendTo 首次提示，使用 UIA／Win32 選擇「否」，不要安裝 SendTo。
  4. 確認沒有「FileBox 無法啟動」fatal dialog、程序保持運行；停止程序。
  5. 還原備份；若原本不存在，移除測試產生的 settings.json。
  - 若無法安全隔離／還原，跳過並如實標示「未驗證」，不要造假。

### 3. 封存（不得刪除舊版本）

```powershell
$archive = "artifacts/releases/v0.2.1"
if (Test-Path $archive) { throw "版本 v0.2.1 已存在，停止，不得覆寫。" }
New-Item -ItemType Directory -Path $archive | Out-Null
Copy-Item "artifacts/publish/v0.2.1/FileBox.exe" "$archive/FileBox-v0.2.1-win-x64.exe"
Get-FileHash "$archive/FileBox-v0.2.1-win-x64.exe" -Algorithm SHA256 |
  ForEach-Object { "$($_.Hash)  FileBox-v0.2.1-win-x64.exe" } |
  Set-Content "$archive/FileBox-v0.2.1-win-x64.exe.sha256"
```

- 不要刪除、覆寫、清理 `artifacts/releases/` 內任何舊版本。
- 不要執行 `Remove-Item artifacts/releases`、`rm -rf artifacts/releases` 或等價操作。

### 4. Release notes

建立 `artifacts/releases/v0.2.1/release-notes.md`，內容取自 `CHANGELOG.md` v0.2.1 段落，至少包含：

- 修正（collapsed `FileBox`／`拖入` 文字裁切）
- 已知限制
- SHA256 驗證方式

### 5. Git commit、push、tag

```powershell
git add .
git commit -m "Release v0.2.1"
git push origin main
git tag v0.2.1
git push origin v0.2.1
```

- 不要 force-push。
- 不要刪除或移動 `v0.1.0`／`v0.2.0` tag。
- 若 tag 已存在：停止，不要覆寫。
- 若 `git commit` 因身份未設定失敗：停止並回報。

### 6. GitHub Release

```powershell
gh release create v0.2.1 `
  "artifacts/releases/v0.2.1/FileBox-v0.2.1-win-x64.exe" `
  "artifacts/releases/v0.2.1/FileBox-v0.2.1-win-x64.exe.sha256" `
  --title "FileBox v0.2.1" `
  --notes-file "artifacts/releases/v0.2.1/release-notes.md"
```

- 不要使用 `--clobber`。
- 若 Release 已存在：停止，不要覆寫。

### 7. 驗證

```powershell
gh release view v0.2.1 --json tagName,name,assets,url
gh release view v0.2.0 --json tagName,name,assets,url
gh release view v0.1.0 --json tagName,name,assets,url
```

確認：

- v0.2.1 tag 正確，assets 包含 EXE 與 `.sha256`。
- v0.2.0、v0.1.0 Release 與 assets 仍然存在。
- `artifacts/releases/` 同時有 v0.1.0、v0.2.0、v0.2.1，舊版檔案未被刪除。
- 下載 v0.2.1 asset 到臨時目錄，重新計算 SHA256，與本機檔一致。
- 下載的 EXE 可啟動（UIA 找到 `FileBoxShelfWindow`）。

## 硬性限制

- 不得修改 `src/` 的產品邏輯。
- 只可更新版本 metadata、`CHANGELOG.md`、release notes；本任務已準備好，請勿大改。
- 不得刪除、覆寫任何舊版本 EXE、tag 或 Release。
- 不得 force-push。
- 不得把 secrets、憑證、個資放進 repo 或 Release。
- 不得把未經 DSH 審查乾淨的版本發佈。

## 回報格式

- 狀態：完成／部分完成／受阻。
- 版本與 tag、commit。
- build／test 結果（測試數）。
- EXE 路徑、大小、SHA256。
- GitHub Release URL。
- `artifacts/releases/` 內的版本清單。
- v0.1.0／v0.2.0 是否完整保留。
- collapsed visual smoke 與下載驗證結果。
- 任何偏差或限制。
