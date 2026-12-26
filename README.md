# Lookup Anything Android Enhanced

《星露谷物语》安卓触屏查询增强版，基于 Pathoschild 的 [Lookup Anything](https://github.com/Pathoschild/StardewMods/tree/f804f7135d3f7c3aa663be9f78187cee0fe2f997/LookupAnything) 开发。保留原版 UniqueID `Pathoschild.LookupAnything`。

**当前测试版 1.55.0-android.8**  面向 Android 16、游戏 1.6.15.3 和安卓 SMAPI 4.3.2.5。已通过 [216 项本地检查](TouchTests/results.txt)，安卓及 PC 游戏内表现待验证。

## 加工品售价

查看草莓时，进入“加工品售价”即可看到草莓果酒、草莓果酱和草莓干的单价，点成品可继续查看详情。配方和机器库存页也会根据主料显示对应的成品。售价由游戏根据成品样品计算。自定义机器的脚本和额外改价可能影响实际售价。

## 安装和使用

1. 退出游戏，备份原版配置并移除旧版。将 [安装包](发版/LookupAnything-Android-Enhanced-1.55.0-android.8.zip) 解压至启动器的 Mods 目录。只能安装一份同 ID 模组。
2. 在背包、储物箱上下栏、商店或快捷栏双击同一物品。地图默认使用手动模式，点亮放大镜后轻点目标或可钓鱼的水面。拖动放大镜可更改位置。
3. 在详情页点目录定位分组，点返回逐层回退，点 × 回到来源菜单。安卓单人游戏默认在查询期间暂停时钟。

可选用 GMCM 修改触屏设置，也可以直接编辑 config.json。安装、编译、已知限制和真机验证清单见 [安卓说明](安卓说明.md)。

## 源码

- [LookupAnything](LookupAnything) 包含模组代码、默认配置及翻译。[Common](Common) 提供上游共享代码。
- [TouchTests](TouchTests) 包含模拟输入、查询规则和 DLL 检查。构建需自行提供游戏和 SMAPI 引用。
- [待开发清单](待开发清单.md) 记录开发进度和待验证功能。

本项目为非官方移植版。原作者 Jesse Plamondon-Willard（Pathoschild），采用 [MIT 许可证](LICENSE)。
