================================================================================
RS-28“萨尔马特”(15A28) 三级液体亚轨道洲际导弹 & 15P778 加固冷发射井 (R04 4K PBR)
安装说明、回退步骤、全时序映射表与参数调校指南
================================================================================

一、 目录与文件结构
- 原始只读美术目录（100% 未改动）：D:\CLAUDE\SeaPower_RS28_Visual04\
- 独立 Mod 工程目录            ：D:\CLAUDE\SeaPower_RS28_Mod\Mod_Uninstalled\Mod_RS28_Sarmat\
- 游戏本地部署目录             ：D:\SteamLibrary\steamapps\common\Sea Power\Sea Power_Data\StreamingAssets\Mod_RS28_Sarmat\

二、 前置依赖与启用/回退步骤
1. 前置依赖：
   需在《海权》Mod Manager 中启用【Euromod - Anchorchain Expansion Pack】(Workshop ID: 3784474738)。
2. 启用方法：
   进入游戏主菜单 ->【Mod Manager (模组管理器)】-> 勾选【RS-28“萨尔马特”洲际弹道导弹与加固冷发射井 (R04 4K PBR)】（排在 Anchorchain 之后）-> 点击应用并重进主菜单。
3. 测试关卡：
   进入【Scenarios (单人任务)】-> 选择【[RS-28 萨尔马特] 乌茹尔战略火箭军冷发射井洲际靶场 (2000-8000海里)】。
4. 完全回退/卸载步骤：
   在 Mod Manager 中取消勾选本模组，或直接删除目录：
   D:\SteamLibrary\steamapps\common\Sea Power\Sea Power_Data\StreamingAssets\Mod_RS28_Sarmat
   即可 100% 无残留回退（不修改任何原版文件或已有模组）。

三、 T+0s 至命中全流程时序与节点映射表
- T+0.0s             ：对发射井下达攻击指令（ru_rs28_sarmat_silo 触发 10.0s RS28_Silo_Hatch_Open 动画）
- T+5.0s ~ T+8.0s    ：Hatch_Lift（含 Hinge_RisingCheek）垂直顶起 +0.648m
- T+8.0s ~ T+10.0s   ：Hatch_Pivot（Hatch_Liner + Hatch_ShallowTop）绕顶升轴翻转 -109.02° 全开
- T+10.00s(飞行 0.00s)：井口喷涌浓密黑烟（rs28_silo_cold_black_smoke），冷发射燃气发生器将未点火导弹快速推出井筒（21.8m/s）
- T+11.35s~T+12.60s  ：出井后进入 [MissileLaunchControl] VerticalBrake 重力减速滞空阶段（SmoothStep 1.25s，肉眼可见未点火弹体在半空平滑减速至短暂停顿悬停）
- T+12.20s(飞行 2.20s)：滞空减速段中 BaseCover 尾罩紧凑脱落，侧推口（VisualFlash）立即点火 0.75s 横向推离尾焰通道
- T+12.60s(飞行 2.60s)：尾罩弹开仅 0.40s 后（恰好位于滞空最高点），一级（S1_Aft）4 台 RD-274 液体发动机同时点火（重型液发燃烧 95.0s），RS28_RollBody 同步在 1.15s 内快速滚转对准目标方位，并零空隙无缝衔接程序 Pitch 俯仰转弯
- T+107.6s(飞行97.6s) ：一级（S1_Aft）分离（约 6.4 马赫，Collar_12 保留在二级尾部）
- T+109.4s(飞行99.4s) ：二级（S2_Mid）双联液体发动机点火（延迟 1.8s）
- T+121.4s(飞行111.4s)：1-2 级间段裙板 Collar_12（Leaf_12_1..4 四瓣）向四个象限外翻抛离
- T+191.4s(飞行181.4s)：二级（S2_Mid）分离（总燃烧 82.0s，约 14.4 马赫，Collar_23 保留在三级尾部）
- T+193.2s(飞行183.2s)：三级（S3_Upper）中央真空液体发动机点火（延迟 1.8s）
- T+195.2s(飞行185.2s)：2-3 级间段裙板 Collar_23（Leaf_23_1..4 四瓣）向四个象限外翻抛离
- T+263.2s(飞行253.2s)：三级（S3_Upper）分离（总燃烧 70.0s，恰好加速至 22.5 马赫 / ~146.3km 亚轨道太空），双组元青蓝焰末端机动载具（Carrier + Cowl）接力巡航
- 目标区上空(160nm)  ：Carrier 主喷口熄火、前后 8 喷口双组元姿控力偶 RCS 随导弹俯仰角速度实时同步将弹头精准压头对准目标并稳姿锁定 -> 5.2s 后 Carrier 沿瞄准轴线向后分离且周向反推 RCS 持续点火 5.5s 拉开安全距离
- 分离后 +3.0s       ：弹头（Cowl_Bowl）内腔 4 台斜置切向起旋火箭点火 4.0s（随弹头 +720°/s 同步旋转，熄火后零尾焰），点亮头锥三层亚轨道气动加热激波罩并笔直命中爆发加大加密版核爆蘑菇云

四、 常用参数自行微调位置（用记事本打开 ammunition/ru_rs28_sarmat.ini）
- 各级燃烧时长   ：一级 Stage2BurnTime=95.0（同步改 Stage2SeparationTime） / 二级 Stage4BurnTime=70.0（总82s） / 三级 Stage6BurnTime=68.0（总70s）
- 冷发射滞空减速 ：[MissileLaunchControl] 下的 ClearanceDistance=26.5（出井触发减速距离）与 UpwardBrakeTime=1.25（半空减速悬停时长，秒）
- 最小/最大射程  ：MinLaunchRange=2000 / MaxLaunchRange=8000（单位：海里 nmi）
- 亚轨道极速     ：MaxVelocity=14850 / MaxLoftVelocity=14850 / TerminalVelocity=14850（单位：节，14850 节 ≈ 22.5 马赫）
- 亚轨道顶点高度 ：MaxLoftAlt=480000（单位：英尺，480000 英尺 ≈ 146.3 公里；务必保持 LoftToSkim=True 以启用引擎原生 OnLineToTarget 笔直瞄准再入）
- 核爆伤害与沉没速度：Power=300 / ImpactSize=5800 / FuzeProximityDistance=26（Power=300 已远超航母单舱 149 结构上限，100% 秒杀 5.8km 内舰队并触发战损焦黑船体、殉爆与满级大火，同时避免超大数值在首帧撑爆进水率导致秒沉，让烈火熊熊的战舰在蘑菇云下倾斜燃烧 1~2.5 分钟后再缓缓沉没）
