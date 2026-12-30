# Planning workbook audit evidence

Snapshot: 2026-12-29T12:15:08

Source: current working tree. Header rows: 1=client/server scope; 2=type; 3=field; 4=description; 5+=records. Empty cell is shown as `NULL`, not zero. This appendix records input evidence; implementation conclusions are in [the report](planning-table-alignment-report.md).

Workbooks: 6; sheets: 28; records: 174; non-empty foreign-key elements checked: 250.

Checks: unique sn per sheet; listed foreign keys; QuizFlow segment-array lengths. Result: PASS. This does not validate unspecified enum semantics, empty-field defaults, or runtime behavior.

## 01_对局与任务_数据表.xlsx

SHA-256: `6dea2e3a14443f1f6523c7342a8636b7ef8346001db08dba467fc8523d5da053`

### 对局规则|MatchRule

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | teamMin | 最少队伍数 |
| C | cs | int | teamMax | 最多队伍数 |
| D | cs | int | teamSize | 每队人数 |
| E | cs | int | duration | 对局时长（秒） |
| F | c | int | scoreDigits | 局内积分小数位 |
| G | cs | int | respawnSec | 补员时长（秒） |
| H | cs | int | base | 基础预算（点） |
| I | cs | float | perPoint | 每分补偿（点） |
| J | cs | int | bonusCap | 补偿上限（点） |
| K | cs | float | freeShare | 普通弹药配给比例 |
| L | cs | int | bossScoreId | 首领击杀得分事件 |
| M | cs | int | holdScoreId | 占点得分事件 |
| N | cs | float | chargeRate | 据点充电（点／秒） |

| Excel row | sn | teamMin | teamMax | teamSize | duration | scoreDigits | respawnSec | base | perPoint | bonusCap | freeShare | bossScoreId | holdScoreId | chargeRate |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 4 | 6 | 4 | 900 | 1 | 25 | 60 | 0.25 | 60 | 0.5 | 4 | 6 | 2 |

### 缩圈计划|RingPlan

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | order | 缩圈顺序 |
| C | cs | int | atSec | 缩圈时间（秒） |
| D | cs | int | openBoss | 解锁首领点 |

| Excel row | sn | order | atSec | openBoss |
|---|---|---|---|---|
| 5 | 1 | 1 | 120 | 0 |
| 6 | 2 | 2 | 240 | 0 |
| 7 | 3 | 3 | 360 | 0 |
| 8 | 4 | 4 | 480 | 0 |
| 9 | 5 | 5 | 600 | 1 |
| 10 | 6 | 6 | 720 | 0 |
| 11 | 7 | 7 | 840 | 0 |

### 得分事件|ScoreEvent

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 得分来源 |
| C | cs | float | points | 每次得分（分） |

| Excel row | sn | name | points |
|---|---|---|---|
| 5 | 1 | 玩家击杀 | 10 |
| 6 | 2 | 普通敌军击杀 | 1 |
| 7 | 3 | 精英击杀 | 5 |
| 8 | 4 | 首领击杀 | 80 |
| 9 | 5 | 任务完成 | NULL |
| 10 | 6 | 人数占点 | 0.2 |

### 任务|Contract

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 任务名称 |
| C | c | String | goal | 任务目标 |
| D | cs | int | finishType | 完成事件 |
| E | cs | int | conflictType | 争夺处理 |
| F | cs | int | publicMarker | 全队伍可见 |
| G | cs | int | surveyQuiz | 调查答题流程 |
| H | cs | int | minScore | 奖励下限（分） |
| I | cs | int | maxScore | 奖励上限（分） |
| J | cs | int | scoreId | 得分事件 |
| K | cs | int | difficultyType | 难度类型 |
| L | cs | int | resourceId | 奖励物资 |
| M | cs | int | quantity | 物资数量 |
| N | cs | int | slotId | 升级栏位 |
| O | cs | int | claimSec | 领取时限（秒） |

| Excel row | sn | name | goal | finishType | conflictType | publicMarker | surveyQuiz | minScore | maxScore | scoreId | difficultyType | resourceId | quantity | slotId | claimSec |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 物资交付 | 找到指定货物并送至交付点 | 1 | 1 | 0 | NULL | 30 | 60 | 5 | 1 | 6 | 25 | NULL | 60 |
| 6 | 2 | 敌军清剿 | 消灭标记的敌军，前往现场确认 | 2 | 2 | 0 | NULL | 30 | 30 | 5 | 2 | 5 | 25 | NULL | 60 |
| 7 | 3 | 精英讨伐 | 击杀指定的精英敌人 | 3 | 3 | 0 | NULL | 40 | 60 | 5 | 3 | NULL | NULL | 1 | 60 |
| 8 | 4 | 终端解码 | 完成指定终端的解码 | 4 | 4 | 0 | NULL | 30 | 40 | 5 | 4 | NULL | NULL | 4 | 60 |
| 9 | 5 | 区域勘察 | 调查所有标记地块 | 5 | 5 | 0 | NULL | 30 | 50 | 5 | 5 | 6 | 25 | NULL | 60 |
| 10 | 6 | 信标运输 | 将信标送至交付点 | 6 | 1 | 1 | NULL | 50 | 70 | 5 | 1 | NULL | NULL | 4 | 60 |
| 11 | 7 | 小队悬赏 | 击杀目标小队的一名成员 | 7 | 6 | 0 | NULL | 20 | 30 | 5 | 6 | 5 | 25 | NULL | 60 |
| 12 | 8 | 步行护送 | 保护护送目标抵达终点 | 8 | 7 | 0 | NULL | 50 | 80 | 5 | 7 | NULL | NULL | 2 | 60 |

