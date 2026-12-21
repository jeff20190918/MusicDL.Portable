# MusicDL Portable

[繁體中文](#繁體中文) · [English](#english)

## 繁體中文

MusicDL Portable 是 Windows x64 音樂搜尋與音訊管理桌面程式。使用 C# WinForms 介面及 Python [musicdl](https://github.com/CharlesPikachu/musicdl) 引擎。本專案與 musicdl 作者及各音樂平台無從屬關係。

### 功能

- 搜尋歌曲或歌單，選擇來源並管理下載佇列。
- 播放音訊，支援暫停、繼續及音量控制。
- 掃描本機資料夾及子目錄，分析響度並批次調整音訊。
- 支援 11 種介面語言，設定會儲存在程式旁。

### 下載與更新

免安裝包發布後，可從 [GitHub Releases](https://github.com/jeff20190918/MusicDL.Portable/releases) 下載。程式預設使用此儲存庫檢查正式版本。發現新版時可選擇儲存 ZIP，下載時會顯示進度並檢查檔案大小及 GitHub 提供的 SHA-256。下載後請解壓至新的資料夾並執行。更新前請保留原資料夾及設定備份。

### 建置與使用

需要 Windows x64、.NET 10 SDK 及 Python 3.13（含 `py` 啟動器），並可連線下載相依套件。在 PowerShell 中執行

```powershell
.\build-portable.ps1
```

建置完成後，執行 `dist\MusicDL.Portable\MusicDL Portable.exe`。移動時請保留整個發佈資料夾。部分來源可能因服務變更、地區或授權限制而無法使用。請僅處理你有權使用的音訊，並遵守平台條款及所在地法律。

### 授權

本專案自行撰寫的程式碼與文件採 [PolyForm Noncommercial 1.0.0](LICENSE)，限制商業用途。第三方元件各依其授權條款使用，請閱讀 [第三方聲明](THIRD-PARTY-NOTICES.md) 及 `engine/licenses`。建置會下載含各自授權條款的相依套件。散布執行檔前請核對實際套件版本、對應原始碼及授權義務。

---

## English

MusicDL Portable is a Windows x64 desktop app for music search and audio management. It uses a C# WinForms interface and the Python [musicdl](https://github.com/CharlesPikachu/musicdl) engine. This project is independent of the musicdl author and music platforms.

### Features

- Search for songs or playlists, select sources, and manage the download queue.
- Play audio with pause, resume, and volume controls.
- Scan local folders and subfolders, analyze loudness, and adjust audio in batches.
- Choose from 11 interface languages. Settings are saved next to the app.

### Downloads and updates

When a portable package is published, download it from [GitHub Releases](https://github.com/jeff20190918/MusicDL.Portable/releases). The app checks this repository for stable releases by default. When a newer version is available, you can save the ZIP with download progress and cancellation. The app checks its size and the SHA-256 digest when supplied by GitHub. Extract the new version to a separate folder and run it. Keep a backup of your previous folder and settings.

### Build and run

Install Windows x64, the .NET 10 SDK, and Python 3.13 with the `py` launcher. Internet access is required to download dependencies. Run in PowerShell

```powershell
.\build-portable.ps1
```

Run `dist\MusicDL.Portable\MusicDL Portable.exe` after building. Keep the entire published folder together when moving it. Sources may be unavailable due to service changes, regional restrictions, or licensing. Only process audio you have rights to use and follow applicable platform terms and laws.

### License

Project-authored code and documentation use [PolyForm Noncommercial 1.0.0](LICENSE), which restricts commercial use. Third-party components retain their respective licenses. See [Third-party notices](THIRD-PARTY-NOTICES.md) and `engine/licenses`. The build downloads dependencies under their own terms. Before distributing binaries, review the actual dependency versions, corresponding source, and license obligations.
