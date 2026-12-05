# Copilot 打包與發佈任務：FileBox v0.1.0

## 角色

你是負責打包與 GitHub 發佈的代理（Copilot）。你不改產品程式碼；只負責建置、測試、封存、建立 repo、發佈與驗證。

## 已由使用者確認的決策

- 發佈時機：**現在發佈 v0.1.0**（MVP + 功能 A）。
- GitHub repo：`alanchan20121201-prog/FileBox`。
- 可見性：**Public**。
- 版本：`0.1.0`；tag：`v0.1.0`。
- 目前 repo 尚未建立；`gh` 已登入 `alanchan20121201-prog`。

## 工作目錄

`C:\Users\alanc\Desktop\FileBox`

## 必讀

1. `VERSIONING.md`
2. `RELEASE_PROCESS.md`
3. `CHANGELOG.md`
4. `REVIEW_5.md`（DSH 最新審查：PASS）
5. `CODEX_REPORT.md`
6. `COPILOT_RELEASE_TASK.md`（一般規則）

## 前置檢查

1. `dotnet --version` 可用。
2. `gh auth status` 顯示 `alanchan20121201-prog`。
3. `artifacts/releases/v0.1.0/` **不存在**；若存在，立即停止，不要覆寫。
4. tag `v0.1.0` 不存在；若存在，立即停止。
5. repo `alanchan20121201-prog/FileBox` 不存在；若已存在，停止並回報，不要覆寫或強推。
6. `src/FileBox/FileBox.csproj` 已有 `<Version>0.1.0</Version>`、`<FileVersion>0.1.0.0</FileVersion>`、`<AssemblyVersion>0.1.0.0</AssemblyVersion>`；`CHANGELOG.md` 已有 v0.1.0 段落。若沒有，停止並回報，不要自行改產品邏輯。

## 任務

### 1. Build 與 test

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release
```

- 必須 0 warnings／0 errors；測試全通過。若失敗：停止，回報完整錯誤，不要 hotfix。

### 2. Publish

```powershell
dotnet publish src/FileBox/FileBox.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o "artifacts/publish/v0.1.0"
```

- 確認 `artifacts/publish/v0.1.0/FileBox.exe` 存在。
- 啟動一次確認可執行；若無法啟動，停止並回報。

### 3. 封存（不得刪除舊版本）

```powershell
$archive = "artifacts/releases/v0.1.0"
if (Test-Path $archive) { throw "版本 v0.1.0 已存在，停止，不得覆寫。" }
New-Item -ItemType Directory -Path $archive | Out-Null
Copy-Item "artifacts/publish/v0.1.0/FileBox.exe" "$archive/FileBox-v0.1.0-win-x64.exe"
Get-FileHash "$archive/FileBox-v0.1.0-win-x64.exe" -Algorithm SHA256 |
  ForEach-Object { "$($_.Hash)  FileBox-v0.1.0-win-x64.exe" } |
  Set-Content "$archive/FileBox-v0.1.0-win-x64.exe.sha256"
```

- 不要刪除、覆寫、清理 `artifacts/releases/` 內任何舊版本。
- 不要執行 `Remove-Item artifacts/releases`、`rm -rf artifacts/releases` 或等價操作。

### 4. Release notes

建立 `artifacts/releases/v0.1.0/release-notes.md`，內容取自 `CHANGELOG.md` 的 v0.1.0 段落，至少包含：

- 新功能
- 修正
- 已知限制
- SHA256 驗證方式

### 5. Git repo 與首次 push

```powershell
git init -b main
git add .
git commit -m "Release v0.1.0"
gh repo create alanchan20121201-prog/FileBox --public --source . --remote origin --push
git tag v0.1.0
git push origin v0.1.0
```

- 若 `git commit` 因 user.name／user.email 未設定而失敗：停止並回報，不要用假身份。
- 若 `gh repo create` 失敗：停止並回報，不要改為 private 或建立第二個 repo。
- 不要 force-push。

### 6. GitHub Release

```powershell
gh release create v0.1.0 `
  "artifacts/releases/v0.1.0/FileBox-v0.1.0-win-x64.exe" `
  "artifacts/releases/v0.1.0/FileBox-v0.1.0-win-x64.exe.sha256" `
  --title "FileBox v0.1.0" `
  --notes-file "artifacts/releases/v0.1.0/release-notes.md"
```

- 不要使用 `--clobber`。
- 若 tag 或 Release 已存在：停止，不要覆寫。

### 7. 驗證

```powershell
gh release view v0.1.0 --json tagName,name,assets,url
```

確認：

- tag 是 `v0.1.0`。
- assets 包含 EXE 與 `.sha256`。
- release URL 可用。
- `artifacts/releases/` 內沒有舊版本被刪除（本版本是第一個，應只有 v0.1.0）。
- 下載 asset 的 SHA256 與本機檔一致（可用 `gh release download` 到臨時目錄驗證）。

## 硬性限制

- 不得修改 `src/` 的產品邏輯。
- 只可更新版本 metadata、`CHANGELOG.md`、release notes；本任務已準備好，請勿大改。
- 不得刪除、覆寫任何舊版本 EXE、tag 或 Release。
- 不得 force-push。
- 不得把 secrets、憑證、個資放進 repo 或 Release。
- 不得把未經 DSH 審查乾淨的版本發佈；本版本 `REVIEW_5.md` 為 PASS。

## 回報格式

- 狀態：完成／部分完成／受阻。
- 版本與 tag。
- build／test 結果（測試數）。
- EXE 路徑、大小、SHA256。
- GitHub repo URL。
- GitHub Release URL。
- `artifacts/releases/` 內的版本清單。
- 下載驗證結果。
- 任何偏差或限制。