## 02_角色与成长_数据表.xlsx

SHA-256: `caef69f92b6821f114cfa188a4e07100ca27e77871607cb76e8449cb9ad797ca`

### 角色基础属性|CharacterBase

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | hp | 生命上限 |
| C | cs | int | regenDelay | 自动回复等待时间（秒） |
| D | cs | float | regenRate | 每秒回复生命 |
| E | cs | int | deferTime | 伤害延缓时间（秒） |
| F | cs | int | pressureCap | 压力上限 |
| G | cs | float | pressureDecay | 每秒减少压力 |
| H | cs | float | accuracyLoss | 满压力准确度降幅 |
| I | cs | float | moveGain | 满压力移速增幅 |
| J | cs | int | bagColumns | 背包列数（格） |
| K | cs | int | bagRows | 背包行数（格） |
| L | cs | float | selectRadius | 选定半径（米） |
| M | cs | int | moduleCap | 模组数量上限 |
| N | cs | int | bodyCap | 装置数量上限 |
| O | cs | float | hold | 技能收回长按（秒） |
| P | cs | float | cooldown | 技能收回冷却（秒） |

| Excel row | sn | hp | regenDelay | regenRate | deferTime | pressureCap | pressureDecay | accuracyLoss | moveGain | bagColumns | bagRows | selectRadius | moduleCap | bodyCap | hold | cooldown |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 100 | 3 | 10 | 5 | 100 | 20 | 0.7 | 0.3 | 6 | 5 | 0.8 | 3 | 1 | 1 | 2 |

### 职业|ClassRule

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 职业名称 |
| C | c | String | role | 职业定位 |
| D | cs | int | baseId | 基础属性编号 |
| E | cs | int | armorMax | 护甲上限 |
| F | cs | int | armorGrade | 防护等级 |
| G | cs | int[] | primaryIds | 主武器 |
| H | cs | int | secondaryId | 副武器 |
| I | cs | int | heavyId | 重武器 |
| J | cs | int[] | skillIds | 技能 |
| K | cs | int | presetCap | 每个职业的预设数 |

| Excel row | sn | name | role | baseId | armorMax | armorGrade | primaryIds | secondaryId | heavyId | skillIds | presetCap |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 重甲 | 突破、区域控制 | 1 | 120 | 3 | 1,2 | 3 | 1 | 1,2 | 3 |
| 6 | 2 | 中甲 | 补给、支援 | 1 | 100 | 2 | 4,5 | 6 | 2 | 3,4 | 3 |
| 7 | 3 | 轻甲 | 渗透、侦察 | 1 | 80 | 2 | 7,8 | 9 | 3 | 5,6 | 3 |

### 成长栏位|ProgressSlot

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 栏位名称 |
| C | cs | int | start | 初始阶段 |
| D | cs | int[] | stageIds | 各阶配置编号 |

| Excel row | sn | name | start | stageIds |
|---|---|---|---|---|
| 5 | 1 | 主武器 | 1 | 1,2,3 |
| 6 | 2 | 副武器 | 1 | 1,2,3 |
| 7 | 3 | 重武器 | 1 | 4,5 |
| 8 | 4 | 技能 | 1 | 1,2,3 |

### 成长阶段|GrowthStage

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | kind | 阶段类型 |
| C | cs | int | pointCap | 配件点数上限 |
| D | cs | int | moduleCount | 已激活模组数 |
| E | cs | int | cost | 现场组件（份） |

| Excel row | sn | kind | pointCap | moduleCount | cost |
|---|---|---|---|---|---|
| 5 | 1 | 1 | 6 | 1 | NULL |
| 6 | 2 | 1 | 10 | 2 | 1 |
| 7 | 3 | 1 | 14 | 3 | 2 |
| 8 | 4 | 2 | NULL | NULL | NULL |
| 9 | 5 | 3 | NULL | NULL | 0 |

## 03_武器与技能_数据表.xlsx

