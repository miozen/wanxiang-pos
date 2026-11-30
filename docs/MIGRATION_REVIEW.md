# MIGRATION_REVIEW.md — P0 旧版系统基线审查与迁移评估

> 审查日期：2026-11-30
> 新版基线：`dev` @ `36d5eb3f2f8d36bb2033f37939a4157cb931166f`（本轮文档变更前的 HEAD）
> 旧版基线：`main` @ `af946b899dfb7546b9cf836fd9b4aab0dde02081`，工作区干净（本轮全程只读）
> 结论标记：【事实】=源码/配置/测试/DDL 直接核实；【推断】=基于代码路径推导但未运行验证；【建议】=设计建议，未获确认；【未验证】=本轮未执行或资料不足。

---

## 1. 审查范围、参考基线及实际审查依据

### 1.1 已读取的规则与计划文档

按顺序读取了新版 `AGENTS.md`、`README.md`、`docs/CURRENT_PLAN.md`、`docs/HANDOFF.md`、`docs/DECISIONS.md` 及 `scripts/`。

【事实】存在范围冲突：`AGENTS.md` 第 19 行、`DECISIONS.md` D-005 与 `CURRENT_PLAN.md` 序号 2 均写明旧版只读且“不审查业务源码细节”；本轮用户指令明确要求“全面阅读旧版实际源码、数据库迁移文件、前端页面、测试代码、项目文档及必要的 Git 历史”。按 `AGENTS.md` 第一节第 3 条“与用户当轮指令冲突时以用户当轮指令为准，并把变更记录到 DECISIONS.md”，本轮按用户指令执行只读源码审查；范围变更记录见 `docs/DECISIONS.md` D-008。该记录仅声明审查授权范围，不构成架构决策。

### 1.2 环境与 Git 基线核查结果

| 项目 | 实测结果 | 标记 |
| --- | --- | --- |
| 操作系统 | Windows 11 IoT 企业版 LTSC，Build 26100 | 【事实】 |
| PowerShell | Windows PowerShell 5.1.26100.9817；另有 pwsh 7.7.0 | 【事实】 |
| .NET | `dotnet 10.0.404`（`global.json` 固定），另装有 9.0.321；WPF 模板可用 | 【事实】 |
| Git | Bash 侧 `git version 2.56.1.windows.1` | 【事实】 |
| `WANXIANG_PROJECT_ROOT` / `WANXIANG_LEGACY_ROOT` / `WANXIANG_DATA_ROOT` | 本轮进程、用户级、机器级作用域均为空；README 记载的三个变量未生效 | 【事实】 |
| `scripts/Test-DevEnvironment.ps1` | 在 Windows PowerShell 5.1 下因 UTF-8 编码解析报 `MissingEqualsInHashLiteral`，退出码 1；改用 pwsh 7.7.0 正常运行，结果：通过 6 / 失败 3 / 警告 1 / 未验证 5，退出码 1 | 【事实】 |
| 检查脚本失败项 | 三个 `WANXIANG_*` 变量未设置；随之路径、隔离、数据目录可写性均“未验证” | 【事实】 |
| 检查脚本警告项 | “Git 用户身份未检测到”，与 `HANDOFF.md` 中“全局身份 Vonzhen / halosvon@gmail.com”不一致；本轮未修改任何 Git 配置 | 【事实】 |
| 新版仓库 | 当前分支 `dev`，工作区干净，HEAD `36d5eb3...` | 【事实】 |
| 新版 remote | `.git/config` 实际为 `https://github.com/miozen/wanxiang-pos.git`；README 与 D-002 记载为 SSH over 443。`~/.ssh/config` 中 `Host github.com ssh.github.com` 使用 `id_ed25519_github`，README 记为 `id_ed25519` | 【事实】 |
| 旧版仓库 | 分支 `main`，HEAD `af946b8...`（2026-10-26），工作区干净；remote 为 `https://github.com/miozen/money-pos.git` | 【事实】 |

【建议】上述环境变量、remote、脚本编码与 Git 身份不一致项应由用户确认后再修正；本轮未改动。

### 1.3 实际审查依据与边界

本轮实际依据：旧版后端 Maven 模块与 Controller/Service/Mapper 源码、30 个 Flyway 脚本、前端 Vue 页面与路由、Electron 主进程/预加载脚本、云端 Worker 源码、`src/test` 下 103 个测试文件、`.github/workflows`、旧版 `docs/` 关键文档、少量只读 `git log/show`，以及本轮亲自抽查的计价引擎、结算编排、支付归一化、备份服务、退款幂等 DDL、订单 Mapper。

本轮未执行：任何构建、Maven/npm 测试、应用启动、数据库连接/查询、生产云服务访问、旧版文件写入、分支切换、数据库或迁移脚本创建。

【未验证】未逐字审阅旧版 `docs/` 全部约 1.4 MB 文档，也未逐行阅读 `V1.0.0__init_database.sql` 全部 4570 行；涉及具体行为时以代码、DDL、测试为准，文档仅作线索。

---

## 2. 旧版系统功能基线

证据路径缩写（均相对旧版仓库根目录）：
`BE` = `money-pos/qk-money-app/money-app-biz/src/main/java/com/money/`
`MIG` = `money-pos/qk-money-app/money-app-biz/src/main/resources/db/migration/`
`TEST` = `money-pos/qk-money-app/money-app-biz/src/test/java/com/money/`
`WEB` = `money-pos-web/`
`DOCS` = `docs/`
`CLOUD` = `omnia-cloud/`

