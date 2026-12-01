# P2.4 会员档案 —— 1:1 迁移对比清单

> 状态：**用户已于 2026-12-01 按 D-026 确认“按建议执行 + 先完整迁移功能”；清单已获确认，进入编码。**
> 依据：`docs/DECISIONS.md` D-022（后端业务功能 1:1 复刻、逐功能对比清单、禁止未授权精简）、D-025（1:1 范围限定后端业务功能；UI 按当前 WPF 统一风格）。
> 旧版来源全程只读：`D:\20_Projects\wanxiang-pos\money-pos`（Java/Vue，`v1.0.14` 源码基线）与真实备份 `D:\30_Data\WanxiangPOS-Dev\migration\MoneyPOS_备份_1796038956129.zip`。
> 真实备份导出的只读 SQL 副本：`D:\30_Data\WanxiangPOS-Dev\test\member-review\money_pos.sql`（48,386 行，不在 Git 仓库内）。

---

## 0. 阶段判断与前置结论

用户表述为“可以进入 P3 / 会员档案切片”。按 `docs/CURRENT_PLAN.md`，P3 是普通收银交易闭环，前置依赖 P2 完整收口；会员档案属于 P2 尚未完成的纵向切片。因此本轮先执行 **P2.4 会员档案**，完成迁移对比清单并获确认后再编码；P3 收银闭环在 P2 收口后进入。

本清单坚持 D-022：先列清旧版行为，再谈新版实现；未获确认的差异一律标为“待确认”，不先实现后补说明。

---

## 1. 真实备份事实核对

备份 `flyway_schema_history` 已有 31 条成功记录，最高版本为 **V1.0.29**（`remove legacy cloud sync key id`）。这说明该文件虽来自用户所称 v1.0.14 运行机，但数据库脚本已升级到源码基线中的 V1.0.29；会员档案审查以 **V1.0.29 表结构 + v1.0.14 业务源码** 为事实基线。

| 表 | 备份行数 | 关键约束 / 索引 | 与 P2.4 的关系 |
| --- | ---: | --- | --- |
| `ums_member` | 1,354 | 仅 `PRIMARY KEY(id)`；`code` / `phone` 均无数据库唯一约束 | 会员主档案，核心迁移表 |
| `ums_member_brand_level` | 1,463 | `PRIMARY KEY(id)`；`UNIQUE KEY uk_member_brand(member_id, brand)` | 会员 × 品牌等级矩阵，核心迁移表 |
| `ums_member_log` | 3,108 | `PRIMARY KEY(id)`；`idx_member_id`；`idx_member_type_time(member_id, type, create_time DESC)` | 会员余额/券变动流水，核心迁移表；P4 继续追加权益流水 |
| `ums_member_merge` | 0 | `PRIMARY KEY(id)`；`uk_member_merge_no(merge_no)`；`uk_member_merge_source(source_member_id)`；`idx_member_merge_target_time(target_member_id, create_time)` | 会员合并审计；合并业务按正式计划属 P4，但删除守卫需要识别已合并来源 |
| `ums_recharge_order` | 有数据（行数待精确复核） | 充值单 | 删除守卫读取；业务实现属 P4 |
| `pos_member_level` | 0 | 全局等级表 | 当前实际使用 `ums_member_brand_level` + `sys_dict_detail(memberType)`；P2.2 已建 `member_level` |
| `pos_sku_level_price` | 1,465 | SKU 等级价 | P2.2 已迁移，本切片只读复用，不重写 |
| `sys_dict_detail`（`memberType`） | 11 个等级码 | `LY_HG`、`LY_VIP`、`WY_TS`、`WY_ZS`、`WY_HG`、`WY_JG`、`AM_VIP1`、`AM_VIP2`、`AM_VIP3`、`INNER`、`WY_ZD` | P2.2 已建 `member_level` 维护页，但尚无种子数据 |
| `sys_permission` | — | `umsMember:list/add/edit/del` 四个权限码 | 需映射到新版 `PermissionCatalog` |
| `ums_member` 的 `level_id` | 样例为 NULL | 旧版实体保留字段，但档案 CRUD/查询代码不使用 | 建议保留为 P6 对账字段，不参与 P2.4 业务（已确认 D-026） |