SHA-256: `19e045250272150bfe4388f79ae9390e0f22611cc7bfbef7f8c79045bc1d6b66`

### 常规武器|Firearm

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 武器名称 |
| C | cs | int | ammoId | 弹种 |
| D | cs | int | aimId | 瞄准方式 |
| E | cs | int | pellets | 弹丸数 |
| F | cs | float | spacing | 弹丸角间距（度） |
| G | cs | int | damage | 单丸伤害 |
| H | cs | int | pen | 穿深 |
| I | cs | float | accuracy | 初始准确度 |
| J | cs | float | rangeM | 射程（米） |
| K | cs | float | bloom | 每发准确度损失 |
| L | cs | float | recovery | 每秒恢复量 |
| M | cs | float | rate | 每秒最大发射数 |
| N | cs | float | suppression | 压制效率 |
| O | cs | float | recoil | 后坐距离（米） |
| P | cs | float | recoilReturn | 后坐恢复（米／秒） |
| Q | cs | int | magSize | 弹匣容量（发） |

| Excel row | sn | name | ammoId | aimId | pellets | spacing | damage | pen | accuracy | rangeM | bloom | recovery | rate | suppression | recoil | recoilReturn | magSize |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 霰弹枪 | 1 | 1 | 7 | 3 | 10 | 1 | 0.65 | 12 | 0.1 | 0.15 | 2 | 0.2 | 0.2 | 0.8 | 6 |
| 6 | 2 | 轻机枪 | 4 | 1 | 1 | 0 | 17 | 2 | 0.84 | 24 | 0.026 | 0.16 | 10 | 0.16 | 0.105 | 0.78 | 60 |
| 7 | 3 | 冲锋手枪 | 2 | 1 | 1 | 0 | 10 | 1 | 0.78 | 10 | 0.042 | 0.25 | 12 | 0.05 | 0.085 | 0.78 | 20 |
| 8 | 4 | 冲锋枪 | 2 | 1 | 1 | 0 | 13 | 1 | 0.89 | 15 | 0.027 | 0.23 | 11 | 0.07 | 0.072 | 0.77 | 30 |
| 9 | 5 | 突击步枪 | 3 | 1 | 1 | 0 | 19 | 2 | 0.93 | 26 | 0.034 | 0.23 | 8 | 0.11 | 0.115 | 0.8 | 30 |
| 10 | 6 | 手枪 | 2 | 1 | 1 | 0 | 22 | 1 | 0.94 | 15 | 0.052 | 0.24 | 5 | 0.08 | 0.105 | 0.82 | 15 |
| 11 | 7 | 卡宾枪 | 3 | 1 | 1 | 0 | 17 | 2 | 0.98 | 24 | 0.028 | 0.25 | 8 | 0.09 | 0.09 | 0.84 | 24 |
| 12 | 8 | 射手步枪 | 4 | 1 | 1 | 0 | 42 | 3 | 1.08 | 38 | 0.132 | 0.27 | 3 | 0.16 | 0.22 | 0.73 | 10 |
| 13 | 9 | 左轮手枪 | 2 | 1 | 1 | 0 | 38 | 3 | 0.98 | 19 | 0.134 | 0.27 | 2.5 | 0.13 | 0.235 | 0.72 | 6 |

### 武器配件|Attachment

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 配件名称 |
| C | cs | int[] | gunIds | 适用枪种 |
| D | cs | int | part | 安装位置 |
| E | cs | int | points | 配置点数 |
| F | cs | int | exclusive | 互斥组 |
| G | cs | float | accuracyMul | 准确度倍率 |
| H | cs | float | recoilMul | 后坐距离倍率 |
| I | cs | float | bloomMul | 扩散倍率 |
| J | cs | float | recoveryMul | 恢复倍率 |
| K | cs | float | rangeMul | 射程倍率 |
| L | cs | int | magPlus | 弹匣增量（发） |

| Excel row | sn | name | gunIds | part | points | exclusive | accuracyMul | recoilMul | bloomMul | recoveryMul | rangeMul | magPlus |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 反射瞄具 | 1,2,3,4,5,6,7,8,9 | 1 | 2 | NULL | 1.05 | 1 | 1 | 1 | 1 | 0 |
| 6 | 2 | 制退器 | 1,2,3,4,5,6,7,8,9 | 2 | 3 | 1 | 1 | 0.8 | 1 | 1 | 1 | 0 |
| 7 | 3 | 垂直握把 | 1,2,4,5,7,8 | 3 | 3 | NULL | 1 | 1 | 0.8 | 1 | 1 | 0 |
| 8 | 4 | 稳定枪托 | 1,2,4,5,7,8 | 4 | 3 | NULL | 1 | 1 | 1 | 1.2 | 1 | 0 |
| 9 | 5 | 扩容弹匣 | 2,3,4,5,6,7,8 | 5 | 4 | NULL | 1 | 1 | 1 | 1 | 1 | 5 |
| 10 | 6 | 加长枪管 | 1,2,4,5,6,7,8,9 | 6 | 4 | 1 | 1 | 1 | 1 | 1 | 1.15 | 0 |

