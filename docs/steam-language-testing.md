# Steam 语言接入：本地验收

当前已接入 Steamworks.NET `2025.165.0`，保留游戏内手动选择，并增加“自动（跟随 Steam / 系统）”。

优先级：手动选择 → Steam 为本游戏设置的语言 → 电脑系统语言 → 英语。
非 Steam 启动、Steam 初始化失败或 WebGL 环境都可以继续使用游戏。
手动选择会保存；自动探测不会把探测结果写成手动偏好。

项目尚无正式 App ID，因此没有执行 Steam 客户端实机端到端验收。
`steam_appid.txt` 当前为空，没有使用 Spacewar 的示例 ID。
编辑器及 batch 测试不主动连接开发者的 Steam 账号；自动模式在其中跟随系统语言。

拿到正式 App ID 后：

1. 在 Steamworks 为应用配置本游戏提供的界面语言，上传一个 Windows 测试构建至测试分支。
2. 用拥有该应用权限的账号从 Steam 启动，分别在 Steam 游戏属性里选择日语、德语等，
   重启游戏，检查未设置手动覆盖时的标题、教程和角色选择文本。
3. 游戏内手动选择中文，退出后更改 Steam 为德语，再次启动，确认仍为手动选择的中文。
4. 游戏内选择“自动”，确认恢复跟随 Steam；退出并重启后，确认仍保持自动模式。
5. 检查 Steam 不可用及 WebGL 构建的系统语言回退，检查存档、金币及音量设置保持正常。

本地开发构建若需要 `steam_appid.txt`，填写自己的正式 App ID。此文件放在项目根目录，
不会由本次接入自动复制到游戏发布包；上传 Steam depot 时也不要手动带上它。

自动测试：`SteamLanguageIntegrationTest.Run`。测试使用独立 company/product 名称的临时 Unity
工程运行 Windows、WebGL 两种编译目标，避免切换主项目平台或改动实际游戏存档。
源码中的菜单测试也可通过 Unity 的 Tools > Localization 菜单运行，它会恢复语言偏好。

API 说明：[GetCurrentGameLanguage](https://partner.steamgames.com/doc/api/ISteamApps#GetCurrentGameLanguage)、
[SteamAPI 初始化](https://partner.steamgames.com/doc/api/steam_api#SteamAPI_Init)。
