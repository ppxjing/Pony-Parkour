# Windows 礼物测试包交接

Unity 菜单 Tools → Toy Dash → 导出礼物测试包 (Windows x64)。选一个项目外的目录，构建会生成带时间戳的子目录。按常规流程构建正式包，不要把 TOYDASH_GIFT_TEST 添加到全局编译设置。

进入对局后按 T 或 F8 打开面板，选择礼物、连击倍数并点击送礼。Esc 关闭面板。模拟礼物与直播共用收礼入口，建议在独立测试对局操作。

2026-12-20 在 D:/PonyGiftQA-20261220-1742 隔离副本通过 Windows 构建和 GameGiftScreens 检查。副本使用独立公司名 PonyGiftQA，包含面板修复，未合入复制后并行修改的玩法。证据见 Logs/GiftTestBuild-20261220.json。尚未在成品内实测按键和直播。

2026-12-21 昼夜礼物增加全场日月、地面光浪及短暂镜头反馈。Unity 6000.3.23f1 隔离工程 SolarFieldQA 在 ToyDash_Playtest 场景通过 ReceiveLiveGift 模拟送礼，检查黑夜连送、白天拦截、切换到黑夜、黑夜延长和切回白天。GameGiftScreens.Run 覆盖 29 种语言和 7 种分辨率，8316 项检查、0 警告。实景图、日志、脚本及源码摘要见 Logs/SolarFieldProof。未重新导出 Windows 包，未做真机、完整对局和真实直播验证。