### 重武器|HeavyWeapon

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | standard | 普通型名称 |
| C | c | String | enhanced | 强化型名称 |
| D | cs | int | aimId | 瞄准方式 |
| E | cs | int | guidedRule | 制导投射规则 |

| Excel row | sn | standard | enhanced | aimId | guidedRule |
|---|---|---|---|---|---|
| 5 | 1 | 火箭发射器 | 制导火箭发射器 | 2 | 4 |
| 6 | 2 | 泵动式榴弹发射器 | 多管转轮榴弹发射器 | 2 | NULL |
| 7 | 3 | 复合弩 | 连射弩 | 1 | NULL |

### 重武器弹种|HeavyRound

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 弹种名称 |
| C | cs | int | heavyId | 武器 |
| D | cs | int | statusId | 异常编号 |
| E | cs | int | projectileId | 投射规则 |
| F | cs | int | applyId | 施加规则 |

| Excel row | sn | name | heavyId | statusId | projectileId | applyId |
|---|---|---|---|---|---|---|
| 5 | 1 | 高爆火箭弹 | 1 | NULL | 6 | NULL |
| 6 | 2 | 集束火箭弹 | 1 | 4 | 6 | 4 |
| 7 | 3 | 燃烧火箭弹 | 1 | 2 | 6 | 1 |
| 8 | 4 | EMP火箭弹 | 1 | 6 | 6 | 1 |
| 9 | 5 | 高爆榴弹 | 2 | NULL | 7 | NULL |
| 10 | 6 | 破片榴弹 | 2 | 4 | 3 | 4 |
| 11 | 7 | 烟雾榴弹 | 2 | NULL | 7 | NULL |
| 12 | 8 | 震撼榴弹 | 2 | 1 | 7 | 1 |
| 13 | 9 | 治疗榴弹 | 2 | NULL | 7 | NULL |
| 14 | 10 | 穿甲弩箭 | 3 | NULL | NULL | NULL |
| 15 | 11 | 爆炸弩箭 | 3 | NULL | NULL | NULL |
| 16 | 12 | 侦察弩箭 | 3 | 5 | NULL | 1 |
| 17 | 13 | 毒气弩箭 | 3 | 3 | NULL | 3 |
| 18 | 14 | 铝热弩箭 | 3 | 2 | NULL | 1 |

### 技能本体|SkillBody

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 技能名称 |
| C | cs | int | leftMode | 左键模式 |
| D | cs | int | rightMode | 右键模式 |
| E | c | String | left | 左键提示 |
| F | c | String | right | 右键提示 |
| G | cs | int | durable | 使用耐久 |
| H | cs | int | autoRecall | 缺电收回 |
| I | cs | float | maxDurability | 本体耐久上限 |
| J | cs | float | deposit | 激活预付（点） |
| K | cs | int | deployId | 部署投射规则 |
| L | cs | float | speed | 最大速度（米／秒） |
| M | cs | float | acceleration | 加速度（米／秒²） |
| N | cs | float | delay | 反应延迟（秒） |
| O | cs | float | offset | 跟随距离（米） |
| P | cs | float | leash | 最大偏离距离（米） |

| Excel row | sn | name | leftMode | rightMode | left | right | durable | autoRecall | maxDurability | deposit | deployId | speed | acceleration | delay | offset | leash |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 护盾发生器 | 1 | 1 | 手持护盾 | 投掷部署 | 1 | 0 | 300 | 40 | 5 | NULL | NULL | NULL | NULL | NULL |
| 6 | 2 | 破门锤 | 2 | 2 | 选定挥击 | 前方脚下挥击 | 0 | 0 | NULL | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 7 | 3 | 平台 | 3 | 1 | 手持发放 | 投掷部署 | 1 | 1 | 120 | 25 | 5 | NULL | NULL | NULL | NULL | NULL |
| 8 | 4 | 炮塔 | 4 | 1 | 肩炮 | 投掷部署 | 1 | 1 | 150 | 30 | 5 | NULL | NULL | NULL | NULL | NULL |
| 9 | 5 | 无人机 | 5 | 3 | 跟随友方玩家 | 前往驻点 | 1 | 1 | 80 | 20 | NULL | 8 | 16 | 0.2 | 2 | 12 |
| 10 | 6 | 蜂巢 | 6 | 1 | 自身挂载 | 投掷部署 | 1 | 1 | 100 | 20 | 5 | NULL | NULL | NULL | NULL | NULL |