| 业务域 | 状态 | 主要证据 | 说明 |
| --- | --- | --- | --- |
| 登录/用户/角色/权限 | 已完整实现 | `BE/controller/SysAuthController.java:29,38-75`、`SysUserController.java:30`、`SysRoleController.java:32`、`SysPermissionController.java:29`；`TEST/.../SysAuthControllerIntegrationTest.java` | 含 login/logout/router/refreshToken；路由由后端菜单下发 |
| 商品/品牌/分类/规格/价格 | 已完整实现 | `GmsGoodsController.java:26,34-60`、`GmsBrandController.java:37`、`GmsGoodsCategoryController.java:28`；`BE/feature/gms/.../GmsGoodsPriceService`、`PosSkuLevelPrice` | 品牌等级价由 `pos_sku_level_price` 支撑 |
| 库存/流水/调整 | 已完整实现 | `GmsInventoryController.java:13,22-38`、`GmsStockLogController.java:17`、`GmsStockAnalysisController.java:22,29,39`；`BE/feature/gms/application/.../GmsStockCommandService.java:77-103,162-239` | 入库/盘点/出库/套餐原子扣减与返库；另有 `gms_inventory_doc` 与 `gms_inventory_order` 两套单据 |
| 收银工作台/购物车/统一计价 | 已完整实现 | `BE/feature/trade/interfaces/rest/PosController.java:41,55-69,174`；`BE/feature/trade/application/support/PosCalculationEngine.java:40-200` | 含 goods/members/settleAccounts/trial/deferred 等 |
| 套餐/优惠/支付/结算 | 已完整实现 | `GmsGoodsComboService.java:30-62`、`PosCouponRuleController.java:16,45`；`BE/feature/trade/application/checkout/CheckoutOrchestrator.java:41-95` | 套餐按自身售价计价；子品库存展开在 `GmsStockCommandService.deductCombo()` |
| 订单/退款/售后 | 已完整实现 | `OmsOrderController.java:34,45-112`；`BE/feature/trade/application/refund/OmsOrderRefundServiceImpl.java:49,82`；`RefundStateGuard.java:29-62` | 含profit-audit、硬件接口、退货；退款状态受控 |
| 会员档案/等级/资产 | 已完整实现 | `UmsMemberController.java:29,45-117`、`UmsMemberAssetController.java:24,32-63`、`UmsMemberImportController.java:20,28-52`；`BE/feature/ums/infrastructure/persistence/entity/UmsMember.java:18-41` | 双等级轨：`pos_member_level` 与 `ums_member_brand_level` |
| 会员券/整单券 | 部分实现 | `PosMemberCoupon`、`PosCouponRule`、`MemberSettlementCommandService.java:89-94`；`CouponStatusEnum.EXPIRED` | 发放/核销/退款回补已实现；券表无有效期字段，未见任何代码写 `EXPIRED` |
| QUANTITY / AMOUNT / TARGET 权益 | 已完整实现（存在限制） | `PosController.java:76-167`、`UmsMemberBenefitController.java:37-86`、`PosMemberTargetPlanController.java:16-26`、`MemberBrandBenefitLedgerService.java:56-212`；`MIG/V1.0.5`~`V1.0.9` | 购买/提货/补差/退款/等级只升不降/取消审计/操作历史均有代码；AMOUNT 退款仅整单 |
| 财务/看板/报表 | 已完整实现（部分快照无写入方） | `FinanceController.java:22,33-88`、`FinanceReportController.java:18,25`、`OmsSalesAnalysisController.java:28,34-100`、`HomeController.java:17,25,31` | `rpt_asset_daily_summary` 仅见表结构（`MIG/V1.0.0:3999-4010`），未找到同步写入路径【未验证】 |
| 系统设置/打印/备份恢复 | 已实现，运行未验证 | `SysBackupController.java:32,42-86`、`BE/service/SysBackupService.java:74-317`、`SysPrintConfigController.java:16,29`、`SysStrategyController.java:12`、`SysVersionController.java:16` | 备份 ZIP + 影子库恢复；未见备份真实 ZIP 生成的自动化测试 |
| 云端会员查询与同步 | 部分实现 | `UmsMemberCloudSyncController.java:24,31-80`（仅 status/config/reveal-secrets/repair/dispatch/test-connection）；`MemberCloudSyncDispatcher.java:25`；`CLOUD/apps/worker/src/index.js:36-368` | Java 侧负责 outbox 发布，查询/Telegram 在云端 Worker；Java 侧未见会员查询 REST |
| 字典/租户/多语言/OSS | 已实现（清单外） | `SysDictController.java:34,69-89`、`SysTenantController.java:21,28`、`BE/.../i18n/I18nSupport.java`、`money-common-oss/.../LocalOSS.java` | 七牛 OSS 依赖在 `money-app-biz/pom.xml:81-84` 被注释，实际以本地存储为主 |
| 定时任务 | 已实现（清单外） | `SysBackupTask.java:22,32`（每日 21 点备份）、`HomeDailySnapshotRefreshTask.java:28`、`GmsTurnoverSnapshotRefreshTask.java:27`、`MemberCloudSyncDispatcher.java:25` | 使用 Spring `@Scheduled`；`xxl-job-admin/pom.xml` 独立且未被根 POM 聚合，配置残留于 `application-dev.yml:55` |
| 省市区/客显/硬件/操作日志 | 部分实现（清单外） | `ProvincesController.java:27-37`、`CommonController.java:42,52`、`OmsOrderController.java:94-112`、`OmsOrderLogServiceImpl.java`、`UmsMemberLogController.java:17` | 无统一操作日志域；日志按订单/会员/权益分散 |

文档与实现不一致（已核实）：
- `DOCS/MoneyPOS-Current-Architecture-and-Business-Scenarios.md:7` 称 Maven 仅 api/system/biz 三模块；根 `money-pos/pom.xml:24-35` 聚合 5 个顶层模块，另有游离 `xxl-job-admin`。
- 同文档 `:3,70` 以 `dev` 为前提；本次基线为 `main@af946b8`。
- `DOCS/MoneyPOS-Stage-2-Feature-Checklist.md:42,51` 的回归项未勾选，而与架构文档“已验收”表述并存。
- `DOCS/MoneyPOS-OMNIA-CLOUD-3` 仍提 key id，但 `MIG/V1.0.29` 已删除该字段；`ENV-1` 环境变量名与代码不一致；OMNIA-CLOUD-9/10/11 头部“实施中”与文末验收记录并存。
- 备份相关三份 SYS-OPT/FIX 文档仍写“SSE 匿名兼容/无阶段日志”，而 `SysBackupController.java:44-56` 与 `SysBackupService.java:75,84-130` 已实现票据与阶段日志。

