# 🎄 圣诞桌面 Windows 版（XmasDesk）

让 Windows 桌面下雪：雪会积在任务栏和每个窗口顶上，可以用鼠标滚雪球、堆雪人；
企鹅、北极熊、姜饼人、小鹿会在任务栏上走来走去打雪仗；圣诞老人坐雪橇飞过撒礼物；
屏幕顶和窗口顶挂着会晃的彩灯。

灵感来自 Mac 上的 [SnowTale](https://github.com/zeyu-snowtale/SnowTale)，Windows 版是用 C# 重新写的。

| 窗口彩灯（鼠标划过会晃） | 拆礼物 | 挂满礼物的圣诞树 |
|---|---|---|
| ![](docs/lights.png) | ![](docs/gift.png) | ![](docs/tree.png) |
| **小鹿驮着礼物** | **滚出来的雪球** | **积雪和冰溜子** |
| ![](docs/deer.png) | ![](docs/snowball.png) | ![](docs/icicles.png) |

**彩灯平时也在闪**（每隔 0.13 秒一帧）：

![](docs/twinkle.png)

> 上面的图是测试程序画出来的预览，和真机上的样子基本一致。

## 下载安装

1. 到 [Releases](../../releases) 下载 `XmasDesk-Windows.zip`
2. **先解压**（右键 → 全部解压缩），不要在压缩软件里直接双击
3. 双击 `一键安装.bat`，等十几秒

- 不用装任何运行库：用 Windows 10 / 11 自带的 .NET Framework 4.8 编译器在你电脑上现编出来，没有预先编好的 exe，代码全在这里能看
- 装到 `%LOCALAPPDATA%\XmasDesk`，设置在 `%APPDATA%\XmasDesk`；原壁纸会备份到 `图片\圣诞桌面-原壁纸备份`
- 卸载：双击 `卸载.bat`，会把壁纸换回去、删掉开机自启和快捷方式
- 蓝色“Windows 已保护你的电脑”：点“更多信息” → “仍要运行”
- 不联网，不收集任何东西

详细玩法见 [pkg/使用说明.txt](pkg/使用说明.txt)，和 Mac 版逐项对比见 [功能对比_Mac版.md](功能对比_Mac版.md)。

## 功能

- ❄ **雪**：积在任务栏和窗口顶，拖窗口会抖落，关窗口/最小化时整片弹起再落下；冰溜子、闪光点；雪量、雪花大小、积雪厚度、风可调，一键来阵暴雪
- ⛄ **滚雪球、堆雪人**：鼠标贴着积雪左右划就滚出雪球，越滚越大；一个雪球放到另一个上面就是雪人
- 🐧 **小伙伴**：自己走路、打雪仗、堆雪人；拎起来会吓得乱蹬，高处松手开降落伞；被雪球砸了会扔回你的鼠标；会把礼物搬去挂树、送雪人；数量和大小按屏幕分辨率自动定
- 🎅 **圣诞老人**：飞过撒一串礼物，点开冒出小熊、拐杖糖、金星或铃铛
- 💡 **彩灯**：屏幕顶和窗口顶，平时一直在闪（和 Mac 版同一套规律：光晕一明一暗、一大一小，亮光顺着灯串一波波流过去）；鼠标划过变亮、摇晃、掉金粉；4 种配色、4 档闪烁（慢呼吸 / 微暖 / 欢快 / 派对）、3 种大小
- 🎄 **圣诞树**：点一下摇、连点三下极光，挂满 9 个礼物“砰”地炸开；还有流星、烟花、铲雪车
- 🖥 **控制窗口**：会动的圣诞横幅，所有开关都在里面；可以只下在桌面上（被窗口挡住）、选哪块屏幕、全屏看视频打游戏自动隐藏
- ⚡ **流畅**：稳定 60 帧；省电模式或电脑慢时自动去掉柔光、改成稳定 30 帧

## 目录

```
src/            程序源码（C# 5，.NET Framework 4.8 WinForms）
  Sim.cs        模拟：雪、积雪、雪球、雪人、小伙伴、圣诞老人、铲雪车
  Extras.cs     彩灯、礼物、圣诞树、烟花、流星等
  Draw.cs       GDI+ 绘制
  Win.cs        透明分层窗口、点击穿透、托盘、壁纸、开机自启、窗口事件
  Panel.cs      控制窗口
pkg/            安装包内容：一键安装.bat、卸载.bat、使用说明、壁纸和图标
pack.py         打包：把 src 复制进 pkg/files/src，再打成 zip（中文文件名不乱码）
test/sim        在 Mac/Linux 上用假的 GDI+ 跑模拟测试（60 个随机场景）
test/wincheck   按 C# 5 + .NET 4.8 规则编译检查
```

## 自己打包 / 测试

```bash
python3 pack.py                       # 生成 圣诞桌面Windows版.zip
cd test/sim && dotnet build -c Release && dotnet bin/Release/net8.0/sim.dll 1   # 跑第 1 个场景
cd test/wincheck && dotnet build      # C# 5 编译检查
```

## 致谢和许可

- 代码：MIT 许可，见 [LICENSE](LICENSE)；第三方说明见 [NOTICE](NOTICE)
- 玩法参考 [zeyu-snowtale/SnowTale](https://github.com/zeyu-snowtale/SnowTale)（MIT）
- 透明分层窗口和点击穿透的做法参考 [kunmumu/desktop-snow](https://github.com/kunmumu/desktop-snow)（MIT）
- 壁纸 `pkg/files/christmas.jpg`：Andreas Kretschmer 在 [Unsplash](https://unsplash.com/photos/fr2--0bD6JU) 上的照片，按 [Unsplash License](https://unsplash.com/license) 使用，**不属于** MIT 许可