### 技能模组|SkillModule

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 模组名称 |
| C | cs | int | skillId | 技能 |
| D | cs | int | billing | 计费类型 |
| E | cs | int | cost | 生效耗电量 |
| F | cs | float | perAmount | 每档回复量 |
| G | cs | float | interval | 触发间隔（秒） |
| H | cs | float | rangeM | 作用距离（米） |
| I | cs | float | rightRangeM | 右键作用距离（米） |
| J | cs | int | statusId | 施加异常 |
| K | cs | int | applyId | 施加规则 |
| L | cs | float | hitMul | 隐身被命中倍率 |
| M | cs | float | blastRadius | 榴弹爆炸半径（米） |
| N | cs | float | safeFactor | 安全距离系数 |
| O | cs | int | itemId | 引用医疗效果 |
| P | cs | int[] | interceptTypes | 可拦截类别 |

| Excel row | sn | name | skillId | billing | cost | perAmount | interval | rangeM | rightRangeM | statusId | applyId | hitMul | blastRadius | safeFactor | itemId | interceptTypes |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 大型护盾模组 | 1 | 0 | 0 | NULL | NULL | NULL | NULL | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 6 | 2 | 烈焰护盾模组 | 1 | 1 | 8 | NULL | NULL | 4 | 4 | 2 | 2 | NULL | NULL | NULL | NULL | NULL |
| 7 | 3 | 闪光护盾模组 | 1 | 1 | 6 | NULL | NULL | 6 | 6 | 1 | 2 | NULL | NULL | NULL | NULL | NULL |
| 8 | 4 | 反击护盾模组 | 1 | 1 | 3 | NULL | 0.5 | 5 | 5 | 4 | 4 | NULL | NULL | NULL | NULL | NULL |
| 9 | 5 | 救护模组 | 2 | 1 | 8 | NULL | NULL | 2 | NULL | NULL | NULL | NULL | NULL | NULL | 5 | NULL |
| 10 | 6 | 高爆模组 | 2 | 1 | 10 | NULL | NULL | 2 | NULL | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 11 | 7 | 打桩模组 | 2 | 1 | 8 | NULL | NULL | 2 | NULL | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 12 | 8 | 震撼模组 | 2 | 1 | 6 | NULL | NULL | 2 | NULL | 1 | 2 | NULL | NULL | NULL | NULL | NULL |
| 13 | 9 | 维修平台模组 | 3 | 3 | 10 | 20 | NULL | 7 | 6 | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 14 | 10 | 医疗平台模组 | 3 | 3 | 10 | 20 | NULL | 7 | 6 | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 15 | 11 | 肾上腺素平台模组 | 3 | 1 | 10 | NULL | NULL | 7 | 6 | NULL | NULL | NULL | NULL | NULL | 7 | NULL |
| 16 | 12 | 净化平台模组 | 3 | 1 | 5 | NULL | NULL | 7 | 6 | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 17 | 13 | 火焰炮塔模组 | 4 | 2 | 4 | NULL | NULL | 5 | 5 | 2 | 3 | NULL | NULL | NULL | NULL | NULL |
| 18 | 14 | 步枪炮塔模组 | 4 | 2 | 2 | NULL | NULL | 20 | 20 | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 19 | 15 | 狙击炮塔模组 | 4 | 1 | 8 | NULL | 3 | 36 | 36 | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 20 | 16 | 榴弹炮塔模组 | 4 | 1 | 12 | NULL | 3 | 23 | 23 | NULL | NULL | NULL | 3 | 1.2 | NULL | NULL |
| 21 | 17 | 幻影无人机模组 | 5 | 2 | 3 | NULL | NULL | 6 | 6 | NULL | NULL | 0.65 | NULL | NULL | NULL | NULL |
| 22 | 18 | 攻击无人机模组 | 5 | 2 | 2 | NULL | NULL | 15 | 15 | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 23 | 19 | 轰炸无人机模组 | 5 | 1 | 20 | NULL | 5 | 12 | 12 | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 24 | 20 | 侦察无人机模组 | 5 | 1 | 5 | NULL | 4 | 15 | 15 | 5 | 2 | NULL | NULL | NULL | NULL | NULL |
| 25 | 21 | 维修无人机模组 | 5 | 3 | 10 | 20 | NULL | 7 | 7 | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 26 | 22 | 诱饵蜂巢模组 | 6 | 2 | 1 | NULL | NULL | 4 | 4 | NULL | NULL | NULL | NULL | NULL | NULL | NULL |
| 27 | 23 | 陷阱蜂巢模组 | 6 | 1 | 3 | NULL | 1 | 8 | 8 | 4 | 2 | NULL | NULL | NULL | NULL | NULL |
| 28 | 24 | ADS蜂巢模组 | 6 | 1 | 15 | NULL | 0.5 | 6 | 6 | NULL | NULL | NULL | NULL | NULL | NULL | 1,2,3 |