真实备份中 `ums_member_brand_level.level_code` 存在字典外代码：`HJ_VIP`、`BJ_VIP`、`AM_VIP` 等；`sys_dict_detail(memberType)` 中却没有这些精确 code。旧版行为是“保存时不校验字典，展示时查字典，查不到就原样显示 code”。这一行为必须在 P2.4/P6 明确保留或确认修复。

---

## 2. 范围与边界

| # | 旧版功能 | 新版计划 | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 1 | 会员档案新增/编辑/详情/分页查询/逻辑删除 | 纳入 P2.4 | 核心档案能力 | 已确认（D-026） |
| 2 | 多品牌等级矩阵挂载、双擎翻译（品牌 ID→品牌名、等级 code→中文名） | 纳入 P2.4 | 与 P2.2 商品等级价矩阵共享 `member_level`，不重新设计 | 已确认（D-026） |
| 3 | 下载导入模板、导入老会员、一键导出资产 | 纳入候选范围 | 旧版会员档案工具栏按钮；导入/导出涉及余额、券、满减券与 P4 表，需确认最小表策略 | 已确认（D-026） |
| 4 | 会员流水 `GET /ums/member-log` 原始分页查询 | 纳入候选范围 | 旧版会员档案相关日志页；聚合资产权益历史 `asset-benefit-history` 属 P4 | 已确认（D-026） |
| 5 | 重复会员合并预览/执行 | 纳入候选范围 | 旧版位于会员档案页，但 `CURRENT_PLAN.md` 明确把 `MemberMergeCommandService` 列入 P4；需确认是否提前到 P2.4 | 已确认（D-026） |
| 6 | 沉睡会员、消费/余额/频次 Top50、会员商品 Top20 | 纳入候选范围 | 旧版会员档案接口，依赖订单表；订单表属 P3，P2.4 只能按等价语义设计或延后 | 已确认（D-026） |
| 7 | 会员业务办理：充值余额、直充会员券、发满减券、充值红冲 | 不纳入 P2.4，留给 P4 | `CURRENT_PLAN.md` P4 明确继承 `UmsMemberRechargeService`；旧版按钮在会员档案行内，但业务属资产域 | 已确认（D-026） |
| 8 | 权益中心入口、`QUANTITY/AMOUNT/TARGET`、资产权益聚合历史、单据详情弹窗 | 不纳入 P2.4，留给 P3/P4/P5 | 正式计划分阶段边界；本切片只保留操作入口占位 | 已确认（D-026） |
| 9 | 云同步 Outbox `markUpsert` / `markTombstone` | 不纳入 P2.4 实现，P5 接入 | P2.1/P2.2 已完成相关边界记录；P2.4 只在对比清单登记触发点 | 已确认（D-026） |

---

## 3. 数据库表与字段映射

### 3.1 `ums_member` → `member_profile`（表名按本清单实现）

| 旧版字段 | 新版计划字段 | 转换规则与业务等价性 |
| --- | --- | --- |
| `id bigint` | `id INTEGER` | 保留历史主键；技术适配为 SQLite INTEGER |
| `code varchar(24)` | `code TEXT` | 8 位随机数字；应用内循环查重；不新增数据库唯一索引（已确认 D-026） |
| `name varchar(24)` | `name TEXT` | 新增/编辑必填；保留原值，不截断到不同长度 |
| `type varchar(10)` | `type TEXT` | 旧版 DTO 必填；旧版前端新增固定 `MEMBER`；保留字段 |
| `phone varchar(24)` | `phone TEXT` | 后端仅非空；旧版前端正则 `/^1[3-9]\d{9}$/`；无唯一约束 |
| `balance decimal(10,2)` | `balance INTEGER` | ×100 定点存储；`MidpointRounding.AwayFromZero`；删除守卫按“非 0”判断 |
| `coupon decimal(15,2)` | `coupon INTEGER` | ×100 定点存储；旧版编辑接口可写该字段，详情/列表展示 |
| `province/city/district/address` | 同名 `TEXT` | 旧版 DDL 有字段，CRUD DTO 也有字段，但前端表单未暴露；历史数据保留 |
| `consume_amount decimal(12,2)` | `consume_amount INTEGER` | ×100；统计与排行使用 |
| `consume_coupon decimal(12,2)` | `consume_coupon INTEGER` | ×100；列表/详情展示 |
| `consume_times / cancel_times int` | 同名 `INTEGER` | 次数统计与排行使用 |
| `remark varchar(255)` | `remark TEXT` | 新增/编辑必填校验为最长 255 |
| `deleted tinyint(1)` | `deleted INTEGER` | 逻辑删除；不做物理删除；无独立“停用”状态位 |
| `create_by/create_time/update_by/update_time` | 同名 `TEXT/TEXT` | 保留历史审计时间；新版写入操作人取 `CurrentUserSession` |
| `tenant_id` | 不迁移 | D-017 单店去租户；导入时校验租户唯一 |
| `level_id bigint` | `legacy_level_id INTEGER?` | 旧版 CRUD 不使用；保留兼容，不参与业务（已确认 D-026） |
| `last_visit_time` | `last_visit_time TEXT?` | 沉睡会员判定使用；营业地本地时间语义 |
| `merged_to_member_id / merged_time` | 同名 | 合并来源标记；合并业务已确认纳入 P2.4 |

