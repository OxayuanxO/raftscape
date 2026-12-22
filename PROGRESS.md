# 汪洋木筏 進度（2026-12-23）

## 階段
六個階段都完成，最終版在 `Build/OceanRaft/` 與 `Build/OceanRaft.zip`，已用 exe 驗收（包含真實速度的 24 分鐘一天，計畫 `x_day24`）。README 的 FPS 表是這一版的實測值，改畫質設定後要重測 `x_bench` 與 `x_bench2`。

沒有測過：RTX 3060／4070、1440p、沒有安裝 Unity 的電腦、用耳朵聽聲音（只檢查過混音數值）。沒有做：光線追蹤反射、IL2CPP。

## 陰雨天的光（容易改壞，先讀這段）
- 所有陰雨天的調整都在 `SkyDriver.Apply`，由 `veil`（陰沉程度）與 `high`（太陽高度）控制。
- 大氣三色密度趨於一致：否則厚雲會被藍天照亮，海面變成藏青色。
- `multiScattering` 提到 1：否則太陽低於 30 度時，海面用的反射貼圖會變黑。
- 天空亮度只認燈光的 color × intensity，不認 `lightDimmer`。
- 雨絲與雨幕的亮度由 `SkyDriver.RainLight` 決定，跟著雲下的天光走。
- 海面是獨立的光照層（LightLayer1），火把的漫射光不會照到它。

## 海面反光閃爍（HDRP 17.7 的問題，已避開，不要改回去）
- 現象：打包後，畫反射用天空的那次繪製會隨機拿到好幾秒前的常數（共用參數與單次繪製參數都會），海面單格閃亮或變暗。每次啟動不一定出現，編輯器裡看不到。同一次繪製讀到的貼圖與結構化緩衝區則一直是新的。
- 換緩衝區、換材質、改執行緒模式都無效。`maxQueuedFrames = 1` 有效，但 FPS 少約三成，所以沒有採用。底層原因沒有查到。目前的做法：
  1. `OceanSky.shader` 取代 HDRP 的天空著色器，隨時間或天氣變動的值改從緩衝區 `_OceanSky` 讀取，由 `SkyDriver.PushSky` 每格填入。日後若新增會變動的天空參數，也要從這裡傳。
  2. `SkyDriver.SetLux`：日月的 intensity 固定為 1，照度放進 color，HDRP 的整體倍率就永遠是 1。
  3. 日月的 Light 一直開著，用 `lightDimmer = 0` 代替關燈，光源數不變。
  4. `SkyDriver.Refresh`：太陽亮度每格差百萬分之幾，讓天空查表在時間暫停時也每格重算。
- 天空的 `renderingSpace` 用 Camera。World 模式在時間流動時每格重算 3D 查表，FPS 只剩一半。
- 不要關 Async Compute，夜晚會從 59 FPS 掉到 21。
- 回歸測試：`x_flicker`（換時間）與 `x_flickw`（換天氣），要多次啟動才算數。`dbg ownsky 0` 可暫時切回 HDRP 原本的天空。`flick` 指令會逐格記錄亮度。
- 錄影類的測試（`record`）每次讀回畫面都會卡住 GPU，可能自己造成閃動，不能拿來判斷閃爍。

## 抗鋸齒與升頻（不要改回去）

- HDRP 新建的管線設定預設把 STP（時間性升頻）放進 `advancedUpscalerNames`。只要開了動態解析度，STP 就會取代 SMAA，並跨格累積畫面。水面沒有 motion vectors，所以海面會變糊，縮放解析度時還會出現網點。
- `ProjectSetup` 已把清單清空，而且只有低、中畫質開動態解析度。改管線設定後，確認四個 `HDRP_*.asset` 的 `advancedUpscalerNames` 仍是 `[]`。
- SMAA 不會跨格平均，所以比一個像素還細的東西會斷成點。漁網因此放大到約 3.8 公分網目。新增細線或鏤空物件時要從遠處檢查。

## 日出日落的亮度抖動（不要改回去）

- 太陽貼近海平線時，光線要穿過很長的雲層。`numPrimarySteps` 只有 28 或 40 時，雲的透光率每格都有雜訊，光暈再把它放大到整個畫面，每格亮度會跳動約 5%。
- 四段畫質都固定用 96 步，每格變化降到 1% 以下，FPS 沒有可測到的差別。
- 回歸測試：`x_sunset`，會逐格記錄日出與日落各時刻的亮度。

## 測試方式
- 編輯器：`OceanRaft.EditorTools.DevRun.Go("計畫名", true)`，會重建場景並截圖到 `Temp/or_shots`。計畫檔在 `Tools/plans/`。
- exe：`OceanRaft.exe -orPlan <計畫檔> -orOut <輸出資料夾>`。x_ 開頭的計畫是給 exe 用的。
- 連續播放時，截圖工具會讓編輯器顯示「暫停」，這是逐格推進，不是當掉。

## 環境
- 本機 Unity 6000.7.0f1 沒有 IL2CPP 模組，打包用 Mono。
- 測試機是 RTX 3050 Laptop 4GB，無法驗證 RTX 3060／4070 目標。
- 原本範本的 592 個檔案在 `TemplateBackup/`。