---

## 3. 核心业务规则与事务边界

### 3.1 统一计价与金额顺序

【事实】`BE/feature/trade/application/support/PosCalculationEngine.java:40-200` 固定顺序为：

1. `initContext:60-74`：一次性取商品快照、会员品牌等级、满减券规则；
2. `calculateBasePrices:76-153`：原价 → 品牌等级会员价 → 倒挂回落 → 单品券封顶；
3. `dispatchSettlementTrack:155-164`：汇总实际券额与免收额；
4. `calculateMarketingDeduct:166-188`：满减门槛校验与抵扣、手工优惠上限、应收；
5. `formatScale:190-200`：仅对结果对象 8 个金额字段统一 `setScale(2, HALF_UP)`。

关键口径：
- 会员价不得高于原价（`:106-110`）；单品券额 = `min(等级券额×数量, 零售−会员)` 且不小于 0（`:117-124`）；`waiveCoupon` 时归零（`:126-128`）。
- 满减仅计入 `isDiscountParticipable==1` 商品的会员小计（`:149-151`）；门槛=`threshold×张数`，不足抛 `COUPON_NOT_ENOUGH`（`:171-175`）；抵扣=`discount×张数`。
- 手工优惠上限=`memberAmount−voucherDeduct`；`finalPay=memberAmount−voucherDeduct−manualDeduct`，下限 0（`:178-187`）。
- 会员券核销额已含在会员价中，不二次扣减应收；支付侧另有 `CheckoutPricingService.normalizePayments():55-105` 处理每位两位、找零仅归现金、非现金不得超应收、实收不得小于应收。

### 3.2 事务、并发与状态

【事实】结算总入口 `CheckoutOrchestrator.java:41-42,50-51` 标注 `@Transactional(rollbackFor=Exception.class)`，顺序为幂等回放 → 校验 → 计价 → 支付归一 → 建单 → 扣库/发放权益 → 会员资产 → 支付落库 → 审计日志 → TARGET 贡献（`:61-95`）。退款 `OmsOrderRefundServiceImpl.java:49,82` 同为单事务。

并发保护依赖数据库 CAS/唯一键而非显式锁：`GmsGoodsMapper.java:21`（`stock>=qty`）、余额原子扣减（`:77,81`）、会员 `FOR UPDATE`（`:93`）、券 `status=UNUSED` CAS（`MemberSettlementCommandService.java:89-94`）、订单明细 CAS（`OmsOrderDetailMapper.java:20-28`）、`uk_order_request_no`（`MIG/V1.0.15:12-14`）、`oms_refund_idempotent` 主键（`MIG/V1.0.3:5-11`）。未见 `@Version` 或自定义事务管理器。

【事实】订单状态 `UNPAID/PAID/PARTIAL_REFUNDED/REFUNDED/CLOSED`，`RETURN` 仅历史兼容（`OrderStatusEnum.java:9-24,27,56-58`）；仅 `PAID/PARTIAL_REFUNDED` 可退（`RefundStateGuard.java:52-62`）；退款幂等键 `(req_id, biz_type)`，冲突转 `POS_REFUND_REPEAT`（`OmsOrderRefundServiceImpl.java:52,85`）。整单退款通过 `OmsOrderMapper.java:29-39` 清零金额字段；部分退款按成交价冲减（`:16-27`）。

【事实】库存流水类型 `SALE/MEMBER_PICKUP/RETURN/MEMBER_PICKUP_RETURN`，单据前缀 `XS-/MP-/TH/MPR-`（`GmsStockCommandService.java:317-342`）；套餐同时扣配额与子品实物并用 `Math.multiplyExact` 防溢出（`:162-189`）；不足即抛异常，不允许负库存。财务口径以订单落库快照为准，瀑布流按 `DATE(create_time)` 分组、净收入=`final_sales_amount`（`FinanceWaterfallOrderQueryService.java:27-40`）；`turnover_snapshot` 每日唯一且启动+5 分钟刷新（`MIG/V1.0.2:5-19`、`GmsTurnoverSnapshotRefreshTask.java:22-30`）。

### 3.3 必须完整继承的业务不变量

| 编号 | 不变量 | 依据 |
| --- | --- | --- |
| INV-01 | 会员价不得高于零售价 | `PosCalculationEngine.java:106-110` |
| INV-02 | 单品会员券≤(零售−会员)且≥0；放弃券时归零 | 同上 `:117-128` |
| INV-03 | 满减按参与标记商品的会员小计判定门槛，按张数线性抵扣 | 同上 `:149-175` |
| INV-04 | 手工优惠不得使应收为负，且不得超过会员额−满减额 | 同上 `:178-181` |
| INV-05 | 会员券已在会员价中体现，不得从应收二次扣减 | 同上 `:159`、订单快照 `CheckoutOrderService.java:53-149` |
| INV-06 | 结果金额两位 HALF_UP；实收≥应收；非现金≤应收；找零只归现金 | `PosCalculationEngine.java:190-200`、`CheckoutPricingService.java:55-105` |
| INV-07 | 套餐销售与退款必须同时处理配额与子品实物，且对称回补 | `GmsStockCommandService.java:162-260` |
| INV-08 | 库存与会员余额不得扣成负数；失败必须整笔回滚 | Mapper CAS、`CheckoutIntegrationTest.java:441-472` |
| INV-09 | 结算与退款各自单事务全成或全败 | `CheckoutOrchestrator.java:41-95`、`OmsOrderRefundServiceImpl.java:49,82` |
| INV-10 | 请求号与退款键幂等，重复请求原样回放且不重复扣库存/券/资产 | `CheckoutOrchestrator.java:61-67`、`CheckoutIntegrationTest.java:173,204,231-234` |
| INV-11 | 仅 PAID/PARTIAL_REFUNDED 可退；整单退款后金额字段归零 | `RefundStateGuard.java:52-62`、`OmsOrderMapper.java:29-39` |
| INV-12 | 财务以订单落库快照为准，退款冲减净收入；历史快照不被追溯重算 | `FinanceWaterfallOrderQueryService.java:27-40`、`MIG/V1.0.2` |
| INV-13 | 三类权益以 `request_no` 唯一键幂等，余额不为负，TARGET 等级只升不降 | `MemberBrandBenefitLedgerService.java:56-212`、`TEST/MemberBrandBenefitLedgerServiceIntegrationTest.java` |
| INV-14 | 退款回补必须与原始发放/核销路径对称（库存、券、权益、余额） | `MemberRefundCommandService`、`RefundAssetHelper.java:39`、`RefundInventoryHelper.java:48` |

