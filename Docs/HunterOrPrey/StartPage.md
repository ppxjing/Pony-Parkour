# Hunter or Prey — 可编辑主菜单

打开 `Assets/_Project/Scenes/HunterStartPage.unity`，在 Game 视图用 16:9 预览。

## 编辑位置

- `01_Environment`：复用卧室场景，所有道具可移动。原玩法关卡没有被修改。
- `02_Cast`：舞台整体位置。牧羊女是前景模型，`V Formation` 下的10只羊可分别移动、旋转、缩放；运行时不会用代码重排。
- 牧羊女 Animator：`Assets/_Project/HunterStartPage/Animation/ShepherdGesture.controller`，当前使用原FBX的 `PointLoop`。可在 Animator 中换成 `Call`、`Idle` 等自带动画；原FBX和游戏控制器未被覆盖。
- `03_Menu Camera`：调整镜头位置、角度和 FOV。
- `04_Start Page UI`：场景中的 Canvas Prefab。展开 `Cover Artwork`，修改每张 Image 的 RectTransform；装饰和按钮分开。
- UI Prefab：`Assets/_Project/HunterStartPage/Prefabs/HunterStartPageUI.prefab`。改场景实例后可 Apply 到 Prefab；不需要改脚本里的布局数字。
- UI 素材：`Assets/_Project/HunterStartPage/UI/`，直接从用户指定的 Cover_PSD_Package 导入，Uncompressed Sprite、保留Alpha、原始长宽比。

## 按钮

- START：加载 `ToyDash_Playtest`。在 Canvas 的 `HunterStartPageController` 中可编辑目标场景字符串。
- SETTINGS：显示已序列化的设置面板，音量滑块可用。
- QUIT：显示退出确认，取消返回，确认退出；编辑器中确认会停止Play Mode。
- 这些按钮通过 Button > On Click 的持久事件连接，可手动更换，不是运行时查找/生成UI。

菜单场景已加到 Build Settings 第一个，游戏场景第二个；保留其余原有场景。
设置/退出弹窗本次是可编辑的基础控件版本，未擅自导入另一个文件夹的设计素材，可继续换成已制作的弹窗美术。

## 生成与检查工具

`Tools > Hunter or Prey > Create Start Page (once)` 仅初次创建；检测到场景存在会拒绝重建，避免覆盖手工排版。
`Capture Start Page` 输出实机渲染到 `Logs/HunterMenu/start-page-preview.png`。
`Verify Start Page Actions` 在Play Mode检查按钮、动画和场景跳转，结果在 `Logs/HunterMenu/verification.txt`。
