# 当前角色设定

玩家操控的主角是牧羊女。玩法说明、礼物效果图和美术制作统一使用牧羊女。旧教程图中的小马属于历史设定，不能作为当前主角的造型或尺寸参考。

## 多语言同步

每次新增、删除或修改玩家可见的文字，都要在同一次修改中同步维护 Tools/GameLanguages.tsv 的全部 29 种语言。包括菜单、设置、教程、台词、礼物、倒计时、结算、图片上的文字和动态提示。修改任一语言时复核其余语言的含义，避免只改源文。保留牧羊女设定。玩家昵称、直播协议、按键和 CATCH、RUN 口令保持原样。

使用 GameLanguage.T 读取译文。数字从游戏配置传入。源表中的阿拉伯语和希伯来语按正常阅读顺序填写。安装 Tools/localization-requirements.txt 中的依赖后运行 `python Tools/localization.py --write`，再运行 `python Tools/localization.py`。同时提交源表和生成的 Assets/_Project/Resources/GameLanguages.txt。不要单独编辑生成文件。检查长文本、从右向左排版和字体缺字。

每次文案变更还要做显示检查。用 Unity 6000.3.23f1 在空闲项目或隔离副本执行 `-batchmode -executeMethod GameLanguageScreens.Run -quit`，保留图形设备。检查 Logs/LanguageScreens 的报告和相关截图。新增界面或动态礼物提示需要补对应的实际显示检查，不能只通过词表校验就认定排版正常。

涉及礼物、昵称、连击、直播提示或倒计时的改动，另跑 `-batchmode -executeMethod GameGiftScreens.Run -quit`。检查 Logs/GiftScreens/checks.txt 与对应截图。该检查使用 Unity 相机渲染目标和模拟送礼队列，不能代替真机或真实直播验证。