### 3.4 旧版缺陷（单列，不决定新版取舍）

1. 【事实】支付归一化结果被覆盖：`CheckoutPricingService.java:52` 先算好找零/净额，`CheckoutOrchestrator.java:78` 又调用 `preProcessPayments`（`CheckoutPaymentService.java:33-71`）把 `changeAmount` 固定写 0，落库 `changeAllocated` 恒为 0（`:133`）。是否造成资损需业务确认。
2. 【事实】满减额大于会员额时，手工优惠上限为负（`PosCalculationEngine.java:178-181`），任何非负手工优惠都会被拦截；同时 `finalPay` 被静默 clamp 为 0（`:187`）。是否符合业务需确认。
3. 【事实】部分退款升级整单只改状态不清金额（`OmsOrderMapper.java:41-45`），与整单退款口径（`:29-39`）不一致。
4. 【事实】退款幂等表主键 `(req_id,biz_type)` 不含 `tenant_id`（`MIG/V1.0.3:5-11`），而代码固定写 `tenant_id=0`，跨租户同键可能误判重复。
5. 【事实】POS 搜索展示读取 `sys_brand_config.coupon_enabled`，计价引擎未读取该开关，展示与计价口径可能不一致（证据：`GoodsPosFacadeIntegrationTest.java:86-128`）。
6. 【推断，待复核】VOUCHER 红冲按任意 UNUSED 券限量处理且券表无订单归属，可能误删其他订单券；需以真实数据复核。
7. 【事实】AMOUNT 提货退款只支持整单；TARGET 退款只标 `REVIEW_REQUIRED` 不自动降级——两者可能是设计约束，新版是否沿用需确认。

### 3.5 测试佐证（历史记录，本轮未重跑）

`TEST/feature/trade/application/checkout/CheckoutIntegrationTest.java:107-154,192-219,239-269,272-292,441-472,514-556`：现金结算库存 10→8、支付行与 XS 单据、整单/部分退款回补、套餐子品库存传播、余额不足回滚、并发券仅一单成功。`TEST/.../CheckoutPricingBenefitQueryServiceIntegrationTest.java:66-73`：VIP 门槛 20 减 5。

---

## 4. 技术架构迁移评估

### 4.1 旧版架构事实

- 后端：`money-pos/pom.xml:24-35` 聚合 parent/common/security/tenant/app；`money-app-biz` 依赖 api/system/tenant/security/cache/oss/mail/actuator/Flyway；Java 17（`pom.xml:16,21`）；MyBatis-Plus + Spring Security + Spring `@Scheduled` + 嵌入式 MariaDB（`BE/platform/runtime/database/EmbeddedMariaDbGuardian.java:26,101`）。
- `money-common-schedule`（`money-app-biz/pom.xml:45-48`）、Redis（`:67-74`）、七牛 SDK（`:81-84`）依赖被注释；`xxl-job-admin` 独立且未被根聚合。
- 前端：Vue 3 + Vite + Element Plus + ECharts（`money-pos-web/package.json:16-26`）；静态路由仅少数页面（`WEB/src/router/index.js:8-66`），业务菜单由 `GET /auth/router` 动态下发（`WEB/src/store/modules/app.js:12-37`）。
- Electron：`WEB/main.cjs:10-11,176-195` 启动打包 JRE 运行 `vana-pos.jar`，轮询 `127.0.0.1:9101/money-pos/actuator/health` 后开窗；退出 `taskkill /pid /t /f`（`:203-214`）。安装包含 `mariadb`/`jre`/`backend` 外部目录（`WEB/package.json:55-70`）。
- 配置/日志：`application.yml`、`application-money.yml`（Flyway `:100-105`、`spring.sql.init.mode:never` `:90-93`）、`application-dev.yml`、`logback-spring.xml`；异常以 `BaseException` + 业务错误码为主。

### 4.2 .NET 10 + WPF + SQLite 可行性评估

【建议，待确认】以下均为迁移评估建议，不是已确认架构决策。

**可继承的业务设计**：计价顺序与金额口径、订单/退款快照与幂等机制、库存与权益 CAS 语义、业务单号日序列、双等级与品牌权益模型、动态菜单权限模型、财务按日期快照口径、收银操作习惯。

**需要重新实现的技术组件**：计价引擎与结算编排（按业务规则重写而非逐类翻译）、事务与并发控制（SQLite 单写者 + WAL + busy_timeout）、Spring `@Scheduled` 任务（WPF 内定时器/后台服务）、本地文件存储与图片资源管理、i18n、打印与钱箱、客显第二窗口同步、备份/恢复、登录与菜单权限、云同步 outbox 发布器。