### 3.2 会员等级与关联表

| 旧版表 | 新版计划表 | 转换规则与业务等价性 |
| --- | --- | --- |
| `ums_member_brand_level(id, member_id, brand, level_code, create_time, update_time, tenant_id)` | `member_brand_level`（表名按本清单实现） | `brand` 实际保存品牌 ID 字符串；保留 `(member_id, brand)` 唯一；保存时不校验等级是否在 `member_level` 或品牌开放等级内，与旧版一致；`tenant_id` 去除 |
| `sys_dict_detail(type=memberType)` | 已由 P2.2 `member_level` 承接 | P2.4 不重建字典；展示时 code 转大写查字典，查不到原样显示；字典外历史 code 是否补 seed 已确认（D-026） |
| `pos_member_level` | 已由 P2.2 `member_level` 承接 | 备份为空表；当前实际等级来源为 `ums_member_brand_level` |
| `pos_sku_level_price` | 已由 P2.2 `sku_level_price` 承接 | P2.4 不改动商品等级价，仅复用等级字典 |

### 3.3 会员流水与合并审计

| 旧版表 | 新版计划表 | 转换规则与业务等价性 |
| --- | --- | --- |
| `ums_member_log(id, member_id, member_name, member_phone, type, operate_type, amount, after_amount, remark, create_by, create_time, tenant_id, order_no, real_amount)` | `member_log`（表名按本清单实现） | 金额 ×100；保留姓名/手机号快照与 `order_no`；索引 `member_id`、`type`、`create_time` 对齐；P4 继续向同表追加权益类型流水 |
| `ums_member_merge(id, merge_no, source_member_id, target_member_id, reason, source_balance_before, target_balance_before, transferred_balance, transferred_unused_coupon_count, status, operator_name, create_time, complete_time, tenant_id)` | `member_merge`（表名按本清单实现） | 金额 ×100；`merge_no` / `source_member_id` 唯一；状态 `PENDING→COMPLETED`；`tenant_id` 去除 |
| `pos_member_coupon`、`ums_recharge_order`、`ums_member_quantity_right`、`ums_member_amount_right`、`ums_member_target_plan` | 依赖 P4 表 | 旧版删除守卫和合并/导入都会读取这些表；P2.4 若完整复刻必须决定是创建最小兼容表，还是延后相关能力（已确认 D-026） |

---

## 4. 后端行为对比

### 4.1 分页查询与详情