## 04_命中与效果_数据表.xlsx

SHA-256: `680d3876e0ac54c9107cb548ea09d180a6f7467ece306fe4f64a0b268007a68d`

### 受击区域|HitZone

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | owner | 受击对象 |
| C | cs | int | priority | 判定顺序 |
| D | cs | float | sizeMin | 内半径（米） |
| E | cs | float | sizeMax | 外半径（米） |
| F | cs | int | pelletScale | 霰弹部位倍率 |

| Excel row | sn | owner | priority | sizeMin | sizeMax | pelletScale |
|---|---|---|---|---|---|---|
| 5 | 1 | 1 | 1 | -0.08 | 0.22 | 2 |
| 6 | 2 | 1 | 2 | 0.08 | 0.38 | 1 |
| 7 | 3 | 1 | 3 | 0.05 | 0.35 | 1 |
| 8 | 4 | 1 | 4 | 0 | 0.3 | 1 |
| 9 | 5 | 2 | 1 | 0.08 | 0.35 | 1 |

### 投射规则|Projectile

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | bounce | 连续弹跳 |
| C | cs | int | track | 持续制导 |
| D | cs | int | eventType | 生效方式 |
| E | cs | float | fuseSec | 引信（秒） |
| F | cs | float | normalFactor | 法向恢复系数 |
| G | cs | float | tangentFactor | 切向保留系数 |
| H | cs | float | stopSpeed | 停止速度（米／秒） |
| I | cs | float | speed | 投射速度（米／秒） |

| Excel row | sn | bounce | track | eventType | fuseSec | normalFactor | tangentFactor | stopSpeed | speed |
|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 1 | 0 | 1 | 3 | 0.45 | 0.7 | 0.5 | 16 |
| 6 | 2 | 0 | 0 | 1 | 2 | NULL | NULL | NULL | 16 |
| 7 | 3 | 1 | 0 | 1 | 1.5 | 0.55 | 0.8 | 0.5 | 25 |
| 8 | 4 | 0 | 1 | 2 | NULL | NULL | NULL | NULL | 36 |
| 9 | 5 | 0 | 0 | 3 | NULL | NULL | NULL | NULL | 14 |
| 10 | 6 | 0 | 0 | 2 | NULL | NULL | NULL | NULL | 36 |
| 11 | 7 | 0 | 0 | 2 | NULL | NULL | NULL | NULL | 25 |

### 异常效果|StatusEffect

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | targetMask | 生效对象 |
| C | cs | int | cap | 异常值上限 |
| D | cs | int | cleanse | 可净化 |
| E | cs | float | decay | 基础衰减／秒 |
| F | cs | float | movingFactor | 移动衰减倍率 |
| G | cs | float | maxDps | 满值伤害／秒 |
| H | cs | float | immuneSec | 对应免疫（秒） |
| I | cs | float | accuracyMul | 满值准确度倍率 |
| J | cs | float | moveMul | 满值移速倍率 |
| K | cs | float | hitMul | 满值被命中倍率 |

| Excel row | sn | targetMask | cap | cleanse | decay | movingFactor | maxDps | immuneSec | accuracyMul | moveMul | hitMul |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 1 | 100 | 0 | 25 | 1 | NULL | NULL | 0.4 | 0.5 | NULL |
| 6 | 2 | 3 | 100 | 0 | 20 | 1.5 | 12 | NULL | NULL | NULL | NULL |
| 7 | 3 | 1 | 100 | 1 | 15 | 1 | 8 | 3 | 0.75 | NULL | NULL |
| 8 | 4 | 1 | 100 | 1 | 15 | 0.5 | 10 | 3 | NULL | NULL | NULL |
| 9 | 5 | 1 | 100 | 0 | 15 | 1 | NULL | NULL | NULL | NULL | 1.5 |
| 10 | 6 | 2 | 100 | 0 | 20 | 1 | 30 | NULL | NULL | NULL | NULL |

### 异常施加|StatusApply

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | event | 施加时机 |
| C | cs | float | amount | 异常增加量 |

| Excel row | sn | event | amount |
|---|---|---|---|
| 5 | 1 | 1 | 90 |
| 6 | 2 | 1 | 30 |
| 7 | 3 | 2 | 30 |
| 8 | 4 | 3 | 10 |

### 燃烧穿深|BurnPenetration

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | lower | 不含下界 |
| C | cs | int | upper | 含上界 |
| D | cs | int | pen | 穿深等级 |

| Excel row | sn | lower | upper | pen |
|---|---|---|---|---|
| 5 | 1 | 0 | 20 | 1 |
| 6 | 2 | 20 | 40 | 2 |
| 7 | 3 | 40 | 60 | 3 |
| 8 | 4 | 60 | 80 | 4 |
| 9 | 5 | 80 | 100 | 5 |

