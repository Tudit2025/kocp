公园共享环境资源

本目录保留公园地面网格、草地数据、灯光及历史审阅图片，供当前唯一公园场景
Assets/Scenes/ParkPrototype03.unity 复用，不再对应独立的 ParkVisualReview 场景。

当前场景使用一名玩家和三名 Prototype03 AI；角色资源与最新报告位于
Assets/Game/ParkPrototype03。无引用的旧人物烘焙网格已移除。

Tools > KOCP > Scenes > 01 Park 打开实战入口。
Tools > KOCP > Scene Review > Rebuild Complete Park 重建布局、AI 和当前角色。
局部灯光、镜头和动态草菜单继续作用于同一公园场景。

本目录 BuildReport.json 与 Preview 为历史环境审阅记录；当前角色和场景验收
以 Assets/Game/ParkPrototype03/BuildReport.json 及 Unity 测试为准。
系统边界和三个入口的用途见 Docs/system-boundaries.md。