| # | 旧版行为 | 新版实现 | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.1.1 | `GET /ums/member`：`umsMember:list`；`code` 精确、`name` 模糊、`phone` 模糊、`type` 精确；仅 `deleted=false` | 计划实现 `MemberManagementService.ListAsync`，Application 层校验 `member.view` | 权限码映射已确认（D-026） | 已确认（D-026） |
| 4.1.2 | 默认按 `update_time DESC`；可按白名单 `consumeAmount/consumeTimes/cancelTimes` 排序，排序串直接 `last()` 拼接 | 同排序语义，但改为参数化映射，不拼接原始 SQL | 技术适配：防止 SQL 注入，业务结果相同 | 已确认（D-026） |
| 4.1.3 | 分页结果附带 `voucherCount` = `pos_member_coupon` 中 `status=UNUSED` 的张数 | 同口径；需要 `member_coupon` 最小表或 P4 表就绪 | 跨阶段依赖已确认（D-026） | 已确认（D-026） |
| 4.1.4 | 批量翻译品牌 ID→品牌名、等级 code→中文名，查不到显示 `未知品牌(ID)` / 原 code | 同语义，使用 P2.2 `product_brand` 与 `member_level` | 技术适配：数据源表名不同，输出语义相同 | 已确认（D-026） |
| 4.1.5 | `GET /ums/member/{id}` 返回详情；不检查 `deleted`，查不到抛“会员不存在” | 同行为 | 无差异 | 已确认（D-026） |
| 4.1.6 | `GET /ums/member/top20Goods?memberId`：订单状态 `PAID/PARTIAL_REFUNDED/REFUNDED/RETURN`，按 `(quantity - return_quantity)` 汇总，`HAVING > 0`，Top20 | 同 SQL 语义；订单表结构待 P3 定义，本切片不提前建完整订单业务 | 跨阶段依赖已确认（D-026） | 已确认（D-026） |

### 4.2 新增、编辑、删除

| # | 旧版行为 | 新版实现 | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.2.1 | 新增：`name/type/phone` 必填，`remark` 最长 255；`balance/coupon` 强制清零 | 同校验与清零 | 无差异 | 已确认（D-026） |
| 4.2.2 | 卡号 `RandomUtil.randomNumbers(8)`，循环查重（含已删会员）；数据库无唯一索引 | 同规则，建议不新增唯一索引 | 是否保留并发风险已确认（D-026） | 已确认（D-026） |
| 4.2.3 | 新增/编辑后先删后插 `ums_member_brand_level`；空等级不写入；不校验等级是否属于品牌 | 同行为 | 无差异 | 已确认（D-026） |
| 4.2.4 | 编辑：`selectById` 不排除已删；DTO 包含 `coupon`，`BeanUtil.copyProperties` 会写回券额；旧版前端默认表单带 `coupon:0`，因此普通编辑可能把券额清零 | 计划 1:1 保留服务层可写 `coupon` 的行为；WPF 表单是否暴露/是否继续发送 0 需确认 | 疑似旧版缺陷；D-022 禁止擅自修复 | 已确认（D-026） |
| 4.2.5 | 编辑不存在抛“会员不存在或已被删除” | 同文案 | 无差异 | 已确认（D-026） |
| 4.2.6 | 删除：`DELETE /ums/member` 接收 ID 集合；空集合直接返回；逻辑删除；不物理删除 | 同行为 | 无差异 | 已确认（D-026） |
| 4.2.7 | 删除守卫按顺序检查：余额或券非 0；充值单或会员流水；会员券记录；品牌等级记录；数量/金额权益或 TARGET 计划；订单记录 | 同检查项与顺序，错误文案一致 | P4 表依赖已确认（D-026） | 已确认（D-026） |
| 4.2.8 | 守卫函数名为 `positive`，但判断是 `compareTo(ZERO) != 0`，负数余额/券同样阻止删除 | 按旧版复刻“非 0 阻止” | D-022：不修正旧版命名/行为 | 已确认（D-026） |
| 4.2.9 | 拒绝文案：“会员“{id}”不能删除：{reason}；请保留档案或使用会员合并” | 同文案 | 无差异 | 已确认（D-026） |
| 4.2.10 | 新增/编辑/删除均写云同步 Outbox | P2.4 只登记触发点，不实现发布端 | P5 边界 | 已确认（D-026） |

### 4.3 沉睡会员、排行榜、导入导出