**可以移除的旧框架依赖**：JRE 与 Spring Boot 运行时、Electron/Chromium 壳、嵌入式 MariaDB 双进程、xxl-job-admin、Redis 与七牛依赖（当前已注释）、Flyway 运行时（New DB 需自有轻量版本机制）、Nginx 转发层。

**需要保留的外部集成**：HTTPS + HMAC-SHA256 云端会员同步与单店分区、ESC/POS 小票与钱箱、扫码枪输入、客显副屏、会员/商品数据导入导出、Telegram 查询（是否保留待确认）。

**需提前技术验证**：SQLite 并发写入与 `SQLITE_BUSY` 行为、DECIMAL→定点表示的精度与对账、万级到十万级数据导入耗时、旧备份在无 MariaDB 环境下的转换、WPF 双屏独立窗口、ESC/POS 直连、单文件发布/升级与回滚。

【建议】不机械地把 Java 类逐一转为 C# 类，不照搬 `feature/application/infrastructure` 分层；以单店 Windows 桌面应用为边界，优先保持业务规则与数据口径等价，技术结构按 .NET/WPF 习惯简化。

---

## 5. 数据库与历史数据迁移评估

### 5.1 结构事实

【事实】`MIG/` 下共 30 个脚本（V1.0.0~V1.0.29）。`V1.0.0__init_database.sql` 为 4570 行 MariaDB 10.11.16 dump，含种子数据（其中 `provinces` 约 3400 行）。后续脚本覆盖退款幂等、权益账本/提货/金额包/TARGET、单号序列、菜单图标、会员合并、全局策略单例、云同步 outbox/bootstrap/config 等。

- 金额：订单用 `decimal(10,2)`（`V1.0.0:390-409`），报表/权益用 `decimal(12,2)`，会员券 `decimal(15,2)`；数量 `decimal(10,3)`（`:101,328-329`），但订单项数量为 `int unsigned`（`:433`）。
- 日期：`datetime` 为主，日报用 `date`，`timestamp` 仅 Flyway 历史表；大量 `ON UPDATE CURRENT_TIMESTAMP`。
- 主键：大量应用层雪花 ID（`bigint`），部分表 `AUTO_INCREMENT`（`:148,167,480,4550`）；业务单号按 `(tenant_id, document_prefix, business_date)` 日序列生成（`V1.0.15/16`）。
- 约束：全库无 FOREIGN KEY/REFERENCES（已核实：30 个脚本均无匹配）；唯一键包括 `uk_order_no`、`uk_doc_no`、`uk_record_date`、`uk_snapshot_date`、`uniq_username` 等；软删除仅 `sys_tenant.deleted` 与 `ums_member.deleted`。
- 租户字段类型不统一：`bigint(20) UNSIGNED`/`bigint`/`varchar(32)` 并存，默认 0（`application-money.yml:20-29` 配置忽略表）。
- MariaDB 特性：`ENGINE=InnoDB`、`utf8mb4`、`AUTO_INCREMENT`、`UNSIGNED`、`ON UPDATE CURRENT_TIMESTAMP`、2 处 JSON 列（`V1.0.2:12-13`）、`MODIFY COLUMN/ADD COLUMN AFTER`；未发现触发器、存储过程、视图或分区。
- 多套快照并存：`oms_daily_summary`、`rpt_asset_daily_summary`、`gms_turnover_warning_snapshot`，口径不同；`oms_order` 明细冗余大量成交价/券额快照字段。

### 5.2 迁移难点与风险

【事实+推断】
1. 无法逐脚本回放：SQLite 不支持 `MODIFY COLUMN`、`ADD COLUMN AFTER` 及 MariaDB 的索引重建语法；应按最终态建表并对齐版本基线，而非重放 30 个脚本。
2. `DECIMAL(p,s)`/`UNSIGNED` 在 SQLite 无原生等价；金额需定点整数分或 TEXT 定点表示，否则对账误差不可逆。
3. `utf8mb4_*_ci` → SQLite BINARY 会改变唯一键与排序语义（用户名、订单号尤其敏感）。
4. `ON UPDATE CURRENT_TIMESTAMP` 需触发器或应用层补写；`datetime` 默认 `CURRENT_TIMESTAMP` 为 UTC 且无毫秒，需统一格式。
5. SQLite 单写者模型下 POS 主流程、云同步 outbox 与备份任务并发写会争锁；需 WAL、busy_timeout、短事务与写入队列验证。
6. 历史异常可从增量脚本反推：重复手机号（V1.0.1）、重复会员（V1.0.20/21）、用户名冲突（V1.0.17）、策略多行（V1.0.22）、单号跨租户冲突（V1.0.16）、同步 PROCESSING 卡死（V1.0.27）、doc_type 溢出（V1.0.7）、退款字典缺失（V1.0.4）。
7. 会员余额存在 `balance`、`ums_member_log.after_amount`、`gms_member_transaction.balance_after`、`rpt_member_asset_source` 多口径，易发生漂移。

### 5.3 校验方式（建议）

逐表 `COUNT(*)`；金额汇总 `SUM(final_sales_amount/pay_amount/cost_amount/coupon_amount)` 与 `SUM(gms_stock_log.impact_amount)`、会员 `SUM(balance/coupon)` 精确到分；按 `order_no` 对账主单/明细/支付/库存流水/券核销；`gms_stock_log.after_quantity` 期末与 `gms_goods.stock` 比对；孤儿记录、重复唯一键、租户字段值域检查。

【建议】迁移前先冻结一份旧库只读快照作为对账基准；本轮未创建新版数据库、未编写迁移脚本、未访问生产数据库。

---

## 6. 旧版备份兼容导入评估

### 6.1 备份格式与恢复实现（事实）

