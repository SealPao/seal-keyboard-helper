# 小包幫你查鍵盤 Seal Keyboard Helper

本工具是 Windows 本機維修診斷工具，用於協助工程師檢查鍵盤卡鍵與輸入異常。

## 隱私與安全聲明

小包幫你查鍵盤 Seal Keyboard Helper 僅記錄按鍵事件代碼，用於鍵盤卡鍵與輸入異常診斷；不記錄完整輸入文字、不讀取剪貼簿、不上傳資料。

- 不上傳任何資料
- 不隱藏執行，主視窗與 tray icon 會明確顯示
- 不重建使用者輸入句子
- 不讀取剪貼簿
- 不記錄密碼欄位內容
- 不做 stealth mode
- 不避開防毒
- 不偷偷開機啟動
- 所有報告都需使用者手動匯出
- 預設只保留最近 10 分鐘或最多 5000 筆事件
- 關閉程式後預設清空暫存

## 功能

- Windows low-level keyboard hook 監控 key_down / key_up
- 顯示目前按住中的按鍵
- 分辨 Left / Right Shift、Ctrl、Alt、Win
- 顯示 key code 與 scan code
- 長按、疑似卡鍵、高風險卡鍵偵測
- repeated key_down / rapid repeat 偵測
- chatter 抖動偵測
- 保守 ghost key 偵測
- intermittent failure suspected 記錄
- CSV / JSON / HTML 手動匯出
- 系統匣常駐與狀態提示

## 建置

```powershell
dotnet build .\SealKeyboardHelper.csproj -c Release
```

## 發佈單檔 EXE

```powershell
dotnet publish .\SealKeyboardHelper.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o .\publish
```

輸出檔案：

```text
.\publish\SealKeyboardHelper.exe
```

## 報告說明

報告會固定包含以下保守說明：

「本工具依 Windows 系統回報之鍵盤事件進行分析，結果適合作為鍵盤卡鍵與輸入異常之維修參考。」

「藍牙鍵盤、無線接收器、USB Hub、KVM、轉接器或驅動程式狀態，可能影響事件判定。」