| # | 旧版行为 | 新版实现 | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.3.1 | `GET /ums/member/dormant?days`：`days<=0` 抛“天数参数异常”；`last_visit<=now-days` 或（`last_visit IS NULL` 且 `create_time<=now-days`）；按消费金额倒序；`LIMIT 100` | 同规则 | 无差异 | 已确认（D-026） |
| 4.3.2 | `rank/consume`、`rank/balance`、`rank/frequency`：未删除会员 Top50 | 同规则 | 无差异 | 已确认（D-026） |
| 4.3.3 | 模板固定 5 列 + 动态 `[品牌特权] {品牌名}`；等级列为中文下拉；sheet `会员数据填写区`；文件名 `智能会员导入模板.xlsx` | WPF 导出 XLSX，表名/列名/下拉选项一致 | 技术适配：Excel 库不同 | 已确认（D-026） |
| 4.3.4 | 导入读取列 0~4：姓名、手机、余额、券、满减券张数；缺姓名或手机跳过并计数；`type=MEMBER`，消费统计清零 | 同规则 | 无差异 | 已确认（D-026） |
| 4.3.5 | 导入后端只检查非空，不校验手机号正则；数值格式非法抛异常并整体回滚，无逐行错误清单 | 同行为 | 与前端正则的关系已确认（D-026） | 已确认（D-026） |
| 4.3.6 | 按手机号查已存在会员；命中则余额/券累加、`deleted=false` 复活、品牌等级“旧值保留 + 导入值覆盖”、未出现品牌保留；未命中则 8 位卡号后插入 | 同行为 | 无差异；重复导入累加无幂等键属旧版行为 | 已确认（D-026） |
| 4.3.7 | 导入满减券固定 `ruleId=1`，按张数插 `UNUSED`；写 `IMPORT` 的 BALANCE/COUPON/VOUCHER 日志 | 同行为；需要 `member_coupon` 最小表 | P4 表依赖已确认（D-026） | 已确认（D-026） |
| 4.3.8 | 导入返回战报：新增 X、更新 Y、跳过 Z | 同文案 | 无差异 | 已确认（D-026） |
| 4.3.9 | 一键导出取全量会员，**包含已删除**；字段为姓名/手机/余额/券/未使用满减券数/各品牌中文等级；sheet `老会员数据`；文件名 `门店全量会员资产大表.xlsx` | 同范围与列序 | 包含已删除属旧版行为，D-022 下不擅自过滤 | 已确认（D-026） |

### 4.4 会员流水与合并

| # | 旧版行为 | 新版实现 | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 4.4.1 | `GET /ums/member-log`：可按手机号预查 ID（查不到置 -1）、`memberId/type/operateType` 过滤、`create_time DESC` 分页 | 计划实现同口径查询 | 无差异 | 已确认（D-026） |
| 4.4.2 | `GET /ums/member/logs` 与 `/asset-benefit-history` 是聚合资产权益历史，含 QUANTITY/AMOUNT/TARGET/TRADE_DOCUMENT | 不在 P2.4 实现，留 P4 | 正式计划边界 | 已确认（D-026） |
| 4.4.3 | 合并预览要求两个不同有效会员；返回双方摘要、来源订单数、来源未用券数、4 项 blockers；只读 | 计划同行为 | 归属 P2.4 或 P4 已确认（D-026） | 已确认（D-026） |
| 4.4.4 | 合并执行按 `merge_no=requestNo` 幂等；锁前后各查一次；按 ID 升序 `FOR UPDATE` 防死锁；重复来源拒绝 | SQLite 用写协调器 + 事务实现等价互斥 | 技术适配：无 `FOR UPDATE`，业务结果须相同 | 已确认（D-026） |
| 4.4.5 | 守卫：来源金额型券非 0、数量权益、金额权益、TARGET 计划均拒绝；来源或目标已删拒绝 | 同守卫 | P4 表依赖已确认（D-026） | 已确认（D-026） |
| 4.4.6 | 事务：插 PENDING 审计 → 未用满减券改挂目标 → 目标余额加来源余额 → 来源余额清零并逻辑删除、写合并字段 → 双向 BALANCE/MERGE 流水（余额非 0 才写）→ 审计 COMPLETED | 同步骤、同状态、同流水方向 | 无差异；归属已确认（D-026） | 已确认（D-026） |
| 4.4.7 | 回放仅校验 `source/target` 方向一致，不校验原因和金额 | 同行为 | D-022：不擅自加强 | 已确认（D-026） |
| 4.4.8 | 合并来源订单保持原归属；来源券额不转移，故被守卫拦截 | 同行为 | 无差异 | 已确认（D-026） |

### 4.5 权限映射