`BE/service/SysBackupService.java:74-139`：ZIP 内含 `backup-manifest.json`（`appName=MoneyPOS`、`appVersion`、`backupTime`、`dbName=money_pos`，**无备份格式版本号、无 hash/签名**，`SysBackupService.java:86-91`）、`money_pos.sql`（`mysqldump --single-transaction --routines --triggers --hex-blob --add-drop-table --default-character-set=utf8mb4`，`:101-106`）、`dump_error.log`、`assets/`（商品图片等，`:120-123`）。文件名 `{prefix}VanaPOS_yyyyMMdd_HHmmss.zip`。

`SysBackupService.java:141-317`：解压 → 必须恰好 1 个 `.sql` → manifest 校验（缺失仅 WARN 兼容、appName/dbName 不符拒绝、版本不同仅 WARN，`:195-215`）→ 先生成 `PreRestore_` 备份 → 导入影子库 `money_pos_shadow` → 校验 `oms_order/gms_goods/ums_member` → `RENAME TABLE` 原子切换，旧库改名 `money_pos_bak_时间` → assets 原子替换（5 秒回滚窗口）。失败时清理影子库并保留原库。

敏感信息：MariaDB root 密码随机生成并存数据区 `.sys_secret.key`，不进备份包（`EmbeddedMariaDbGuardian.java:47-55,147-150`）；但 SQL 明文包含全部业务数据（含会员手机号），打印/客显/策略/租户等配置也在库表中一并导出。不同历史版本仅以 `appVersion` 告警兼容，无格式版本或迁移链。

### 6.2 能否脱离 MariaDB 转换

【事实】备份主体是标准 mysqldump 文本 + assets 目录。
【推断】仅做“读取并转换数据”可以不安装/运行 MariaDB 服务；但 1:1 复现旧版恢复语义（触发器/存储过程、utf8mb4、影子库校验）必须有 MariaDB 引擎。
【建议】旧安装包已捆绑便携 MariaDB 目录（`mariadb/bin/{mysqld,mysql,mysqldump,mysql_install_db}.exe`），可作为临时转换环境：独立 datadir + 非 9102 端口 + 只读单次导入，随后离线导出为中间格式；不得使用生产库或生产云服务。若无该目录，则需用户准备临时 MariaDB/MySQL 兼容实例；纯方言转换仅适用于结构简单表。

### 6.3 新版能力设计建议（本轮不实现）

1. 旧版备份识别：按 manifest + 单个 `.sql` + `assets/` 三要素判定；兼容无 manifest 的旧包，明确标记“兼容模式”。
2. 格式版本与校验：引入备份格式版本号、逐文件 SHA-256、包签名或至少校验和；导入前校验并展示报告。
3. 数据转换与字段映射：建立旧表→新表映射、DECIMAL/ID/日期/租户字段转换规则，并对 V1.0.1~V1.0.29 造成的历史异常设检查规则。
4. 临时数据库导入：隔离目录与端口，导入完成后清理；临时实例不暴露网络。
5. 完整性与业务对账：行数、金额合计、订单/库存/券/会员资产四类对账，输出可导出的对账报告。
6. 失败保护与现有数据保护：全程事务化或“导入到临时库后切换”；切换前自动备份新版现有库；重复导入幂等。
7. 正式切换与回退边界：明确“校验通过→停收银→切换→冒烟验证→确认”边界与回退条件；未确认前不得覆盖新版现有数据。

---

## 7. 界面、操作流程及设备集成

### 7.1 已核实的操作事实

- 页面：静态路由仅 `/`、`/login`、`/dashboard`、`/personal`、`/system/customerDisplay`、`/guest`、404（`WEB/src/router/index.js:8-66`）；业务菜单由后端下发后 `import.meta.glob` 动态注册（`WEB/src/store/modules/app.js:12-37`）。物理页面覆盖 pos/gms/oms/finance/ums/system/display/dashboard。
- 收银主界面：`WEB/src/views/pos/index.vue:1-51` 顶栏+库存告警+购物车+底部控制台+弹窗；`BottomConsole.vue:4-161` 左（会员身份/余额/券/满减券，无会员时显示上一单快照）、中（扫码框/件数/大号应收）、右（挂单/会员/收款/钱箱/清空）。
- 快捷键：`pos/index.vue:114-189`：Esc 关弹窗并回焦扫码框，↑/↓ 选行，`+`/`-` 改数量，空格收款。`WEB/src/views/pos/hooks/useScanner.js:8-51` 以按键间隔 >50ms 区分人工输入与扫码，空缓冲 Enter 判为结算。
- 商品与结算：`BottomConsole.vue:254-290` 按条码查询；未建档条码弹“极速建档”后直接加购（`pos/index.vue:238-250`）；`usePosStore.js:78-134` 300ms 防抖试算 `/pos/trial`，提交 `/pos/settleAccounts`（`:329-331`）。挂单存 `localStorage` 的 `pos_suspended_orders`（`:313-328,399-425`）。
- 客显：第二屏无边框/置顶/kiosk 窗口（`WEB/main.cjs:135-172`），数据经 WebSocket `ws://host:9101/money-pos/ws/pos-sync` 广播 IDLE/CASHIER_UPDATE/CHECKOUT_OPEN/PAY_SUCCESS（`WEB/src/views/pos/hooks/useDisplaySync.js:46-72`）。
- 打印/钱箱：前端 POST `/oms-order/hardware/checkout-receipt`（`CheckoutModal.vue:397`）→ `BE/service/printer/PosPrinterService.java:40+` 用 `EscPosUtil` 生成 ESC/POS 字节流；设置页 `WEB/src/views/system/print/index.vue` 配置抬头/页脚/58mm 预览与自动打印。
- 后台与 IPC：仅 `money-pos:open-admin` 一个通道（`WEB/main.cjs:99-104` ↔ `WEB/preload.cjs:3-5`）；后台窗独立 partition，关闭即清 storage。

### 7.2 必须保留的操作习惯 vs 可改善的技术实现