## 05_物资与配给_数据表.xlsx

SHA-256: `e1eb7992ced871c5a117a20287dbdd6fbfd861a63dd10b6215faf6af9a5f7c2b`

### 物资规格|Resource

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 物资名称 |
| C | cs | int | width | 宽（格） |
| D | cs | int | height | 高（格） |
| E | cs | int | stack | 堆叠上限 |
| F | cs | int | cap | 携带上限 |
| G | cs | int | digits | 数量小数位 |

| Excel row | sn | name | width | height | stack | cap | digits |
|---|---|---|---|---|---|---|---|
| 5 | 1 | 霰弹 | 1 | 1 | 24 | 48 | 0 |
| 6 | 2 | 手枪弹 | 1 | 1 | 90 | 180 | 0 |
| 7 | 3 | 小口径步枪弹 | 1 | 1 | 120 | 240 | 0 |
| 8 | 4 | 大口径步枪弹 | 1 | 1 | 60 | 120 | 0 |
| 9 | 5 | 重武器弹药 | 1 | 1 | 25 | 100 | 0 |
| 10 | 6 | 技能电池 | 1 | 1 | 25 | 100 | 2 |
| 11 | 7 | NULL | 1 | 1 | 2 | NULL | 0 |
| 12 | 8 | NULL | 1 | 1 | 2 | NULL | 0 |
| 13 | 9 | NULL | 1 | 2 | 1 | NULL | 0 |

### 配给商品|SupplyOffer

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 商品分类 |
| C | cs | int[] | resourceIds | 可选物资编号 |
| D | cs | float | ratio | 每份容量比例 |
| E | cs | int | count | 每份数量 |
| F | cs | int | price | 每份价格（点） |

| Excel row | sn | name | resourceIds | ratio | count | price |
|---|---|---|---|---|---|---|
| 5 | 1 | 普通弹药 | 1,2,3,4 | 0.25 | NULL | 4 |
| 6 | 2 | 重武器弹药 | 5 | NULL | 25 | 10 |
| 7 | 3 | 技能电池 | 6 | NULL | 25 | 8 |
| 8 | 4 | 投掷物 | 7 | NULL | 1 | NULL |
| 9 | 5 | 医疗物品 | 8,9 | NULL | 1 | NULL |

### 投掷物|Throwable

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 投掷物名称 |
| C | c | String | tip | 背包提示 |
| D | cs | int | resourceId | 物资规格 |
| E | cs | int | group | 组别 |
| F | cs | int | priority | 选取顺序 |
| G | cs | int | projectileId | 投射规则 |
| H | cs | int | statusId | 异常 |
| I | cs | int | applyId | 施加规则 |
| J | cs | int | price | 单价（点） |

| Excel row | sn | name | tip | resourceId | group | priority | projectileId | statusId | applyId | price |
|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 高爆手雷 | 造成范围伤害，越靠近爆心伤害越高。 | 7 | 1 | 1 | 1 | NULL | NULL | 6 |
| 6 | 2 | 破片手雷 | 向四周释放破片，造成流血。 | 7 | 1 | 2 | 1 | 4 | 4 | 6 |
| 7 | 3 | EMP手雷 | 持续损伤范围内的技能装置。 | 7 | 2 | 6 | 2 | 6 | 1 | 8 |
| 8 | 4 | 燃烧手雷 | 点燃地面，使区域内的目标燃烧。 | 7 | 2 | 3 | 2 | 2 | 3 | 8 |
| 9 | 5 | 震撼手雷 | 降低敌人的移动速度和准确度。 | 7 | 2 | 4 | 1 | 1 | 1 | 8 |
| 10 | 6 | 毒气手雷 | 释放毒气，使敌人持续损失生命并降低准确度。 | 7 | 2 | 5 | 2 | 3 | 3 | 8 |
| 11 | 7 | 烟雾手雷 | 释放烟幕，遮蔽视野。 | 7 | 3 | 8 | 1 | NULL | NULL | 5 |
| 12 | 8 | 扫描脉冲手雷 | 扫描附近敌人，使其暴露。 | 7 | 3 | 7 | 2 | 5 | 1 | 8 |

### 医疗物品|MedicalItem

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 医疗物品名称 |
| C | c | String | tip | 背包提示 |
| D | cs | int | resourceId | 物资规格 |
| E | cs | int | price | 单价（点） |
| F | cs | int | healNow | 即时治疗（点） |
| G | cs | float | useSec | 使用时间（秒） |
| H | cs | float | armor | 护甲变化（点） |
| I | cs | float | durationSec | 持续时间（秒） |
| J | cs | float | hpPerSec | 每秒治疗（点） |
| K | cs | float | radiusM | 治疗半径（米） |

