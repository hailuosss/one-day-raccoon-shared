# 项目长期笔记 (raccoon Unity 游戏)

## 场景与脚本家族
- 场景成对存在：普通版 + ` day2` 版（如 Alarm / Alarm day2 / Alarm day3、Breakfast、StreetRun、SubwayPlatform、SlideLayout）。
- 公共基类 `Assets/Scripts/Core/RaccoonScene.cs`：提供 `ApplyPixelFont`、`StartConfiguredSounds/PlayConfiguredSound`、`StarsFromCount`、`StarClip`、`BuildTone(string,int,float,bool)`、`ConfiguredSound` 配置音效槽。
- 评星场景（Alarm/Breakfast/StreetRun/SubwayPlatform/SlideLayout）均有 4 档星级音效槽 star0~3Sound + starSoundVolume。
- 结算图走 `RaccoonScene.LoadDayResultSprite(folder,prefix,stars)`：按活动场景名后缀找 `{prefix}_{stars}star[_day2|_day3].png`，day3 找不到再退 day2、再退 day1。资源都在 `Assets/Resources/<folder>/`。Alarm/Breakfast 场景还在组件里序列化了 `resultSprites[4]`，优先级高于 Resources 加载；这几组 GUID 已核对与对应天数一致。StreetRun/Subway/SlideLayout 不序列化图，全走 Resources。
- day3 地铁结算图原本缺失（会回退显示 day2 图），现已补 `subway2/subway_end_{0..3}star_day3.png`（暂用 day2 图复制，GUID/spriteID 全新）；若日后有专属 day3 美术，直接替换这四个 PNG 即可。
- **day2 玩法不同的场景用独立脚本**：`AlarmDay2Manager.cs`（GUID f3a7c5d1e8b24f609a2c7d1e5b8f3a04）只挂 `Alarm day2.unity`，day1/day3 仍用 `AlarmManager.cs`（GUID 20cbb11090b942208f9e846a67d068a1）。替换脚本时保留原字段名与方法名以兼容序列化和按钮 UnityEvent 绑定。
- `Opening.unity` 已按 `Assets/Resources/opencg/示意/` 的位置示意重写：`OpeningManager.cs` 运行时构建四段打字机 CG（hat1/hat2/mirror/walk），保留 `Title menu` 的「开始游戏」按钮 → `StartGame()` → `day 123` → `Alarm`。所有文案/坐标/字号/旋转/姿态/脚部动画参数在 `OpeningManager` Inspector 中可编辑，资源 GUID 已预填。

## 约定与偏好
- 用户偏好：所有可调参数做成 Inspector 槽位，尽量预填资源 GUID 到场景，默认值给好。
- 音效资源目录 `Assets/音乐音效/`，多为 mp3；职位/上班音在 `上班/`，评星音在 `结算评分/`。
- 画布统一 960×540，Canvas Overlay；闹钟 spawn 点在 `Alarm bedroom` 容器下，坐标相对容器中心。
- 当前环境无 Unity，所有改动只做静态校验（括号、GUID、字段一致性），需用户实机验证手感/听感/观感。

## 自定义 shader
- `Assets/Shaders/SpotlightMask.shader`（GUID c7e4a1b92d6f4e8a9f3b5c0d7a2e6f18）：全黑遮罩挖圆形洞+白环，用于 day2 黑暗光圈玩法。像素单位，参数 _Center/_Resolution/_Radius/_Softness/_RingWidth/_DarkColor/_RingColor。