| 必须保留（业务/肌肉记忆） | 可用 WPF 原生能力改善（建议） |
| --- | --- |
| 扫码框常驻自动聚焦、扫码即加购、空格收款 | 扫码枪改 HID/串口监听，避免键盘事件劫持 |
| ↑↓ 选行、±改数量、Esc 关弹窗并回焦 | 快捷键统一由 WPF InputBinding 管理 |
| 底部控制台三区信息层级与按钮位置 | 布局用 WPF 原生控件重排，保持视觉顺序 |
| 挂单/取单、切换收银员、交接班、销售单 | 挂单改内存+本地持久化，不再依赖 localStorage |
| 未建档条码现场建档后直接加购 | 建档弹窗原生化，保留两步操作路径 |
| 会员绑定后展示品牌等级/券；结账后自动打印/开钱箱 | 打印/钱箱直接本地端口调用，去掉 Java 进程中转 |
| 客显实时镜像清单、应收/实收/找零、支付中提示 | 进程内事件 + 第二窗口，去掉 WebSocket 绕后端 |
| 备份/恢复二次确认文案与进度反馈 | SSE 改进程内 Progress，备份容器带版本与校验 |

本轮未设计新版 UI、未创建任何 WPF 页面。

---

## 8. 测试资产与验收策略

### 8.1 已核实资产

【事实】旧版 `src/test` 下受版本控制文件 103 个：`money-app-biz` 92 个（IntegrationTest 65、ContractTest 11、CharacterizationTest 3、普通 Test 10、辅助 2、配置 1），`@Test` 方法 189 个；`xxl-job-admin` 11 个；其余 15 个模块无测试目录。框架为 spring-boot-starter-test + AssertJ + surefire 2.22.2（`money-app-biz/pom.xml:95-112`）；无 JaCoCo、无被禁用的测试。测试库为外部 MariaDB，依赖 `MONEY_TEST_DB_*` 环境变量（`src/test/resources/application-test.yml:1-11`），不是 SQLite。

覆盖场景：计价/结算/退款幂等/库存级联/并发券（`CheckoutIntegrationTest`）、会员三类权益（`MemberAmountBenefitServiceIntegrationTest`、`MemberTargetBenefitServiceIntegrationTest`、`DeferredQuantityPickupServiceIntegrationTest`、`MemberBrandBenefitLedgerServiceIntegrationTest`）、报表口径（`FinanceFeatureIntegrationTest:369-411`）、云同步（`MemberCloudSyncOutboxIntegrationTest`、`MemberCloudSyncRequestFactoryTest`）、路由权限 11 个 ContractTest、Mapper 约 20 个。备份仅 `SysBackupServiceSseLogTest`、`SysBackupStreamTicketServiceTest`，**无真实 ZIP/SQL 生成与恢复测试**。

CI：`.github/workflows/architecture-gate.yml:32-35` 只跑架构扫描自检；`build-exe.yml:60`、`build-test-exe.yml:62` 均为 `mvn clean package -DskipTests`；前端只有 `vite build`/`electron-builder`。【事实】CI 没有运行 Maven 测试的关卡。

历史记录（非本轮结果）：`DOCS/MoneyPOS-ME-1.6H-...md:100` 记 68 reports/135 tests 0 failures；`DOCS/MoneyPOS-Repository-Handoff.md:43` 记 188 tests 0 failure；`DOCS/MoneyPOS-AI-Handoff.md:94,96` 记安装包 health UP 与收银小票实机通过。本轮未执行任何测试，以上均为“未重新验证”。

### 8.2 缺口与新增测试建议

【建议】
- 可转化输入/预期：计价顺序与三位小数舍入、库存不足回滚、同 `reqId` 重放、券并发争抢、整单/部分退款、TARGET 只升不降、财务净额口径——直接沿用旧测试的输入与断言，改成新版领域对象。
- SQLite 专项：WAL/busy_timeout 并发、DECIMAL 精度、同键幂等、库文件快照备份、长事务锁超时。
- 数据迁移与对账：30 脚本最终态一致性、逐表行数/金额合计、订单-明细-支付-库存-券链路、无外键下的孤儿记录检查、重复唯一键检查。
- 备份导入：旧 ZIP 识别、无 manifest 兼容、损坏包拒绝、导入中断保护、新版现有数据保护、重复导入幂等、切换与回退。
- Windows 真机：扫码枪、ESC/POS 小票、钱箱、双屏客显、安装包启动/升级、备份导入、断网降级。
- 必须与历史记录区分：旧版“曾通过”只作为用例来源，不作为新版验收证据；`DOCS/MoneyPOS-Stage-3-Runtime-Capability-Checklist.md:53,80` 中打包版 MariaDB 初始化/嵌入式启动仍为未完成项，钱箱实机亦待确认。

---

## 9. 迁移阶段与开发顺序建议

【建议，待用户确认后执行】原则：先验证数据能力与收银主链路，再叠加复杂会员权益；每阶段可运行、可验证，不做“全库→全后端→全界面”的一次性集成。

### P0 决策与前置验证
- 目标：确认技术选型、云同步/Telegram 去留、旧版缺陷取舍、备份导入边界。
- 前置：本审查报告获用户审核。
- 范围：仅技术验证与决策记录，不写业务代码。
- 继承规则：INV-01~INV-14 作为验收基线。
- 验证：SQLite 并发/精度 PoC、旧备份离线转换 PoC、WPF 双屏与 ESC/POS 可行性。
- 完成标准：待确认事项逐项有结论且写入 `DECISIONS.md`。

### P1 数据基线与备份导入能力
- 目标：证明历史数据可迁、可校验、可回退。
- 前置：P0；只读旧库快照或旧备份文件。
- 范围：最终态表结构映射、转换工具、对账报告、临时导入环境。
- 继承：金额精度、业务单号、幂等键、历史快照不被重算。
- 自动化：逐表行数/金额合计/业务链路对账测试。
- 人工验收：用一份真实旧备份完成导入并对账，随后演练回退。
- 完成标准：对账零差异、失败导入不污染新版数据。