| Excel row | sn | name | tip | resourceId | price | healNow | useSec | armor | durationSec | hpPerSec | radiusM |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 | 1 | 护甲维修包 | 修复基础护甲。 | 8 | 4 | 0 | 3 | 50 | NULL | NULL | NULL |
| 6 | 2 | 护甲镀层包 | 获得随时间减少的额外护甲。 | 9 | 10 | 0 | 3 | 60 | 8 | NULL | NULL |
| 7 | 3 | 急救包 | 立即回复生命。 | 8 | 6 | 60 | 2.5 | NULL | NULL | NULL | NULL |
| 8 | 4 | 回复针剂 | 持续回复生命，受击不会中断。 | 8 | 5 | 0 | 1 | NULL | 8 | 8 | NULL |
| 9 | 5 | 治疗喷雾 | 在地面形成治疗区域，持续治疗范围内的友军。 | 9 | 12 | 0 | 1.5 | NULL | 8 | 10 | 3 |
| 10 | 6 | 净化针剂 | 回复少量生命，清除流血和中毒并短暂免疫。 | 8 | 5 | 10 | 1 | NULL | NULL | NULL | NULL |
| 11 | 7 | 肾上腺素针剂 | 回复少量生命。生效期间受到的生命伤害延后扣除。 | 8 | 8 | 10 | 1 | NULL | 8 | NULL | NULL |

### 医疗选择|MedicalPriority

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | branch | 判断类型 |
| C | cs | int[] | itemIds | 选取顺序 |
| D | cs | int | nextType | 缺货处理 |

| Excel row | sn | branch | itemIds | nextType |
|---|---|---|---|---|
| 5 | 1 | 1 | 6 | 1 |
| 6 | 2 | 2 | 3,4,5,6,7 | 2 |
| 7 | 3 | 3 | 1,2 | 3 |

### 空中支援|AirSupport

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 支援按钮文字 |
| C | cs | int | actionType | 支援类型 |
| D | cs | int[] | throwableIds | 可投手雷 |
| E | cs | float | batteryCost | 信标耗电（点） |

| Excel row | sn | name | actionType | throwableIds | batteryCost |
|---|---|---|---|---|---|
| 5 | 1 | 空中投掷 | 1 | 1,2,3,4,5,6,7,8 | NULL |
| 6 | 2 | 补给投放 | 2 | NULL | NULL |
| 7 | 4 | 诱饵信标 | 3 | NULL | 10 |

## 06_互动与提示_数据表.xlsx

SHA-256: `317615ca6ce707438d32c7d577d89ae401ff1a678419b93014f15f2427d1ad1a`

### 互动类型|Interaction

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | c | String | name | 互动提示 |
| C | cs | int | modeId | 执行方式 |
| D | cs | int | quizId | 答题流程 |
| E | cs | int | retain | 保留完成段 |
| F | cs | float | readSec | 读条时长（秒） |
| G | cs | int | breakHit | 直接受伤中断 |

| Excel row | sn | name | modeId | quizId | retain | readSec | breakHit |
|---|---|---|---|---|---|---|---|
| 5 | 1 | 解码终端 | 3 | 2 | 1 | NULL | 1 |
| 6 | 2 | 打开补给箱 | 1 | NULL | 0 | NULL | 0 |
| 7 | 3 | 调查 | 4 | NULL | 0 | 2 | 1 |
| 8 | 4 | 确认任务 | 2 | NULL | 0 | 2 | 1 |
| 9 | 5 | 强化重武器 | 5 | NULL | 0 | 3 | 1 |
| 10 | 6 | 答题开箱 | 3 | 1 | 0 | NULL | 1 |

### 答题流程|QuizFlow

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | cs | int | sn | SN |
| B | cs | int | segments | 分段数量 |
| C | cs | int[] | seconds | 分段读条时间（秒） |
| D | cs | int[] | answers | 分段答对题数 |
| E | cs | int | wrongType | 答错方式 |
| F | cs | int | stopMask | 中断事件 |

| Excel row | sn | segments | seconds | answers | wrongType | stopMask |
|---|---|---|---|---|---|---|
| 5 | 1 | 1 | 4 | 1 | 1 | 15 |
| 6 | 2 | 2 | 4,4 | 1,1 | 1 | 15 |

### 状态反馈|HudFeedback

| Column | Scope | Type | Field | Description |
|---|---|---|---|---|
| A | c | int | sn | SN |
| B | c | String | text | 提示文案 |

| Excel row | sn | text |
|---|---|---|
| 5 | 1 | 此处无法部署 |
| 6 | 2 | 电池不足，无法展开 |
| 7 | 3 | 护盾仍在，额外效果缺电 |
| 8 | 5 | 电池已满或背包空间不足 |
| 9 | 6 | 没有可用的医疗物品 |
| 10 | 7 | 投掷路线受阻 |
| 11 | 8 | 重武器已强化 |