| 旧版权限码 | 新版计划权限码 | 差异与依据 | 状态 |
| --- | --- | --- | --- |
| `umsMember:list` | `member.view` | 菜单与全部查询/导出/日志读取统一用查看权限 | 已确认（D-026） |
| `umsMember:add` | `member.add` | 新增与导入使用新增权限 | 已确认（D-026） |
| `umsMember:edit` | `member.edit` | 编辑、合并、批量发券使用编辑权限 | 已确认（D-026） |
| `umsMember:del` | `member.delete` | 逻辑删除使用删除权限 | 已确认（D-026） |
| `umsMember:recharge` / `umsMember:void` | 不在 P2.4 映射，留 P4 | 充值与红冲属 P4 | 已确认（D-026） |
| `memberBenefit:*` | 不在 P2.4 映射，留 P4 | 权益中心属 P4 | 已确认（D-026） |

Application 层必须逐次校验权限；WPF 仅做菜单/按钮可见性，不作为最终权限边界。

---

## 5. 界面操作路径对比（仅作操作路径参考，D-025）

| # | 旧版操作路径 | 新版计划 | 差异与依据 | 状态 |
| --- | --- | --- | --- | --- |
| 5.1 | 会员档案工具栏：新增、修改、删除、下载模板、导入老会员、一键导出资产 | 同一操作集合，按当前 WPF 统一风格组织 | UI 颜色/样式/文字不逐字复刻；操作路径保留 | 已确认（D-026） |
| 5.2 | 快速定位：`MemberSmartSearch` 为 `el-select remote` + `remote-method`，**输入即搜**（Element Plus 默认 300ms 防抖），纯数字满 4 位（非数字 1 位）才请求 `/ums/member/pos-search`；候选下拉**紧贴输入框下方展开**，带 `default-first-option`，上下键导航、回车选当前项（未高亮时选第一条）、点击项经 `@change` 才按该会员 `code` 过滤表格；旧版后端 `PosServiceImpl.listMember` 仅按 `name like` 或 `phone like`，不查卡号、不排序、不截断 | 初版误取候选第一条导致同尾号会员只显示一个；第一次修正虽展示全部候选，但仍需回车/按钮触发且用浮动 Popup、不支持上下键。现已改为：输入即搜（300ms 防抖）、锚定输入框的浮层下拉（与输入框同宽、不参与布局、浮在档案列表之上）、上下键导航、回车/点击定位，后端去掉卡号匹配/排序/50 条截断 | 旧版源码逐行核对后按 D-022/D-026 完整复刻交互；控件按 D-025 用 WPF 统一风格 | 已修正（D-022） |
| 5.3 | 表格列：会员名称、手机号码、品牌身份、余额、会员券、满减券、操作 | 同信息项与列序 | 无差异 | 已确认（D-026） |
| 5.4 | 删除确认：“仅无业务数据的误建档案可删除，确认继续？” | 同确认语义 | 无差异 | 已确认（D-026） |
| 5.5 | 表单：会员名称、手机号码、备注；每个品牌一个等级下拉（普通零售客为空）；新增固定 `type=MEMBER` | 同字段与动态品牌等级下拉 | UI 风格按 WPF 统一 | 已确认（D-026） |
| 5.6 | 会员名称链接打开“全景画像”：消费画像 + 商品 Top20 + 资产权益变动 | P2.4 至少实现详情与 Top20 入口；资产权益聚合历史留 P4 | 已确认（D-026） | 已确认（D-026） |
| 5.7 | 行操作：业务办理（P4）、权益中心（P4）、合并（已确认 D-026）、删除 | P2.4 保留入口占位；合并是否在本切片实现已确认（D-026） | 已确认（D-026） | 已确认（D-026） |

---

## 6. 新版实现落点（确认后执行）

- `Domain`：`MemberProfile`、`MemberBrandLevel`、`MemberLog`、`MemberMerge` 实体与业务方法；`PermissionCatalog` 增加 4 个会员权限码。
- `Application`：`MemberManagementService` 覆盖列表/详情/新增/编辑/删除/沉睡/排行/Top20/导入/导出/模板/日志/合并（按最终范围），逐项做权限校验。
- `Infrastructure`：EF Core 配置与增量迁移（14 位时间戳），金额 ×100、时间本地语义、唯一索引与查询索引按本清单第 3 节；不重建 P1/P2.1/P2.2/P2.3 表、不覆盖门店档案与账号数据。
- `Desktop`：新增会员档案管理窗口，按当前 WPF 统一风格；操作路径、信息项、确认节点按第 5 节。
- `Tests`：领域规则、权限边界、删除守卫、导入累加/复活/覆盖、导出含已删、合并幂等与双向流水、SQLite 升级保留既有数据。
- 文档：确认后更新 `docs/MIGRATION_CONTRACT.md`、`docs/CURRENT_PLAN.md`、`docs/HANDOFF.md`；若产生新决策追加 `docs/DECISIONS.md`。