### P2 基础框架与单店基础资料
- 目标：新版应用可安装启动，登录/权限/商品/品牌/分类/价格可用。
- 前置：P0、P1 的库结构可用。
- 范围：WPF 壳、本地库、登录、动态菜单、商品与价格维护。
- 继承：菜单权限模型、租户字段默认单店、商品等级价结构。
- 自动化：登录/权限/商品 CRUD 与迁移数据可读测试。
- 人工验收：旧账号登录、菜单可见性、商品与等级价展示一致。
- 完成标准：基础资料可从旧库快照读取并完成日常维护。

### P3 普通收银闭环
- 目标：不依赖复杂权益也能完整营业。
- 前置：P2。
- 范围：购物车/试算/结算/支付/库存/订单/退款/小票/客显/挂单。
- 继承：INV-01~INV-12、快捷键与操作习惯、客显状态机。
- 自动化：计价顺序、库存不足回滚、幂等重放、部分/整单退款、并发券。
- 人工验收：扫码→加购→试算→收款→打印→客显→退款全流程；双屏与钱箱真机。
- 完成标准：普通营业场景与旧版结果逐笔一致。

### P4 会员基础与券
- 目标：会员档案、等级、储值/券与 POS 交互可用。
- 前置：P3。
- 范围：会员绑定/查询、品牌等级、余额/券发放核销、满减券、退款回补。
- 继承：双等级轨、券不二次扣减、FIFO 核销、退款对称回补。
- 自动化：券发放/核销/退款、余额不足回滚、满减门槛。
- 人工验收：会员扫码/手机号查询与券试算展示。
- 完成标准：会员基础操作与旧版口径一致。

### P5 复杂会员权益
- 目标：QUANTITY/AMOUNT/TARGET 全链路。
- 前置：P4，且旧版缺陷取舍已确认。
- 范围：权益购买、提货、补差、退款、计划取消审计、等级只升不降、操作历史。
- 继承：INV-13、INV-14；`request_no` 幂等。
- 自动化：三类权益的幂等/负数拒绝/目标贡献分摊/退款复核。
- 人工验收：按旧版验收用例逐项走单并核对台账。
- 完成标准：权益账本与库存/会员资产对账一致。

### P6 财务、看板与报表
- 目标：恢复经营口径与历史快照查询。
- 前置：P3/P4 的订单与会员数据。
- 范围：瀑布流、日报、交接班、周转快照、资产快照读取。
- 继承：INV-12，快照不被追溯重算。
- 自动化：净收入/成本/利润/客单价口径测试。
- 人工验收：用迁移后的历史数据核对旧版报表数值。
- 完成标准：关键报表数值与旧版一致或差异有解释。

### P7 系统设置、设备、云同步与发布
- 目标：完整替代旧版桌面运行能力。
- 前置：P3~P6。
- 范围：设置/字典/租户、打印/客显/钱箱、备份恢复、云同步 outbox、安装包与升级。
- 继承：备份二次确认习惯、HMAC 签名与单店分区、配置敏感信息处理。
- 自动化：备份导入对账、签名、配置校验、安装/升级冒烟。
- 人工验收：Windows 真机全设备矩阵与一次完整备份恢复演练。
- 完成标准：旧版日常操作无遗漏，回退路径可用。

本轮只提出顺序建议，不自动启动 P0 或任何后续阶段。

---

## 10. 主要风险、遗留问题及待确认事项

### 10.1 风险与遗留问题

1. 环境基线不一致：三个 `WANXIANG_*` 变量缺失导致检查脚本退出码 1；Git 身份脚本警告与交接文档冲突；remote 实际 HTTPS 与规定的 SSH 443 不符；脚本在 Windows PowerShell 5.1 下编码解析失败。本轮未改动。
2. 旧版缺陷的决策责任：支付找零覆盖、部分退款金额不清零、退款幂等缺租户、券红冲、券过期未实现等是否在新版修正，需用户逐项确认；本报告不擅自决定。
3. 备份导入兼容性：旧包无格式版本与校验和；是否支持无 manifest 旧包、是否保留云端手机号明文 SQL 的处理边界需确认。
4. 数据质量：多套会员余额口径、无外键关联、历史异常数据、租户字段类型不一致、`ON UPDATE CURRENT_TIMESTAMP` 与 JSON 列均需专项对账。
5. 并发与精度：SQLite 单写者模型下的 POS/同步/备份并发、DECIMAL 精度与中文排序语义差异。
6. 测试不可直接继承：旧版测试依赖外部 MariaDB，CI 不跑测试；历史通过记录不能当作新版当前验证。
7. 外部设备与双屏：旧版能力依赖 Electron + Java 中转，WPF 需真机验证；钱箱与部分打印项历史验收未完成。
8. 云同步范围：Java 侧只有发布管理，查询与 Telegram 在独立 Worker；新版是否保留该外部依赖需确认。

### 10.2 本轮未审查/未执行内容

未运行旧版程序、构建、测试、数据库；未访问生产数据库或生产云服务；未逐字审阅全部旧版文档与初始 SQL 种子数据；未设计新版数据库结构、未编写迁移脚本、未创建 WPF 页面或业务工程；未修改旧版任何文件；未修改新版环境变量、remote 或 Git 全局配置。

### 10.3 需用户确认的事项

1. 是否接受本报告的审查范围变更（旧版业务源码只读审查已按当轮指令完成）。
2. 是否修正确认：`WANXIANG_*` 环境变量、remote 改回 SSH 443、检查脚本编码、Git 身份。
3. 技术选型是否按 .NET 10 + WPF + SQLite 推进；云同步/Telegram 是否保留。
4. 旧版缺陷（3.4 节）逐项：修正还是保持旧行为。
5. 备份导入支持的历史范围（是否含无 manifest 旧包）与临时 MariaDB 转换环境是否可提供。
6. 是否授权进入 P0 技术验证阶段；本轮到此停止。