---

## 7. 用户裁决记录（D-026）

> 用户于 2026-12-01 确认“按建议的执行”，并补充：**先完整迁移旧版已有功能；调整功能与缺陷修正另立清单，迁移完成后再讨论**。这是生产在用项目的迁移，不是从零设计；新项目必须能导入原项目备份。除已明确不做的（如多租户）外，不预先排除旧版功能。

1. **P2.4 范围**：纳入旧版会员档案页全部档案类后端能力，含合并预览/执行、模板/导入/导出、沉睡/排行/Top20、原始日志查询。充值/红冲、权益中心、聚合资产权益历史与单据详情按正式计划留 P4/P5，不属于“不做”。
2. **跨阶段最小表**：授权创建 `member_coupon`、`recharge_order`、`member_quantity_right`、`member_amount_right`、`member_target_plan` 的最小结构，供删除守卫、导入发券与合并完整复刻使用；不提前实现充值/权益业务。
3. **手机号校验**：WPF 按旧版前端正则校验，服务端保持仅非空；后端加强正则列为迁移后修正候选 FIX-001。
4. **卡号唯一性**：保留 8 位随机 + 应用查重，不新增数据库唯一索引；并发风险列为 FIX-002。
5. **编辑写回券额**：保留旧版服务层语义；WPF 表单按旧版发送默认 `coupon:0` 的等价行为，不擅自修正；候选修正 FIX-003。
6. **会员等级字典**：不硬编码 seed；P6 导入时从 `sys_dict_detail(memberType)` 与历史品牌等级代码并集补齐，保留“查不到字典则原样显示 code”；候选修正 FIX-006。
7. **已删除会员导出**：保留包含 `deleted=true` 的旧版行为；候选修正 FIX-005。
8. **订单依赖查询**：授权创建最小订单只读表结构，使 Top20 与订单删除守卫在 P2.4 即可完整复刻；P3 在该结构上扩展完整收银交易，不另起两套口径。

> 迁移过程中发现的疑似缺陷与潜在风险统一登记到 `docs/POST_MIGRATION_FIX_CANDIDATES.md`，迁移阶段不自行修正。

---

## 8. 确认后的验收标准

1. 逐项按本清单第 3~5 节核对，所有“待确认”项均已获得用户裁决或明确延后。
2. Release 构建、全量自动化测试、SQLite 增量升级保留既有数据、自包含发布与首启验证全部通过。
3. 新增/编辑/删除/导入/导出/合并（若纳入）均按旧版字段、校验、事务、状态与文案等价；权限校验位于 Application 层。
4. UI 按当前 WPF 统一风格，操作路径与信息项完整，不要求颜色/样式/文字逐字复刻。
5. 更新正式文档后再提交；不自动进入 P3。

---

## 9. 当前状态

- 已完成：旧版源码只读审查、真实备份表结构与样例数据核对、对比清单编写；用户按 D-026 确认第 7 节全部事项。
- 已完成：Domain / Application / Infrastructure / Desktop 完整迁移编码、增量迁移 `20261201111500_P24MemberProfile`、110/110 自动化测试、Release 构建、自包含发布、首启/单实例/二次启动幂等验证。
- 用户两次反馈快速定位与旧版不一致后，按 D-022 逐行核对 `MemberSmartSearch.vue` 与 `PosServiceImpl.listMember` 修正第 5.2 项：后端只按姓名/手机号模糊查、返回全部候选；WPF 复刻输入即搜（300ms 防抖）、锚定输入框的浮层下拉（不占布局，不推动下方列表）、上下键导航、回车/点击定位、纯数字 4 位拦截；新增 4 项回归测试。
- 待完成：用户人工验收；通过后再进入 P3 普通收银交易闭环。
- 迁移阶段发现但按 D-026 不修正的疑似缺陷见 `docs/POST_MIGRATION_FIX_CANDIDATES.md`。
